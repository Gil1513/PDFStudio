namespace PDFStudio.Mobile.Converter;

/// <summary>Um botão da tela de resultado.</summary>
internal sealed record AcaoFolha(string Rotulo, bool Primaria, Func<Task> Executar);

/// <summary>
/// Tela de uma ferramenta de conversão, que sobe por cima do visualizador ou da aba Ferramentas: opções → andamento
/// (com Cancelar) → resultado com botões. Cada ferramenta monta as suas opções e diz o que fazer; o resto é daqui.
/// </summary>
public partial class FolhaConversao : ContentPage
{
    private CancellationTokenSource _cancelar = new();
    private Func<Task>? _aoConfirmar;
    private readonly List<Func<Task>> _aoFechar = [];
    private bool _fechando;
    private bool _trabalhando;

    public FolhaConversao(string titulo)
    {
        InitializeComponent();
        Barra.Titulo = titulo;
    }

    /// <summary>Cancelamento do trabalho em andamento (renovado a cada <see cref="MostrarAndamento"/>).</summary>
    internal CancellationToken Cancelamento => _cancelar.Token;

    /// <summary>Roda ao fechar a folha (soltar renderer, apagar temporários).</summary>
    internal void AoFechar(Func<Task> acao) => _aoFechar.Add(acao);

    internal void DefinirOpcoes(View conteudo, string textoBotao, Func<Task> aoConfirmar)
    {
        Opcoes.Clear();
        Opcoes.Add(conteudo);
        BotaoAcao.Text = textoBotao;
        SemanticProperties.SetDescription(BotaoAcao, textoBotao);
        _aoConfirmar = aoConfirmar;
        VerOpcoes();
    }

    /// <summary>Volta a mostrar as opções (depois de um erro ou de cancelar).</summary>
    internal void VerOpcoes()
    {
        _trabalhando = false;
        Andamento.IsVisible = false;
        Resultado.IsVisible = false;
        Opcoes.IsVisible = true;
        Rodape.IsVisible = true;
        BotaoAcao.IsEnabled = _acaoHabilitada;
    }

    private bool _acaoHabilitada = true;

    /// <summary>Liga/desliga o botão principal das opções (fica apagado quando não dá para continuar).</summary>
    internal bool AcaoHabilitada
    {
        set
        {
            _acaoHabilitada = value;
            BotaoAcao.IsEnabled = value;
            BotaoAcao.Opacity = value ? 1 : 0.4;
        }
    }

    internal void MostrarAndamento(string texto)
    {
        _cancelar.Dispose();
        _cancelar = new CancellationTokenSource();
        _trabalhando = true;
        Opcoes.IsVisible = false;
        Resultado.IsVisible = false;
        Rodape.IsVisible = false;
        Andamento.IsVisible = true;
        AndamentoTexto.Text = texto;
        AndamentoBarra.Progress = 0;
        AndamentoDetalhe.Text = "";
        BotaoCancelar.IsEnabled = true;
        BotaoCancelar.IsVisible = true;
        AndamentoBarra.IsVisible = true;
        Girando.IsRunning = false;
        Girando.IsVisible = false;
        SemanticProperties.SetDescription(AndamentoBarra, texto);
    }

    /// <summary>Tela de espera sem barra (lendo o arquivo, sem saber quanto falta).</summary>
    internal void MostrarEspera(string texto)
    {
        MostrarAndamento(texto);
        AndamentoBarra.IsVisible = false;
        BotaoCancelar.IsVisible = false;
        Girando.IsVisible = true;
        Girando.IsRunning = true;
    }

    /// <summary>De qualquer thread. <paramref name="fracao"/> de 0 a 1.</summary>
    internal void Andar(double fracao, string? detalhe = null) => MainThread.BeginInvokeOnMainThread(() =>
    {
        _ = AndamentoBarra.ProgressTo(Math.Clamp(fracao, 0, 1), 120, Easing.Linear);
        if (detalhe is not null) AndamentoDetalhe.Text = detalhe;
    });

    internal void MostrarResultado(string titulo, string detalhe, IReadOnlyList<AcaoFolha> acoes, bool sucesso = true)
    {
        _trabalhando = false;
        Opcoes.IsVisible = false;
        Andamento.IsVisible = false;
        Rodape.IsVisible = false;
        Resultado.IsVisible = true;
        ResultadoTitulo.Text = titulo;
        ResultadoDetalhe.Text = detalhe;
        ResultadoAviso.IsVisible = false;
        ResultadoIcone.Nome = sucesso ? "check" : "alerta";
        Montagem.Tema(ResultadoIcone, Controls.Icone.CorProperty, sucesso ? "Sucesso" : "Alerta");

        ResultadoBotoes.Clear();
        foreach (var acao in acoes)
        {
            var botao = Montagem.Botao(acao.Rotulo, acao.Primaria);
            botao.Clicked += async (_, _) => await ExecutarAcaoAsync(botao, acao);
            ResultadoBotoes.Add(botao);
        }
        SemanticProperties.SetDescription(ResultadoTitulo, titulo);
    }

    /// <summary>Erro na tela, com o caminho de volta para as opções.</summary>
    internal void MostrarErro(string titulo, string mensagem) =>
        MostrarResultado(titulo, mensagem, [new AcaoFolha("Voltar às opções", true, () => { VerOpcoes(); return Task.CompletedTask; })], sucesso: false);

    /// <summary>Uma frase curta de confirmação no resultado ("Salvo em foto.png").</summary>
    internal void Avisar(string texto)
    {
        ResultadoAviso.Text = texto;
        ResultadoAviso.IsVisible = true;
    }

    internal async Task FecharAsync()
    {
        if (_fechando) return;
        _fechando = true;
        if (_trabalhando) _cancelar.Cancel();
        foreach (var acao in _aoFechar)
        {
            try { await acao(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"PDFStudio: ao fechar a conversão: {ex.Message}"); }
        }
        _aoFechar.Clear();
        if (Navigation.ModalStack.Contains(this)) await Navigation.PopModalAsync();
    }

    private async Task ExecutarAcaoAsync(Button botao, AcaoFolha acao)
    {
        botao.IsEnabled = false;
        try
        {
            await acao.Executar();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: {acao.Rotulo}: {ex}");
            await DisplayAlertAsync("Não foi possível concluir", Falhas.Mensagem(ex, "concluir"), "OK");
        }
        finally
        {
            botao.IsEnabled = true;
        }
    }

    private async void OnAcao(object? sender, EventArgs e)
    {
        if (_aoConfirmar is null) return;
        BotaoAcao.IsEnabled = false;
        try { await _aoConfirmar(); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            MostrarErro("Não foi possível continuar", Falhas.Mensagem(ex, "continuar"));
        }
        finally { if (Opcoes.IsVisible) BotaoAcao.IsEnabled = _acaoHabilitada; }
    }

    private void OnCancelar(object? sender, EventArgs e)
    {
        BotaoCancelar.IsEnabled = false;
        AndamentoTexto.Text = "Cancelando…";
        _cancelar.Cancel();
    }

    private async void OnVoltar(object? sender, EventArgs e) => await FecharAsync();

    protected override bool OnBackButtonPressed()
    {
        _ = FecharAsync();
        return true;
    }
}
