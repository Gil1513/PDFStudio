using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>
/// Tela do modo Organizar: grade de miniaturas das páginas do documento aberto, com seleção, ações sobre a seleção
/// (girar, extrair, duplicar, excluir, mover, inserir, recortar, redimensionar, juntar, dividir) e arrastar para reordenar.
/// Tudo que altera o PDF passa por <see cref="IViewerHost.ApplyAsync"/> (um passo de desfazer por ação).
/// As células existem só para as páginas visíveis e as miniaturas são desenhadas sob demanda, uma de cada vez.
/// </summary>
public sealed partial class OrganizarPage : ContentPage
{
    private const double RazaoMiniatura = 0.72;
    private const double Margem = 16, EspacoColuna = 12, EspacoLinha = 16, AlturaNumero = 26;
    private const int MaxImagensGuardadas = 100;

    private readonly IViewerHost _host;
    private readonly Func<IPageRenderer> _criarRenderer;
    private IPageRenderer? _renderer;
    private readonly HashSet<int> _sel = [];
    private readonly Dictionary<int, Celula> _visiveis = [];
    private readonly Stack<Celula> _reserva = new();
    private readonly Dictionary<int, ImageSource> _imagens = [];
    private readonly HashSet<int> _pedidas = [];
    private readonly List<int> _fila = [];
    private int _geracao;
    private bool _trabalhando;

    private int _total, _colunas = 2, _passosDesfazer, _passosRefazer, _arrastando = -1;
    private double _larguraCelula, _alturaCelula, _larguraTela;
    private bool _ocupado;
    private readonly int _paginaInicial;
    private readonly Border _aviso = new();
    private readonly Label _avisoTexto = new();
    private IDispatcherTimer? _avisoTimer;

    private readonly ScrollView _rolagem = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Default };
    private readonly AbsoluteLayout _grade = new();
    private readonly Label _titulo = new() { Text = "Organizar", FontSize = 20, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _resumo = new() { FontSize = 14, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Grid _botaoDesfazer = new(), _botaoRefazer = new();
    private readonly Label _botaoSelTudo = new(), _botaoLimpar = new();
    private readonly List<(View Item, bool PedeSelecao)> _acoes = [];
    private readonly Grid _veuOcupado = new();

    public OrganizarPage(IViewerHost host)
    {
        _host = host;
        _paginaInicial = host.CurrentPage;
        _criarRenderer = IPlatformApplication.Current!.Services.GetRequiredService<Func<IPageRenderer>>();
        Shell.SetNavBarIsVisible(this, false);
        ConstruirTela();
    }

    // ------------------------------------------------------------------ tela

    private void ConstruirTela()
    {
        var raiz = new Grid { RowDefinitions = [new RowDefinition(56), new RowDefinition(1), new RowDefinition(48), new RowDefinition(GridLength.Star), new RowDefinition(1), new RowDefinition(72)] };
        TemaCor.Aplicar(raiz, BackgroundColorProperty, "Fundo");

        // Barra de cima
        var barra = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(48), new ColumnDefinition(48), new ColumnDefinition(GridLength.Auto)], Padding = new Thickness(16, 0, 4, 0) };
        TemaCor.Aplicar(barra, BackgroundColorProperty, "Superficie");
        TemaCor.Aplicar(_titulo, Label.TextColorProperty, "Texto");
        SemanticProperties.SetHeadingLevel(_titulo, SemanticHeadingLevel.Level1);
        barra.Add(_titulo, 0);
        ConfigurarBotaoIcone(_botaoDesfazer, "desfazer", "Desfazer", async () => await DesfazerAsync(refazer: false));
        ConfigurarBotaoIcone(_botaoRefazer, "refazer", "Refazer", async () => await DesfazerAsync(refazer: true));
        barra.Add(_botaoDesfazer, 1);
        barra.Add(_botaoRefazer, 2);
        var concluido = new Label { Text = "Concluído", FontSize = 15, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center, VerticalTextAlignment = TextAlignment.Center, Padding = new Thickness(12, 0), HeightRequest = 48, MinimumWidthRequest = 48 };
        TemaCor.Aplicar(concluido, Label.TextColorProperty, "Acao");
        SemanticProperties.SetDescription(concluido, "Concluído, voltar ao documento");
        var tocarConcluido = new TapGestureRecognizer();
        tocarConcluido.Tapped += async (_, _) => await FecharAsync();
        concluido.GestureRecognizers.Add(tocarConcluido);
        barra.Add(concluido, 3);
        raiz.Add(barra, 0, 0);
        raiz.Add(Divisoria(), 0, 1);

        // Barra da seleção
        var selecao = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)], Padding = new Thickness(16, 0, 4, 0) };
        TemaCor.Aplicar(selecao, BackgroundColorProperty, "Fundo");
        TemaCor.Aplicar(_resumo, Label.TextColorProperty, "TextoSuave");
        selecao.Add(_resumo, 0);
        ConfigurarTextoBotao(_botaoSelTudo, "Selecionar tudo", () => { for (int i = 0; i < _total; i++) _sel.Add(i); AoMudarSelecao(); });
        ConfigurarTextoBotao(_botaoLimpar, "Limpar", () => { _sel.Clear(); AoMudarSelecao(); });
        selecao.Add(_botaoSelTudo, 1);
        selecao.Add(_botaoLimpar, 2);
        raiz.Add(selecao, 0, 2);

        // Grade
        _grade.HorizontalOptions = LayoutOptions.Fill;
        _rolagem.Content = _grade;
        _rolagem.Scrolled += (_, _) => AtualizarVisiveis();
        _rolagem.SizeChanged += (_, _) => Refazer();
        raiz.Add(_rolagem, 0, 3);

        raiz.Add(Divisoria(), 0, 4);

        // Ações sobre a seleção
        var acoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)] };
        TemaCor.Aplicar(acoes, BackgroundColorProperty, "Superficie");
        AdicionarAcao(acoes, 0, "girar", "Girar à esq.", true, "Girar à esquerda", () => GirarAsync(270), espelhar: true);
        AdicionarAcao(acoes, 1, "girar", "Girar à dir.", true, "Girar à direita", () => GirarAsync(90));
        AdicionarAcao(acoes, 2, "extrair", "Extrair", true, "Extrair páginas", ExtrairAsync);
        AdicionarAcao(acoes, 3, "copiar", "Duplicar", true, "Duplicar páginas", DuplicarAsync);
        AdicionarAcao(acoes, 4, "lixo", "Excluir", true, "Excluir páginas", ExcluirAsync, perigo: true);
        AdicionarAcao(acoes, 5, "mais", "Mais", false, "Mais opções", MaisAsync);
        raiz.Add(acoes, 0, 5);

        // Ocupado
        _veuOcupado.IsVisible = false;
        _veuOcupado.BackgroundColor = (Color)Application.Current!.Resources["Veu"];
        var giro = new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(giro, ActivityIndicator.ColorProperty, "Acao");
        _veuOcupado.Add(giro);
        _veuOcupado.GestureRecognizers.Add(new TapGestureRecognizer()); // engole os toques enquanto trabalha
        Grid.SetRowSpan(_veuOcupado, 6);
        raiz.Add(_veuOcupado);

        // Aviso curto (some sozinho), acima da barra de ações
        _avisoTexto.FontSize = 14;
        _avisoTexto.TextColor = (Color)Application.Current!.Resources["PilulaPaginaTexto"];
        _avisoTexto.HorizontalTextAlignment = TextAlignment.Center;
        _aviso.IsVisible = false;
        _aviso.InputTransparent = true;
        _aviso.StrokeThickness = 0;
        _aviso.Padding = new Thickness(16, 10);
        _aviso.Margin = new Thickness(24, 0, 24, 16);
        _aviso.VerticalOptions = LayoutOptions.End;
        _aviso.HorizontalOptions = LayoutOptions.Center;
        _aviso.BackgroundColor = (Color)Application.Current!.Resources["PilulaPagina"];
        _aviso.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(20) };
        _aviso.Content = _avisoTexto;
        Grid.SetRow(_aviso, 3);
        raiz.Add(_aviso);
        SemanticProperties.SetDescription(_aviso, "Aviso");

        ConstruirFolha(raiz);
        Content = raiz;
        AoMudarSelecao();
    }

    private static BoxView Divisoria()
    {
        var linha = new BoxView { HeightRequest = 1 };
        TemaCor.Aplicar(linha, BoxView.ColorProperty, "Borda");
        return linha;
    }

    private static void ConfigurarBotaoIcone(Grid botao, string icone, string descricao, Func<Task> acao)
    {
        botao.WidthRequest = 48;
        botao.HeightRequest = 48;
        botao.BackgroundColor = Colors.Transparent;
        var desenho = new Icone { Nome = icone };
        TemaCor.Aplicar(desenho, Icone.CorProperty, "Texto");
        botao.Add(desenho);
        SemanticProperties.SetDescription(botao, descricao);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await acao();
        botao.GestureRecognizers.Add(toque);
    }

    private static void ConfigurarTextoBotao(Label rotulo, string texto, Action acao)
    {
        rotulo.Text = texto;
        rotulo.FontSize = 14;
        rotulo.FontAttributes = FontAttributes.Bold;
        rotulo.VerticalTextAlignment = TextAlignment.Center;
        rotulo.HeightRequest = 48;
        rotulo.Padding = new Thickness(10, 0);
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Acao");
        SemanticProperties.SetDescription(rotulo, texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => acao();
        rotulo.GestureRecognizers.Add(toque);
    }

    private void AdicionarAcao(Grid destino, int coluna, string icone, string texto, bool pedeSelecao, string descricao, Func<Task> acao, bool perigo = false, bool espelhar = false)
    {
        var desenho = new Icone { Nome = icone };
        TemaCor.Aplicar(desenho, Icone.CorProperty, perigo ? "Perigo" : "Texto");
        var rotulo = new Label { Text = texto, FontSize = 11, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, perigo ? "Perigo" : "Texto");
        var moldura = new Grid { WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, Children = { desenho } };
        if (espelhar) moldura.ScaleX = -1;
        var coluna1 = new VerticalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center, Children = { moldura, rotulo } };
        var item = new Grid { BackgroundColor = Colors.Transparent, Children = { coluna1 } };
        SemanticProperties.SetDescription(item, descricao);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) =>
        {
            if (_ocupado) return;
            if (pedeSelecao && _sel.Count == 0) { Avisar("Toque nas páginas que quer usar."); return; }
            try { await acao(); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"PDFStudio: Organizar '{descricao}' falhou: {ex}");
                await DisplayAlertAsync("Não foi possível concluir", "A ação não foi feita e o documento continua como estava.", "OK");
            }
        };
        item.GestureRecognizers.Add(toque);
        destino.Add(item, coluna, 0);
        _acoes.Add((item, pedeSelecao));
    }

    // ------------------------------------------------------------------ ciclo de vida

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        KeyboardInsets.Changed += AoMudarTeclado;
        AoMudarTeclado(KeyboardInsets.Height);
        if (_renderer is null) await RecarregarAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        KeyboardInsets.Changed -= AoMudarTeclado;
    }

    private void Descartar()
    {
        _geracao++;
        var renderer = _renderer;
        _renderer = null;
        string? copia = _copiaExibicao;
        _copiaExibicao = null;
        if (renderer is not null || copia is not null)
            _ = Task.Run(async () =>
            {
                try { if (renderer is not null) await renderer.DisposeAsync(); } catch (Exception) { }
                Comentar.CopiaDeExibicao.Apagar(copia);
            });
    }

    /// <summary>Cópia com os comentários desenhados (o PdfRenderer não desenha comentários), ou null se o documento não tem comentários.</summary>
    private string? _copiaExibicao;

    /// <summary>Aviso curto no rodapé desta tela (o do visualizador fica escondido atrás dela).</summary>
    private void Avisar(string texto)
    {
        _avisoTexto.Text = texto;
        _aviso.IsVisible = true;
        _avisoTimer ??= Dispatcher.CreateTimer();
        _avisoTimer.Stop();
        _avisoTimer.Interval = TimeSpan.FromSeconds(3);
        _avisoTimer.IsRepeating = false;
        _avisoTimer.Tick -= EsconderAviso;
        _avisoTimer.Tick += EsconderAviso;
        _avisoTimer.Start();
    }

    private void EsconderAviso(object? sender, EventArgs e) => _aviso.IsVisible = false;

    private async Task FecharAsync()
    {
        if (_ocupado) return;
        Descartar();
        await Navigation.PopModalAsync();
        // O visualizador recarregou por baixo desta tela e a rolagem pode ter andado: volta para a página em que estava.
        if (_host.PageCount > 0)
            await _host.GoToPageAsync(Math.Clamp(_paginaInicial, 0, _host.PageCount - 1));
    }

    protected override bool OnBackButtonPressed()
    {
        if (_folhaAberta) { FecharFolha(false); return true; }
        if (_ocupado) return true;
        _ = FecharAsync();
        return true;
    }

    // ------------------------------------------------------------------ documento e grade

    /// <summary>Abre de novo a versão atual do documento e refaz a grade. <paramref name="selecao"/> é a seleção depois da mudança.</summary>
    private async Task RecarregarAsync(IEnumerable<int>? selecao)
    {
        Descartar();
        var renderer = _criarRenderer();
        string arquivo = _host.CurrentFile;
        string exibir = await Comentar.CopiaDeExibicao.PrepararAsync(arquivo);
        if (exibir != arquivo) _copiaExibicao = exibir;
        try
        {
            await renderer.OpenAsync(exibir);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await renderer.DisposeAsync();
            await DisplayAlertAsync("Não foi possível mostrar as páginas", "O documento não pôde ser lido aqui. Volte e tente de novo.", "OK");
            return;
        }
        _renderer = renderer;
        _total = renderer.PageCount;
        _sel.Clear();
        if (selecao is not null) foreach (int i in selecao) if (i >= 0 && i < _total) _sel.Add(i);
        _imagens.Clear();
        _pedidas.Clear();
        _fila.Clear();
        foreach (var c in _visiveis.Values) Guardar(c);
        _visiveis.Clear();
        _grade.Children.Clear();
        Refazer();
        AoMudarSelecao();
    }

    /// <summary>Recalcula colunas e posições (largura mudou ou o documento mudou) e mostra as células visíveis.</summary>
    private void Refazer()
    {
        double largura = _rolagem.Width;
        if (largura <= 0 || _total == 0) return;
        int colunas = Math.Max(2, (int)((largura - Margem * 2 + EspacoColuna) / (150 + EspacoColuna)));
        double celula = (largura - Margem * 2 - EspacoColuna * (colunas - 1)) / colunas;
        bool mudou = colunas != _colunas || Math.Abs(celula - _larguraCelula) > 0.5 || Math.Abs(largura - _larguraTela) > 0.5;
        _colunas = colunas;
        _larguraCelula = celula;
        _larguraTela = largura;
        _alturaCelula = celula / RazaoMiniatura + AlturaNumero;
        int linhas = (_total + colunas - 1) / colunas;
        _grade.HeightRequest = Margem * 2 + linhas * _alturaCelula + (linhas - 1) * EspacoLinha;
        _grade.WidthRequest = largura;
        if (mudou)
        {
            foreach (var c in _visiveis.Values) { _grade.Children.Remove(c.Raiz); _reserva.Push(c); }
            _visiveis.Clear();
            // as miniaturas ficam pequenas ou grandes demais para a nova largura: desenha de novo
            _imagens.Clear();
            _pedidas.Clear();
            _fila.Clear();
        }
        AtualizarVisiveis();
    }

    private (int Primeiro, int Ultimo) FaixaVisivel()
    {
        double passo = _alturaCelula + EspacoLinha;
        double topo = _rolagem.ScrollY, altura = Math.Max(_rolagem.Height, 1);
        int l0 = Math.Max(0, (int)((topo - Margem) / passo) - 1);
        int l1 = (int)((topo + altura - Margem) / passo) + 1;
        return (l0 * _colunas, Math.Min(_total - 1, (l1 + 1) * _colunas - 1));
    }

    private void AtualizarVisiveis()
    {
        if (_total == 0 || _larguraCelula <= 0 || _renderer is null) return;
        var (primeiro, ultimo) = FaixaVisivel();

        foreach (int i in _visiveis.Keys.Where(i => i < primeiro || i > ultimo).ToList())
        {
            var c = _visiveis[i];
            _visiveis.Remove(i);
            _grade.Children.Remove(c.Raiz);
            _reserva.Push(c);
        }
        for (int i = primeiro; i <= ultimo; i++)
        {
            if (!_visiveis.TryGetValue(i, out var c))
            {
                c = _reserva.Count > 0 ? _reserva.Pop() : CriarCelula();
                _visiveis[i] = c;
                _grade.Children.Add(c.Raiz);
            }
            Ligar(c, i);
            if (!_imagens.ContainsKey(i) && _pedidas.Add(i)) _fila.Add(i);
        }

        if (_imagens.Count > MaxImagensGuardadas)
        {
            int folga = _colunas * 12;
            foreach (int i in _imagens.Keys.Where(i => i < primeiro - folga || i > ultimo + folga).ToList())
            {
                _imagens.Remove(i);
                _pedidas.Remove(i);
            }
        }
        if (!_trabalhando && _fila.Count > 0) _ = DesenharFilaAsync();
    }

    private void Ligar(Celula c, int i)
    {
        int linha = i / _colunas, coluna = i % _colunas;
        double x = Margem + coluna * (_larguraCelula + EspacoColuna);
        double y = Margem + linha * (_alturaCelula + EspacoLinha);
        AbsoluteLayout.SetLayoutBounds(c.Raiz, new Rect(x, y, _larguraCelula, _alturaCelula));
        AbsoluteLayout.SetLayoutFlags(c.Raiz, Microsoft.Maui.Layouts.AbsoluteLayoutFlags.None);
        c.Indice = i;
        c.Numero.Text = (i + 1).ToString();
        c.Imagem.Source = _imagens.GetValueOrDefault(i);
        SemanticProperties.SetDescription(c.Raiz, $"Página {i + 1}{(_sel.Contains(i) ? ", selecionada" : "")}");
        Pintar(c);
    }

    private void Pintar(Celula c, bool alvoDeSolta = false)
    {
        bool marcada = _sel.Contains(c.Indice);
        c.Marca.IsVisible = marcada;
        if (alvoDeSolta)
        {
            TemaCor.Aplicar(c.Miniatura, Border.StrokeProperty, "Acao");
            c.Miniatura.StrokeThickness = 3;
            c.Miniatura.StrokeDashArray = [3, 2];
            c.Imagem.Opacity = 0.35;
            return;
        }
        c.Imagem.Opacity = c.Indice == _arrastando ? 0.6 : 1;
        c.Miniatura.StrokeDashArray = null;
        TemaCor.Aplicar(c.Miniatura, Border.StrokeProperty, marcada ? "Acao" : "Borda");
        c.Miniatura.StrokeThickness = marcada ? 3 : 1;
    }

    private void Guardar(Celula c) => _reserva.Push(c);

    private Celula CriarCelula()
    {
        var c = new Celula();
        c.Imagem = new Image { Aspect = Aspect.AspectFit, BackgroundColor = (Color)Application.Current!.Resources["Papel"] };
        c.Miniatura = new Border
        {
            StrokeThickness = 1,
            Padding = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(6) },
            Content = c.Imagem,
            BackgroundColor = (Color)Application.Current!.Resources["Papel"],
        };
        var check = new Icone { Nome = "check", WidthRequest = 16, HeightRequest = 16 };
        TemaCor.Aplicar(check, Icone.CorProperty, "SobreAcao");
        c.Marca = new Border
        {
            WidthRequest = 24,
            HeightRequest = 24,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) },
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 6, 6, 0),
            Content = check,
            InputTransparent = true,
        };
        TemaCor.Aplicar(c.Marca, BackgroundColorProperty, "Acao");
        c.Numero = new Label { FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(c.Numero, Label.TextColorProperty, "TextoSuave");

        c.Raiz = new Grid { RowDefinitions = [new RowDefinition(GridLength.Star), new RowDefinition(AlturaNumero)], BackgroundColor = Colors.Transparent };
        c.Raiz.Add(c.Miniatura, 0, 0);
        c.Raiz.Add(c.Marca, 0, 0);
        c.Raiz.Add(c.Numero, 0, 1);

        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) =>
        {
            if (_ocupado) return;
            if (!_sel.Add(c.Indice)) _sel.Remove(c.Indice);
            Pintar(c);
            SemanticProperties.SetDescription(c.Raiz, $"Página {c.Indice + 1}{(_sel.Contains(c.Indice) ? ", selecionada" : "")}");
            AoMudarSelecao();
        };
        c.Raiz.GestureRecognizers.Add(toque);

        // Segurar e arrastar: o Android começa o arrasto depois do toque longo; soltar sobre outra página leva a(s) página(s) para lá.
        var arrasto = new DragGestureRecognizer { CanDrag = true };
        arrasto.DragStarting += (_, e) =>
        {
            if (_ocupado) { e.Cancel = true; return; }
            _arrastando = c.Indice;
            e.Data.Properties["pagina"] = c.Indice;
            Pintar(c);
        };
        arrasto.DropCompleted += (_, _) => FimDoArrasto();
        c.Raiz.GestureRecognizers.Add(arrasto);

        var solta = new DropGestureRecognizer { AllowDrop = true };
        solta.DragOver += (_, e) =>
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            if (_arrastando >= 0 && c.Indice != _arrastando) Pintar(c, alvoDeSolta: true);
        };
        solta.DragLeave += (_, _) => Pintar(c);
        solta.Drop += async (_, e) =>
        {
            int destino = c.Indice, origem = _arrastando;
            FimDoArrasto();
            if (origem < 0 || origem == destino) return;
            await SoltarAsync(origem, destino);
        };
        c.Raiz.GestureRecognizers.Add(solta);
        return c;
    }

    private void FimDoArrasto()
    {
        _arrastando = -1;
        foreach (var c in _visiveis.Values) Pintar(c);
    }

    private void AoMudarSelecao()
    {
        int n = _sel.Count;
        _titulo.Text = "Organizar";
        _resumo.Text = n == 0 ? $"{_total} páginas · toque para selecionar" : n == 1 ? "1 página selecionada" : $"{n} páginas selecionadas";
        if (_total == 1 && n == 0) _resumo.Text = "1 página · toque para selecionar";
        _botaoLimpar.IsVisible = n > 0;
        _botaoSelTudo.IsVisible = n < _total;
        foreach (var (item, pede) in _acoes) item.Opacity = pede && n == 0 ? 0.4 : 1;
        AtualizarDesfazer();
        foreach (var c in _visiveis.Values) Pintar(c);
    }

    private void AtualizarDesfazer()
    {
        _botaoDesfazer.IsEnabled = _passosDesfazer > 0 && !_ocupado;
        _botaoDesfazer.Opacity = _passosDesfazer > 0 ? 1 : 0.35;
        _botaoRefazer.IsEnabled = _passosRefazer > 0 && !_ocupado;
        _botaoRefazer.Opacity = _passosRefazer > 0 ? 1 : 0.35;
    }

    // ------------------------------------------------------------------ miniaturas sob demanda

    private async Task DesenharFilaAsync()
    {
        _trabalhando = true;
        int geracao = _geracao;
        var renderer = _renderer;
        try
        {
            while (renderer is not null && geracao == _geracao)
            {
                if (_fila.Count == 0) break;
                var (primeiro, ultimo) = FaixaVisivel();
                // primeiro as páginas mais perto do topo da tela; as que já saíram da faixa são esquecidas
                int i = _fila.Where(p => p >= primeiro && p <= ultimo).DefaultIfEmpty(-1).Min();
                if (i < 0) { foreach (int p in _fila) _pedidas.Remove(p); _fila.Clear(); break; }
                _fila.Remove(i);
                try
                {
                    int px = (int)Math.Max(120, _larguraCelula * DeviceDisplay.MainDisplayInfo.Density);
                    var imagem = await renderer.RenderAsync(i, px);
                    if (geracao != _geracao) break;
                    _imagens[i] = imagem;
                    if (_visiveis.TryGetValue(i, out var c)) c.Imagem.Source = imagem;
                }
                catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"PDFStudio: miniatura da página {i + 1}: {ex.Message}");
                }
            }
        }
        finally
        {
            _trabalhando = false;
        }
        if (_fila.Count > 0 || geracao != _geracao) MainThread.BeginInvokeOnMainThread(AtualizarVisiveis);
    }

    // ------------------------------------------------------------------ aplicar alterações

    private void Ocupar(bool sim)
    {
        _ocupado = sim;
        _veuOcupado.IsVisible = sim;
        AtualizarDesfazer();
    }

    /// <summary>Faz uma alteração no PDF (um passo de desfazer) e atualiza a grade. Devolve false se não mudou nada (erro ou cancelado).</summary>
    private async Task<bool> AplicarAsync(Action<string, string> operacao, string rotulo, IEnumerable<int>? novaSelecao = null)
    {
        if (_ocupado) return false;
        Ocupar(true);
        try
        {
            string antes = _host.CurrentFile;
            await _host.ApplyAsync(operacao, rotulo);
            if (_host.CurrentFile == antes) return false;
            _passosDesfazer++;
            _passosRefazer = 0;
            await RecarregarAsync(novaSelecao);
            return true;
        }
        finally
        {
            Ocupar(false);
        }
    }

    private async Task DesfazerAsync(bool refazer)
    {
        if (_ocupado || (refazer ? _passosRefazer : _passosDesfazer) == 0) return;
        Ocupar(true);
        try
        {
            string antes = _host.CurrentFile;
            if (refazer) await _host.RedoAsync(); else await _host.UndoAsync();
            if (_host.CurrentFile == antes) return;
            if (refazer) { _passosRefazer--; _passosDesfazer++; } else { _passosDesfazer--; _passosRefazer++; }
            await RecarregarAsync(null);
        }
        finally
        {
            Ocupar(false);
        }
    }

    // ------------------------------------------------------------------ arrastar e mover

    private async Task SoltarAsync(int origem, int destino)
    {
        var mover = _sel.Contains(origem) && _sel.Count > 1 ? _sel.OrderBy(i => i).ToList() : [origem];
        bool paraFrente = destino > origem;
        var outros = Enumerable.Range(0, _total).Where(i => !mover.Contains(i)).ToList();
        int posicao = outros.Count(i => i < destino) + (paraFrente && !mover.Contains(destino) ? 1 : 0);
        await MoverBlocoAsync(mover, posicao, mover.Count == 1 ? $"Mover página {origem + 1}" : "Mover páginas", manterSelecao: _sel.Contains(origem));
    }

    /// <summary>Tira as páginas de <paramref name="mover"/> e as coloca em bloco, na ordem, na posição <paramref name="posicao"/> da lista que sobra.</summary>
    private async Task MoverBlocoAsync(List<int> mover, int posicao, string rotulo, bool manterSelecao = true)
    {
        var moverOrdenado = mover.OrderBy(i => i).ToList();
        var outros = Enumerable.Range(0, _total).Where(i => !moverOrdenado.Contains(i)).ToList();
        posicao = Math.Clamp(posicao, 0, outros.Count);
        var ordem = new List<int>(outros);
        ordem.InsertRange(posicao, moverOrdenado);
        if (ordem.SequenceEqual(Enumerable.Range(0, _total))) { Avisar("As páginas já estão nesse lugar."); return; }
        var edicoes = ordem.Select(i => new PageEdit(i)).ToList();
        var nova = Enumerable.Range(posicao, moverOrdenado.Count).ToList();
        await AplicarAsync((entrada, saida) => PdfOperations.Reorganize(entrada, edicoes, saida), rotulo, manterSelecao ? nova : null);
    }

    private async Task MoverMenuAsync()
    {
        if (_sel.Count == 0) { Avisar("Toque nas páginas que quer mover."); return; }
        string[] opcoes = ["Para o começo", "Uma posição para trás", "Uma posição para frente", "Para o fim"];
        string? escolha = await DisplayActionSheetAsync(_sel.Count == 1 ? "Mover a página" : "Mover as páginas", "Cancelar", null, opcoes);
        if (escolha is null || escolha == "Cancelar") return;
        var mover = _sel.OrderBy(i => i).ToList();
        int antes = Enumerable.Range(0, _total).Count(i => !_sel.Contains(i) && i < mover[0]);
        int posicao = escolha switch
        {
            "Para o começo" => 0,
            "Uma posição para trás" => antes - 1,
            "Uma posição para frente" => antes + 1,
            _ => int.MaxValue,
        };
        await MoverBlocoAsync(mover, posicao, "Mover páginas");
    }

    // ------------------------------------------------------------------ tipos

    private sealed class Celula
    {
        public int Indice;
        public Grid Raiz = null!;
        public Border Miniatura = null!;
        public Image Imagem = null!;
        public Border Marca = null!;
        public Label Numero = null!;
    }
}
