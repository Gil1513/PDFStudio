using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Pages;

[QueryProperty(nameof(Caminho), "path")]
[QueryProperty(nameof(PaginaInicial), "page")]
public partial class ViewerPage : ContentPage, IViewerHost
{
    private const double MargemPagina = 12;

    private readonly IPageRenderer _renderer;
    private readonly List<string> _copiasTemporarias = [];
    private List<PageItem> _itens = [];
    private double[] _inicios = [];
    private string? _caminho;
    private string _arquivoAberto = "";
    private double _larguraUsada;
    private int _paginaAtual;
    private bool _carregou, _falhou;
    private TaskCompletionSource? _larguraPronta = new();
    private int _paginaPedida;
    private IDispatcherTimer? _avisoTimer;

    public ViewerPage(Func<IPageRenderer> criarRenderer)
    {
        _renderer = criarRenderer();
        InitializeComponent();
        SizeChanged += AoMudarTamanho;
    }

    public string Caminho
    {
        set
        {
            _caminho = value;
            NomeArquivo.Text = Path.GetFileName(value);
            _ = CarregarAsync();
        }
    }

    /// <summary>Página (base 0) em que o documento abre; vem de "?page=N". Fora do intervalo vira 0.</summary>
    public string PaginaInicial { set => _paginaPedida = int.TryParse(value, out int n) ? Math.Max(0, n) : 0; }

    // ---------------------------------------------------------------- IViewerHost

    Page IViewerHost.Page => this;
    public string OriginalPath => _caminho ?? "";
    public string CurrentFile => _arquivoAberto;
    public string DisplayName => Path.GetFileName(_caminho ?? "");
    public int PageCount => _renderer.PageCount;
    public int CurrentPage => _paginaAtual;
    public Microsoft.Maui.Graphics.SizeF PageSize(int index) => _renderer.PageSize(index);
    public event EventHandler<int>? CurrentPageChanged;

    public Task GoToPageAsync(int index)
    {
        if (!_carregou || _itens.Count == 0) return Task.CompletedTask;
        index = Math.Clamp(index, 0, _itens.Count - 1);
        if (Zoom.EstaAberto) Zoom.Fechar();
        AtualizarPilula(index);
        Paginas.ScrollTo(index, position: ScrollToPosition.Start, animate: false);
        return Task.CompletedTask;
    }

    public void ShowPanel(View? panel)
    {
        Painel.Content = panel;
        Painel.IsVisible = panel is not null;
    }

    public void ShowMessage(string text)
    {
        AvisoTexto.Text = text;
        Aviso.IsVisible = true;
        _avisoTimer ??= Dispatcher.CreateTimer();
        _avisoTimer.Stop();
        _avisoTimer.Interval = TimeSpan.FromSeconds(3);
        _avisoTimer.IsRepeating = false;
        _avisoTimer.Tick -= EsconderAviso;
        _avisoTimer.Tick += EsconderAviso;
        _avisoTimer.Start();
    }

    private void EsconderAviso(object? sender, EventArgs e) => Aviso.IsVisible = false;

    private async void OnMais(object? sender, TappedEventArgs e)
    {
        var acoes = ViewerActions.All.Where(a => a.IsAvailable?.Invoke(this) ?? true).ToList();
        if (acoes.Count == 0) return;
        string? escolha = await DisplayActionSheetAsync(null, "Cancelar", null, [.. acoes.Select(a => a.Title)]);
        var acao = acoes.FirstOrDefault(a => a.Title == escolha);
        if (acao is null) return;
        try
        {
            await acao.Run(this);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync(acao.Title, "Não foi possível concluir. Tente de novo.", "OK");
        }
    }

    // ---------------------------------------------------------------- abrir

    private async Task CarregarAsync()
    {
        string caminho = _caminho!;
        try
        {
            await (_larguraPronta?.Task ?? Task.CompletedTask);

            PasswordState estado;
            try { estado = await Task.Run(() => DocumentPreparer.Inspect(caminho)); }
            catch (Exception) { estado = PasswordState.None; } // o PDFsharp não leu: deixa o leitor do aparelho tentar

            if (estado == PasswordState.OpenPassword)
            {
                Carregando.IsRunning = false;
                MostrarFolha(FolhaSenha);
                CampoSenha.Focus();
                return;
            }

            if (await TentarAbrirAsync(caminho)) return;

            if (estado == PasswordState.Restricted)
            {
                string? copia = await Task.Run(() => DocumentPreparer.ReadableCopy(caminho));
                if (copia is not null)
                {
                    _copiasTemporarias.Add(copia);
                    if (await TentarAbrirAsync(copia)) return;
                }
            }

            await FalharAsync("O arquivo está danificado ou não é um PDF. Tente abrir outro arquivo.");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await FalharAsync("Não foi possível ler este arquivo. Tente abrir outro.");
        }
    }

    private async Task<bool> TentarAbrirAsync(string arquivo)
    {
        try
        {
            await _renderer.OpenAsync(arquivo);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: renderer recusou {arquivo}: {ex.Message}");
            return false;
        }
        if (_renderer.PageCount == 0) return false;
        _arquivoAberto = arquivo;
        _carregou = true;
        ConstruirLista(_paginaPedida < _renderer.PageCount ? _paginaPedida : 0);
        Carregando.IsRunning = false;
        Carregando.IsVisible = false;
        BotaoMais.IsVisible = ViewerActions.All.Count > 0;
        ViewerActions.RaiseOpened(this);
        return true;
    }

    private async Task FalharAsync(string mensagem)
    {
        if (_falhou) return;
        _falhou = true;
        Carregando.IsRunning = false;
        await DisplayAlertAsync("Não foi possível abrir este PDF", mensagem, "OK");
        await Shell.Current.GoToAsync("..");
    }

    // ---------------------------------------------------------------- lista

    private void AoMudarTamanho(object? sender, EventArgs e)
    {
        if (Width <= 0) return;
        _larguraPronta?.TrySetResult();
        _larguraPronta = null;
        if (_carregou && Math.Abs(Width - _larguraUsada) > 1) ConstruirLista(_paginaAtual);
    }

    private void ConstruirLista(int paginaInicial)
    {
        _larguraUsada = Width;
        double largura = Width - 2 * MargemPagina;
        var itens = new List<PageItem>(_renderer.PageCount);
        for (int i = 0; i < _renderer.PageCount; i++)
        {
            var tamanho = _renderer.PageSize(i);
            double altura = tamanho.Width <= 0 ? largura * 1.4 : largura * tamanho.Height / tamanho.Width;
            itens.Add(new PageItem(i, largura, altura, _renderer));
        }
        _itens = itens;
        _inicios = new double[itens.Count];
        // Sem cabeçalho na lista (ele conta como posição no ScrollTo do Android): cada item tem 6 dp de folga em cima e embaixo.
        double y = MargemPagina / 2;
        for (int i = 0; i < itens.Count; i++) { _inicios[i] = y; y += itens[i].HeightDp + MargemPagina; }
        Paginas.ItemsSource = itens;
        AtualizarPilula(paginaInicial);
        Pilula.IsVisible = true;
        if (paginaInicial > 0) Dispatcher.Dispatch(() => Paginas.ScrollTo(paginaInicial, position: ScrollToPosition.Start, animate: false));
    }

    private void OnRolou(object? sender, ItemsViewScrolledEventArgs e)
    {
        // Página mais visível: a que tem mais área dentro da janela (as posições vêm das alturas conhecidas).
        if (_itens.Count == 0) return;
        double topo = e.VerticalOffset, base_ = topo + Paginas.Height;
        int de = Math.Max(0, e.FirstVisibleItemIndex), ate = Math.Min(_itens.Count - 1, Math.Max(e.LastVisibleItemIndex, de));
        int melhor = -1;
        double maior = -1;
        for (int i = de; i <= ate; i++)
        {
            double inicio = _inicios[i], fim = inicio + _itens[i].HeightDp;
            double visivel = Math.Min(fim, base_) - Math.Max(inicio, topo);
            if (visivel > maior) { maior = visivel; melhor = i; }
        }
        if (melhor >= 0) AtualizarPilula(melhor);
    }

    private void AtualizarPilula(int indice)
    {
        bool mudou = indice != _paginaAtual;
        _paginaAtual = indice;
        PilulaTexto.Text = $"{indice + 1} / {_renderer.PageCount}";
        if (mudou) CurrentPageChanged?.Invoke(this, indice);
    }

    // ---------------------------------------------------------------- zoom

    private void OnPaginaZoom(object? sender, PagePointEventArgs e)
    {
        if (e.Item is null || Zoom.EstaAberto) return;
        Pilula.IsVisible = false;
        Zoom.Abrir(e.Item with { WidthDp = e.Item.WidthDp, HeightDp = e.Item.HeightDp }, e.Scale, e.X, e.Y);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Zoom.Fechado -= AoFecharZoom;
        Zoom.Fechado += AoFecharZoom;
        PinchBridge.Handler = AoPinçarLista;
        KeyboardInsets.Changed += AoMudarTeclado;
        AoMudarTeclado(KeyboardInsets.Height);
    }

    private void AoMudarTeclado(double altura) => Folha.Padding = new Thickness(0, 0, 0, altura);

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        KeyboardInsets.Changed -= AoMudarTeclado;
        if (!Zoom.EstaAberto) PinchBridge.Handler = null;
    }

    private void AoFecharZoom(object? sender, EventArgs e)
    {
        Pilula.IsVisible = _carregou;
        PinchBridge.Handler = AoPinçarLista;
    }

    private double _pincaLista = 1;

    /// <summary>Pinça para fora na lista abre o modo zoom na página mais visível (a pinça nativa não é cancelada pela lista).</summary>
    private void AoPinçarLista(GestureStatus status, double fator)
    {
        switch (status)
        {
            case GestureStatus.Started: _pincaLista = 1; break;
            case GestureStatus.Running: _pincaLista *= fator; break;
            case GestureStatus.Completed:
                double acumulado = _pincaLista;
                _pincaLista = 1;
                if (acumulado > 1.15 && _carregou && !Zoom.EstaAberto && _paginaAtual < _itens.Count)
                {
                    Pilula.IsVisible = false;
                    Zoom.Abrir(_itens[_paginaAtual], Math.Min(acumulado, 4));
                }
                break;
        }
    }

    // ---------------------------------------------------------------- folhas

    private void MostrarFolha(Border qual)
    {
        FolhaSenha.IsVisible = qual == FolhaSenha;
        FolhaPagina.IsVisible = qual == FolhaPagina;
        Folha.IsVisible = true;
    }

    private void FecharFolha()
    {
        Folha.IsVisible = false;
        FolhaSenha.IsVisible = FolhaPagina.IsVisible = false;
        _ = CampoSenha.HideSoftInputAsync(CancellationToken.None);
        _ = CampoPagina.HideSoftInputAsync(CancellationToken.None);
        CampoSenha.Unfocus();
        CampoPagina.Unfocus();
    }

    private void OnToqueFora(object? sender, TappedEventArgs e)
    {
        if (FolhaPagina.IsVisible) FecharFolha(); // a folha da senha só fecha pelo Cancelar
    }

    // senha ------------------------------------------------------------

    private void OnSenhaMudou(object? sender, TextChangedEventArgs e) => ErroSenha.IsVisible = false;

    private async void OnSenhaCancelar(object? sender, EventArgs e)
    {
        CampoSenha.Text = "";
        FecharFolha();
        await Shell.Current.GoToAsync("..");
    }

    private async void OnSenhaConfirmar(object? sender, EventArgs e)
    {
        string senha = CampoSenha.Text ?? "";
        if (senha.Length == 0)
        {
            MostrarErroSenha("Digite a senha do PDF.");
            return;
        }
        BotaoAbrir.IsEnabled = false;
        try
        {
            string caminho = _caminho!;
            string copia;
            try
            {
                copia = await Task.Run(() => DocumentPreparer.Unlock(caminho, senha));
            }
            catch (PdfPasswordException)
            {
                MostrarErroSenha("Senha incorreta. Confira e tente de novo.");
                return;
            }
            _copiasTemporarias.Add(copia);
            CampoSenha.Text = ""; // a senha não fica na tela nem em disco
            if (await TentarAbrirAsync(copia)) FecharFolha();
            else { FecharFolha(); await FalharAsync("O arquivo está danificado ou não é um PDF. Tente abrir outro arquivo."); }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            FecharFolha();
            await FalharAsync("Não foi possível ler este arquivo. Tente abrir outro.");
        }
        finally
        {
            BotaoAbrir.IsEnabled = true;
        }
    }

    private void MostrarErroSenha(string texto)
    {
        ErroSenha.Text = texto;
        ErroSenha.IsVisible = true;
        CampoSenha.Focus();
    }

    // ir para página ------------------------------------------------------

    private void OnPilula(object? sender, TappedEventArgs e)
    {
        CampoPagina.Text = "";
        CampoPagina.Placeholder = $"1 a {_renderer.PageCount}";
        ErroPagina.IsVisible = false;
        MostrarFolha(FolhaPagina);
        CampoPagina.Focus();
    }

    private void OnIrCancelar(object? sender, EventArgs e) => FecharFolha();

    private void OnIrConfirmar(object? sender, EventArgs e)
    {
        if (!int.TryParse((CampoPagina.Text ?? "").Trim(), out int numero) || numero < 1 || numero > _renderer.PageCount)
        {
            ErroPagina.Text = $"Digite um número de 1 a {_renderer.PageCount}.";
            ErroPagina.IsVisible = true;
            return;
        }
        FecharFolha();
        _ = GoToPageAsync(numero - 1);
    }

    // ---------------------------------------------------------------- voltar

    private async void OnVoltar(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");

    /// <summary>Voltar do Android: fecha a folha, depois sai do zoom, depois volta ao Início.</summary>
    protected override bool OnBackButtonPressed()
    {
        if (Folha.IsVisible)
        {
            if (FolhaSenha.IsVisible) OnSenhaCancelar(null, EventArgs.Empty);
            else FecharFolha();
            return true;
        }
        if (Zoom.EstaAberto)
        {
            Zoom.Fechar();
            return true;
        }
        return base.OnBackButtonPressed();
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (_carregou) ViewerActions.RaiseClosed(this);
        _avisoTimer?.Stop();
        Paginas.ItemsSource = null;
        string[] copias = [.. _copiasTemporarias];
        _copiasTemporarias.Clear();
        _ = Task.Run(async () =>
        {
            await _renderer.DisposeAsync();
            foreach (string c in copias) DocumentPreparer.Apagar(c);
        });
    }
}
