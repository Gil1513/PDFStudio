using PDFStudio.Core;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Documento;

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

    private readonly IFileService _arquivos;
    private readonly DestaquesBusca _destaques = new();
    private readonly SessaoComentario _comentarios;
    private readonly SemaphoreSlim _portaEdicao = new(1, 1);
    private DocumentoEditavel _doc = new();
    private PasswordState _estado = PasswordState.None;
    private bool _avisouAlteracao, _saindo;
    private string? _destinoPendente;
    private int _primeiroVisivel, _ultimoVisivel;
    private DateTime _alvoAte;
    private int _paginaAlvo = -1; // página para onde um ScrollTo foi pedido; rolagens antes de chegar nela são ignoradas

    // pesquisa
    private SearchOptions _opcoesBusca = new();
    private CancellationTokenSource? _buscaCts;
    private List<IReadOnlyList<TextWord>>? _palavras;
    private string? _palavrasDe;

    public ViewerPage(Func<IPageRenderer> criarRenderer, IFileService arquivos)
    {
        _arquivos = arquivos;
        _renderer = criarRenderer();
        _comentarios = new SessaoComentario(this);
        InitializeComponent();
        SizeChanged += AoMudarTamanho;
    }

    public string Caminho
    {
        set
        {
            // Ao voltar de uma tela por cima o Shell reaplica "?path=": o mesmo arquivo já aberto não recarrega (perderia a página e as alterações).
            if (_carregou && value == _caminho) return;
            // A mesma tela recebendo outro arquivo sem ter saído (ex.: "Abrir o documento assinado/protegido" depois de
            // "Descartar alterações"): fecha o anterior por inteiro antes, senão o desfazer, a senha e o "Salvar" ficariam
            // com o histórico do documento antigo.
            Task fechar = _carregou ? FecharDocumento() : Task.CompletedTask;
            _caminho = value;
            NomeArquivo.Text = Path.GetFileName(value);
            _ = TrocarAsync(fechar);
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
        _paginaAlvo = index;
        _alvoAte = DateTime.UtcNow.AddSeconds(2);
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

    // ---------------------------------------------------------------- comentar: barra de ferramentas, barra flutuante e folha

    public SessaoComentario Comentarios => _comentarios;

    public Func<bool>? BackHandler { get; set; }

    public void ShowToolbar(View? bar)
    {
        BarraFerramentas.Content = bar;
        BarraFerramentas.IsVisible = bar is not null;
        BarraModos.IsVisible = bar is null;
    }

    public void ShowFloatingBar(View? bar)
    {
        BarraFlutuante.Content = bar;
        BarraFlutuante.IsVisible = bar is not null;
    }

    private Action? _folhaFechada;

    public void ShowSheet(View? content, Action? closed = null)
    {
        if (content is null)
        {
            if (FolhaGenerica.IsVisible) FecharFolha();
            return;
        }
        _folhaFechada = closed;
        FolhaGenericaRolagem.Content = content;
        MostrarFolha(FolhaGenerica);
    }

    // ---------------------------------------------------------------- edição

    public bool HasChanges => _doc.TemAlteracoes;

    public async Task ApplyAsync(Action<string, string> operation, string label)
    {
        if (!_carregou) return;
        await _portaEdicao.WaitAsync();
        try
        {
            bool primeira = !_doc.Iniciado;
            string? baseDoc = null;
            if (primeira)
            {
                baseDoc = await ArquivoBaseAsync();
                if (baseDoc is null)
                {
                    await DisplayAlertAsync("Este PDF tem restrições", "O autor do PDF não permite alterações e não foi possível contornar a restrição.", "OK");
                    return;
                }
            }
            try
            {
                await Task.Run(() =>
                {
                    if (primeira) _doc.Iniciar(baseDoc!);
                    _doc.Aplicar(operation, label);
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                bool restrito = ex.Message.Contains("owner password", StringComparison.OrdinalIgnoreCase);
                await DisplayAlertAsync(restrito ? "Este PDF tem restrições" : "Não foi possível alterar o documento",
                    restrito ? "O autor do PDF não permite alterações." : "A alteração não foi feita e o documento continua como estava.", "OK");
                return;
            }

            if (!await RecarregarAsync(_doc.ArquivoAtual!))
            {
                // A versão nova não abriu: volta para a anterior.
                _doc.Desfazer();
                await RecarregarAsync(_doc.ArquivoAtual!);
                await DisplayAlertAsync("Não foi possível alterar o documento", "O resultado da alteração não pôde ser mostrado. O documento continua como estava.", "OK");
                AtualizarEdicao();
                return;
            }
            AtualizarEdicao();
            if (primeira && baseDoc is not null) await AvisarPrimeiraAlteracaoAsync(baseDoc);
        }
        finally
        {
            _portaEdicao.Release();
        }
    }

    /// <summary>O arquivo em que a cópia de trabalho se baseia. PDF só com restrições que abriu direto no leitor ganha uma cópia sem a trava.</summary>
    private async Task<string?> ArquivoBaseAsync()
    {
        if (_estado == PasswordState.Restricted && _arquivoAberto == _caminho)
        {
            string? copia = await Task.Run(() => DocumentPreparer.ReadableCopy(_caminho!));
            if (copia is null) return null;
            _copiasTemporarias.Add(copia);
            return copia;
        }
        return _arquivoAberto;
    }

    /// <summary>Na primeira alteração: restrições e assinaturas do PDF deixam de valer (como no programa do PC).</summary>
    private async Task AvisarPrimeiraAlteracaoAsync(string arquivoAnterior)
    {
        if (_avisouAlteracao) return;
        _avisouAlteracao = true;
        string? atual = _doc.ArquivoAtual;
        bool assinado = false, mantida = false;
        try
        {
            assinado = await Task.Run(() => DocumentPropertiesService.HasSignatures(arquivoAnterior));
            if (assinado && atual is not null) mantida = await Task.Run(() => DocumentPropertiesService.OnlyAppended(arquivoAnterior, atual));
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }

        if (assinado && !mantida)
            await DisplayAlertAsync("Este PDF tem assinatura digital",
                "Esta alteração invalida as assinaturas existentes ao salvar. Para manter o original assinado, use \"Salvar uma cópia\".", "Entendi");
        else if (_estado == PasswordState.Restricted)
            await DisplayAlertAsync("Este PDF tem restrições",
                "O autor limitou o que se pode fazer com este PDF (imprimir, copiar ou alterar). Ao salvar, essas restrições deixam de valer.", "Entendi");
    }

    /// <summary>Abre outra versão do arquivo mantendo a página e a pesquisa. False se o leitor não conseguiu abri-la.</summary>
    private async Task<bool> RecarregarAsync(string arquivo)
    {
        int pagina = _paginaAtual;
        // O modo zoom volta do jeito que estava (mesma página, mesma escala): senão cada comentário feito com zoom o fecharia.
        var zoom = Zoom.EstaAberto ? Zoom.Estado() : null;
        if (Zoom.EstaAberto) Zoom.Fechar();
        try
        {
            await AbrirNoRendererAsync(arquivo);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return false;
        }
        if (_renderer.PageCount == 0) return false;
        _arquivoAberto = arquivo;
        _palavras = null;
        _palavrasDe = null;
        ConstruirLista(Math.Min(pagina, _renderer.PageCount - 1));
        if (zoom is { } z && z.Pagina < _itens.Count)
        {
            Pilula.IsVisible = false;
            Zoom.Abrir(_itens[z.Pagina], z.Escala, z.Fx, z.Fy);
        }
        _comentarios.AoRecarregar();
        if (BarraBusca.IsVisible) _ = PesquisarAsync(0);
        return true;
    }

    private string? _copiaExibicao;

    /// <summary>Põe o documento no renderer. O PdfRenderer não desenha comentários, então ele abre uma cópia com os comentários
    /// achatados (<see cref="CopiaDeExibicao"/>); o resto do app continua lendo <see cref="CurrentFile"/>, o documento de verdade.</summary>
    private async Task AbrirNoRendererAsync(string arquivo)
    {
        string exibir = await CopiaDeExibicao.PrepararAsync(arquivo);
        try
        {
            await _renderer.OpenAsync(exibir);
        }
        catch (Exception) when (exibir != arquivo)
        {
            CopiaDeExibicao.Apagar(exibir);
            exibir = arquivo;
            await _renderer.OpenAsync(arquivo);
        }
        string? antiga = _copiaExibicao;
        _copiaExibicao = exibir != arquivo ? exibir : null;
        CopiaDeExibicao.Apagar(antiga);
    }

    private void AtualizarEdicao()
    {
        bool mostrar = _doc.Iniciado && (_doc.PodeDesfazer || _doc.PodeRefazer || _doc.TemAlteracoes);
        BotaoDesfazer.IsVisible = BotaoRefazer.IsVisible = mostrar;
        BotaoDesfazer.IsEnabled = _doc.PodeDesfazer;
        BotaoDesfazer.Opacity = _doc.PodeDesfazer ? 1 : 0.35;
        BotaoRefazer.IsEnabled = _doc.PodeRefazer;
        BotaoRefazer.Opacity = _doc.PodeRefazer ? 1 : 0.35;
    }

    public Task UndoAsync() => MoverNoHistoricoAsync(refazer: false);

    public Task RedoAsync() => MoverNoHistoricoAsync(refazer: true);

    private async Task MoverNoHistoricoAsync(bool refazer)
    {
        if (!_doc.Iniciado || !(refazer ? _doc.PodeRefazer : _doc.PodeDesfazer)) return;
        await _portaEdicao.WaitAsync();
        try
        {
            if (refazer) _doc.Refazer(); else _doc.Desfazer();
            if (!await RecarregarAsync(_doc.ArquivoAtual!))
            {
                if (refazer) _doc.Desfazer(); else _doc.Refazer();
                await RecarregarAsync(_doc.ArquivoAtual!);
                await DisplayAlertAsync(refazer ? "Não foi possível refazer" : "Não foi possível desfazer", "Tente de novo.", "OK");
            }
            AtualizarEdicao();
        }
        finally
        {
            _portaEdicao.Release();
        }
    }

    private async void OnDesfazer(object? sender, TappedEventArgs e) => await UndoAsync();

    private async void OnRefazer(object? sender, TappedEventArgs e) => await RedoAsync();

    // ---------------------------------------------------------------- salvar

    public async Task<bool> SaveAsync()
    {
        if (!_carregou) return false;
        await _comentarios.ConfirmarPendenteAsync();
        if (!_doc.TemAlteracoes)
        {
            ShowMessage("Não há alterações para salvar.");
            return true;
        }
        if (_arquivos.OriginOf(OriginalPath) is null) return await SaveCopyAsync();
        return await SalvarAsync(copia: false);
    }

    public async Task<bool> SaveCopyAsync()
    {
        if (!_carregou) return false;
        await _comentarios.ConfirmarPendenteAsync();
        return await SalvarAsync(copia: true);
    }

    private async Task<bool> SalvarAsync(bool copia)
    {
        await _portaEdicao.WaitAsync();
        string? final = null;
        try
        {
            if (!_doc.Iniciado)
            {
                string? baseDoc = await ArquivoBaseAsync();
                if (baseDoc is null) return false;
                await Task.Run(() => _doc.Iniciar(baseDoc));
            }
            final = await _doc.GerarArquivoFinalAsync(ConfirmarSalvarSemSenhaAsync);
            if (final is null) return false;

            string? nome;
            if (!copia && await _arquivos.GravarNaOrigemAsync(OriginalPath, final)) nome = DisplayName;
            else
            {
                if (!copia) ShowMessage("Não dá para gravar no arquivo original. Escolha onde salvar uma cópia.");
                nome = await _arquivos.GravarCopiaAsync(OriginalPath, DisplayName, final);
                if (nome is null) return false; // a pessoa cancelou a escolha do lugar
            }

            // A cópia local do app acompanha o que foi salvo (o visualizador lê a cópia de trabalho, não este arquivo).
            File.Copy(final, OriginalPath, overwrite: true);
            _doc.MarcarSalvo();
            AtualizarEdicao();
            ShowMessage($"Salvo em {nome}");
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível salvar", "O documento não foi salvo. Confira se há espaço e se o lugar escolhido aceita gravação, e tente de novo.", "OK");
            return false;
        }
        finally
        {
            DocumentoEditavel.Apagar(final);
            _portaEdicao.Release();
        }
    }

    private Task<bool> ConfirmarSalvarSemSenhaAsync() =>
        DisplayAlertAsync("Não foi possível proteger com senha",
            "Este PDF abriu com senha, mas não deu para protegê-lo de novo. Salvar mesmo assim, sem senha?", "Salvar sem senha", "Não salvar");

    // ---------------------------------------------------------------- pesquisa

    private void OnBuscar(object? sender, TappedEventArgs e)
    {
        if (!_carregou) return;
        BarraBusca.IsVisible = true;
        CampoBusca.Focus();
    }

    private void OnFecharBusca(object? sender, TappedEventArgs e) => FecharBusca();

    private void FecharBusca()
    {
        _buscaCts?.Cancel();
        BarraBusca.IsVisible = false;
        CampoBusca.Text = "";
        ContadorBusca.Text = "";
        _destaques.Limpar();
        _ = CampoBusca.HideSoftInputAsync(CancellationToken.None);
        CampoBusca.Unfocus();
    }

    private void OnBuscaMudou(object? sender, TextChangedEventArgs e) => _ = PesquisarAsync(350);

    private void OnBuscaConfirmar(object? sender, EventArgs e)
    {
        _ = CampoBusca.HideSoftInputAsync(CancellationToken.None);
        if (_destaques.Achados.Count > 0) _ = MoverAchadoAsync(+1);
    }

    private async void OnOpcoesBusca(object? sender, TappedEventArgs e)
    {
        string Marca(bool ligado, string texto) => (ligado ? "✓ " : "") + texto;
        string maiusculas = Marca(_opcoesBusca.MatchCase, "Diferenciar maiúsculas e minúsculas");
        string palavra = Marca(_opcoesBusca.WholeWord, "Só a palavra inteira");
        string acentos = Marca(_opcoesBusca.MatchAccents, "Diferenciar acentos");
        string? escolha = await DisplayActionSheetAsync("Opções da pesquisa", "Cancelar", null, maiusculas, palavra, acentos);
        if (escolha == maiusculas) _opcoesBusca = _opcoesBusca with { MatchCase = !_opcoesBusca.MatchCase };
        else if (escolha == palavra) _opcoesBusca = _opcoesBusca with { WholeWord = !_opcoesBusca.WholeWord };
        else if (escolha == acentos) _opcoesBusca = _opcoesBusca with { MatchAccents = !_opcoesBusca.MatchAccents };
        else return;
        await PesquisarAsync(0);
    }

    private async Task PesquisarAsync(int espera)
    {
        _buscaCts?.Cancel();
        var cts = _buscaCts = new CancellationTokenSource();
        string consulta = (CampoBusca.Text ?? "").Trim();
        if (consulta.Length == 0)
        {
            _destaques.Limpar();
            ContadorBusca.Text = "";
            return;
        }
        ContadorBusca.Text = "Pesquisando…";
        try
        {
            if (espera > 0) await Task.Delay(espera, cts.Token);
            string arquivo = _arquivoAberto;
            var opcoes = _opcoesBusca;
            var achados = await Task.Run(() =>
            {
                var palavras = _palavrasDe == arquivo ? _palavras : null;
                if (palavras is null)
                {
                    palavras = PdfTextLayout.AllWords(arquivo, cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    _palavras = palavras;
                    _palavrasDe = arquivo;
                }
                return PdfSearch.Find(palavras, consulta, opcoes, cts.Token);
            }, cts.Token);
            if (cts.IsCancellationRequested) return;

            // Começa no primeiro resultado da página que está na tela (ou depois dela).
            int inicial = achados.FindIndex(a => a.Page >= _paginaAtual);
            _destaques.Definir(achados, Math.Max(0, inicial));
            AtualizarContador();
            if (achados.Count > 0) await MostrarAchadoAtualAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (!cts.IsCancellationRequested) ContadorBusca.Text = "Não foi possível pesquisar.";
        }
    }

    private void AtualizarContador()
    {
        int total = _destaques.Achados.Count;
        string mais = total >= PdfSearch.MaxHits ? "+" : "";
        ContadorBusca.Text = total == 0 ? "Nada encontrado" : $"{_destaques.Atual + 1} de {total}{mais}";
    }

    private void OnBuscaAnterior(object? sender, TappedEventArgs e) => _ = MoverAchadoAsync(-1);

    private void OnBuscaProximo(object? sender, TappedEventArgs e) => _ = MoverAchadoAsync(+1);

    private async Task MoverAchadoAsync(int passo)
    {
        int total = _destaques.Achados.Count;
        if (total == 0) return;
        _destaques.DefinirAtual((_destaques.Atual + passo + total) % total);
        AtualizarContador();
        await MostrarAchadoAtualAsync();
    }

    /// <summary>Leva o resultado atual à tela: no modo zoom, centra nele; na lista, rola até a página se ele não está visível.</summary>
    private async Task MostrarAchadoAtualAsync()
    {
        if (_destaques.Atual < 0 || _destaques.Atual >= _destaques.Achados.Count) return;
        var achado = _destaques.Achados[_destaques.Atual];
        if (achado.Page < 0 || achado.Page >= _itens.Count) return;
        var tamanho = _renderer.PageSize(achado.Page);
        var caixa = achado.Boxes.Count > 0 ? achado.Boxes[0] : default;
        double fx = tamanho.Width <= 0 ? 0.5 : Math.Clamp((caixa.X + caixa.Width / 2) / tamanho.Width, 0, 1);
        double fy = tamanho.Height <= 0 ? 0.5 : Math.Clamp((caixa.Y + caixa.Height / 2) / tamanho.Height, 0, 1);

        if (Zoom.EstaAberto)
        {
            Zoom.IrPara(_itens[achado.Page], fx, fy);
            return;
        }
        bool visivel = achado.Page > _primeiroVisivel && achado.Page < _ultimoVisivel;
        if (!visivel) await GoToPageAsync(achado.Page);
    }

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

    private async Task TrocarAsync(Task fecharAnterior)
    {
        try { await fecharAnterior; } // o leitor de páginas do arquivo anterior termina de fechar antes de abrir o novo
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        await CarregarAsync();
    }

    private async Task CarregarAsync()
    {
        string caminho = _caminho!;
        try
        {
            await (_larguraPronta?.Task ?? Task.CompletedTask);

            PasswordState estado;
            try { estado = await Task.Run(() => DocumentPreparer.Inspect(caminho)); }
            catch (Exception) { estado = PasswordState.None; } // o PDFsharp não leu: deixa o leitor do aparelho tentar

            _estado = estado;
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
            await AbrirNoRendererAsync(arquivo);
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
        BotaoBusca.IsVisible = true;
        AtivarModos();
        ViewerActions.RaiseOpened(this);
        return true;
    }

    // ---------------------------------------------------------------- barra de modos (Services/ViewerModes)

    /// <summary>Liga os botões dos modos que alguma parte do app registrou.</summary>
    private void AtivarModos()
    {
        foreach (var botao in new[] { ModoComentar, ModoEditar, ModoAssinar, ModoOrganizar })
        {
            bool existe = ViewerModes.Find(botao.ClassId) is not null;
            botao.IsEnabled = existe;
            botao.Opacity = existe ? 1 : 0.4;
            SemanticProperties.SetDescription(botao, existe ? botao.ClassId : $"{botao.ClassId}, indisponível");
        }
    }

    private bool _entrandoNoModo;

    private async void OnModo(object? sender, TappedEventArgs e)
    {
        if (_entrandoNoModo || !_carregou || sender is not VisualElement { ClassId: { } nome }) return;
        if (ViewerModes.Find(nome) is not { } modo) return;
        _entrandoNoModo = true;
        try
        {
            await modo.Enter(this);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: modo {nome} falhou: {ex}");
            ShowMessage($"Não foi possível abrir {nome}.");
        }
        finally
        {
            _entrandoNoModo = false;
        }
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
        _primeiroVisivel = _ultimoVisivel = paginaInicial;
        double largura = Width - 2 * MargemPagina;
        var itens = new List<PageItem>(_renderer.PageCount);
        for (int i = 0; i < _renderer.PageCount; i++)
        {
            var tamanho = _renderer.PageSize(i);
            double altura = tamanho.Width <= 0 ? largura * 1.4 : largura * tamanho.Height / tamanho.Width;
            itens.Add(new PageItem(i, largura, altura, _renderer, _destaques, _comentarios));
        }
        _itens = itens;
        _inicios = new double[itens.Count];
        // Sem cabeçalho na lista (ele conta como posição no ScrollTo do Android): cada item tem 6 dp de folga em cima e embaixo.
        double y = MargemPagina / 2;
        for (int i = 0; i < itens.Count; i++) { _inicios[i] = y; y += itens[i].HeightDp + MargemPagina; }
        Paginas.ItemsSource = itens;
        AtualizarPilula(paginaInicial);
        Pilula.IsVisible = true;
        _paginaAlvo = paginaInicial > 0 ? paginaInicial : -1;
        _alvoAte = DateTime.UtcNow.AddSeconds(2);
        if (paginaInicial > 0) Dispatcher.Dispatch(() => Paginas.ScrollTo(paginaInicial, position: ScrollToPosition.Start, animate: false));
    }

    private void OnRolou(object? sender, ItemsViewScrolledEventArgs e)
    {
        // O VerticalOffset do Android não é absoluto depois de um ScrollTo, então a página vem só dos índices visíveis:
        // a que está no centro da janela (a que mais aparece).
        if (_itens.Count == 0) return;
        _primeiroVisivel = e.FirstVisibleItemIndex;
        _ultimoVisivel = e.LastVisibleItemIndex;
        if (_paginaAlvo >= 0 && DateTime.UtcNow > _alvoAte) _paginaAlvo = -1;
        if (_paginaAlvo >= 0)
        {
            if (_paginaAlvo < _primeiroVisivel || _paginaAlvo > _ultimoVisivel) return; // ainda a caminho
            _paginaAlvo = -1;
        }
        int melhor = e.CenterItemIndex >= 0 ? e.CenterItemIndex : e.FirstVisibleItemIndex;
        if (melhor >= 0 && melhor < _itens.Count) AtualizarPilula(melhor);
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
        if (_carregou && _itens.Count > 0 && _paginaAtual > 0)
        {
            // Voltou de uma tela por cima (ex.: Propriedades): a lista pode ter voltado ao topo; recoloca na página em que estava.
            int pagina = _paginaAtual;
            _paginaAlvo = pagina;
            _alvoAte = DateTime.UtcNow.AddSeconds(2);
            Dispatcher.Dispatch(() => Paginas.ScrollTo(pagina, position: ScrollToPosition.Start, animate: false));
        }
        if (Shell.Current is { } shell) { shell.Navigating -= AoNavegar; shell.Navigating += AoNavegar; }
        KeyboardInsets.Changed += AoMudarTeclado;
        AoMudarTeclado(KeyboardInsets.Height);
    }

    private void AoMudarTeclado(double altura) => Folha.Padding = new Thickness(0, 0, 0, altura);

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        KeyboardInsets.Changed -= AoMudarTeclado;
        if (Shell.Current is { } shell) shell.Navigating -= AoNavegar;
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
        FolhaSair.IsVisible = qual == FolhaSair;
        FolhaGenerica.IsVisible = qual == FolhaGenerica;
        Folha.IsVisible = true;
    }

    private void FecharFolha()
    {
        Folha.IsVisible = false;
        bool eraGenerica = FolhaGenerica.IsVisible;
        FolhaSenha.IsVisible = FolhaPagina.IsVisible = FolhaSair.IsVisible = FolhaGenerica.IsVisible = false;
        if (eraGenerica)
        {
            FolhaGenericaRolagem.Content = null;
            var fechada = _folhaFechada;
            _folhaFechada = null;
            fechada?.Invoke();
        }
        _ = CampoSenha.HideSoftInputAsync(CancellationToken.None);
        _ = CampoPagina.HideSoftInputAsync(CancellationToken.None);
        CampoSenha.Unfocus();
        CampoPagina.Unfocus();
    }

    private void OnToqueFora(object? sender, TappedEventArgs e)
    {
        if (FolhaPagina.IsVisible || FolhaGenerica.IsVisible) FecharFolha(); // a folha da senha só fecha pelo Cancelar
        else if (FolhaSair.IsVisible) OnSairCancelar(null, EventArgs.Empty);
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
            CampoSenha.Text = ""; // a senha não fica na tela nem em disco; só na memória, para proteger o PDF de novo ao salvar
            _doc.Senha = senha;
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

    private async void OnVoltar(object? sender, TappedEventArgs e)
    {
        if (BarraBusca.IsVisible) { FecharBusca(); return; }
        await TentarSairAsync(null);
    }

    /// <summary>Sai do visualizador; com alterações não salvas, pergunta antes (Salvar / Descartar / Cancelar).</summary>
    private async Task TentarSairAsync(string? destino)
    {
        await _comentarios.ConfirmarPendenteAsync(); // o desenho que ainda não foi gravado conta como alteração
        if (_doc.TemAlteracoes && !_saindo)
        {
            _destinoPendente = destino;
            MostrarFolha(FolhaSair);
            return;
        }
        await SairAsync(destino);
    }

    private async Task SairAsync(string? destino)
    {
        _saindo = true;
        _destinoPendente = null;
        FecharFolha();
        await Shell.Current.GoToAsync(destino ?? "..");
    }

    private async void OnSairSalvar(object? sender, EventArgs e)
    {
        string? destino = _destinoPendente;
        FecharFolha();
        if (await SaveAsync()) await SairAsync(destino);
    }

    private async void OnSairDescartar(object? sender, EventArgs e) => await SairAsync(_destinoPendente);

    private void OnSairCancelar(object? sender, EventArgs e)
    {
        _destinoPendente = null;
        FecharFolha();
    }

    /// <summary>Qualquer outro caminho para fora (ex.: "Abrir com" trocando o arquivo) também passa pela pergunta.</summary>
    private void AoNavegar(object? sender, ShellNavigatingEventArgs e)
    {
        if (_saindo || !_doc.TemAlteracoes || Shell.Current?.CurrentPage != this) return;
        if (e.Source is ShellNavigationSource.Push or ShellNavigationSource.Insert) return;
        e.Cancel();
        _destinoPendente = e.Target?.Location.OriginalString;
        MostrarFolha(FolhaSair);
    }

    /// <summary>Voltar do Android: fecha a folha, depois a pesquisa, depois sai do zoom, depois pergunta sobre alterações e volta ao Início.</summary>
    protected override bool OnBackButtonPressed()
    {
        if (Folha.IsVisible)
        {
            if (FolhaSenha.IsVisible) OnSenhaCancelar(null, EventArgs.Empty);
            else if (FolhaSair.IsVisible) OnSairCancelar(null, EventArgs.Empty);
            else FecharFolha();
            return true;
        }
        if (BackHandler?.Invoke() == true) return true;
        if (BarraBusca.IsVisible)
        {
            FecharBusca();
            return true;
        }
        if (Zoom.EstaAberto)
        {
            Zoom.Fechar();
            return true;
        }
        if (_doc.TemAlteracoes && !_saindo)
        {
            _ = TentarSairAsync(null);
            return true;
        }
        return base.OnBackButtonPressed();
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        // Uma tela por cima (PushModalAsync: Propriedades, Marcadores…) também chega aqui, mas o documento continua aberto.
        if (Navigation.ModalStack.Count > 0 || (args.DestinationPage is { } destino && Navigation.ModalStack.Contains(destino))) return;
        _ = FecharDocumento();
    }

    /// <summary>Esquece o documento aberto (histórico, senha, sessões, cópias temporárias). Devolve a limpeza em segundo plano.</summary>
    private Task FecharDocumento()
    {
        if (_carregou) ViewerActions.RaiseClosed(this);
        _comentarios.Reiniciar();
        _carregou = false; // o Shell pode reaproveitar esta tela para outro arquivo (ou o mesmo): aí ela recarrega de verdade
        _avisouAlteracao = false;
        _saindo = false;
        _avisoTimer?.Stop();
        _buscaCts?.Cancel();
        _destaques.Limpar();
        Paginas.ItemsSource = null;
        string[] copias = [.. _copiasTemporarias];
        _copiasTemporarias.Clear();
        string? exibicao = _copiaExibicao;
        _copiaExibicao = null;
        var doc = _doc;
        _doc = new DocumentoEditavel();
        AtualizarEdicao(); // a tela pode ser reaproveitada para outro arquivo: desfazer/refazer não podem ficar com o estado do anterior
        return Task.Run(async () =>
        {
            await _renderer.DisposeAsync();
            doc.Dispose(); // depois do renderer: ele pode estar lendo uma versão da cópia de trabalho
            CopiaDeExibicao.Apagar(exibicao);
            foreach (string c in copias) DocumentPreparer.Apagar(c);
        });
    }
}
