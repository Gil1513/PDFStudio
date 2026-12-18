using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Recursos;

/// <summary>
/// Ler em voz alta (a voz é a do Android): divide o texto em frases com <see cref="ReadAloud"/> a partir da página
/// que está na tela, fala uma a uma e leva o visualizador para a página da frase. Uma leitura por vez.
/// </summary>
public sealed class LeitorEmVoz
{
    private static LeitorEmVoz? _atual;

    private readonly IViewerHost _host;
    private readonly BarraOuvir _barra = new();
    private List<ReadingChunk> _trechos = [];
    private int _indice;
    private bool _tocando;
    private int _geracao;
    private CancellationTokenSource? _fala;
    private SpeechOptions? _opcoes;

    private LeitorEmVoz(IViewerHost host)
    {
        _host = host;
        _barra.TocarPausar += (_, _) => AlternarTocar();
        _barra.Anterior += (_, _) => Pular(-1);
        _barra.Proximo += (_, _) => Pular(+1);
        _barra.Parar += (_, _) => Parar();
    }

    /// <summary>A pessoa saiu do documento: a leitura acaba (registrado em <see cref="ViewerActions.DocumentClosed"/>).</summary>
    internal static void AoFecharDocumento(IViewerHost host)
    {
        if (_atual is { } leitor && ReferenceEquals(leitor._host, host)) leitor.Parar(tirarPainel: false);
    }

    /// <summary>Menu ⋮ "Ouvir": começa a ler da página que está na tela (ou para, se já estava lendo este documento).</summary>
    public static async Task IniciarAsync(IViewerHost host)
    {
        if (_atual is { } anterior)
        {
            bool mesmo = ReferenceEquals(anterior._host, host);
            anterior.Parar(tirarPainel: mesmo);
            if (mesmo) return;
        }

        string arquivo = host.CurrentFile;
        int pagina = host.CurrentPage;
        var (todos, daqui) = await Task.Run(() =>
        {
            var palavras = PdfTextLayout.AllWords(arquivo);
            return (ReadAloud.Chunks(palavras, 0), ReadAloud.Chunks(palavras, pagina));
        });
        if (todos.Count == 0)
        {
            await host.Page.DisplayAlertAsync("Ouvir", "Este PDF não tem texto para ler (pode ser uma imagem escaneada).", "OK");
            return;
        }
        if (daqui.Count == 0)
        {
            await host.Page.DisplayAlertAsync("Ouvir", "Não há mais texto para ler daqui até o fim do documento. Volte a uma página anterior e tente de novo.", "OK");
            return;
        }

        var leitor = new LeitorEmVoz(host) { _trechos = daqui };
        _atual = leitor;
        await leitor.PrepararVozAsync();
        host.ShowPanel(leitor._barra);
        leitor.Tocar();
    }

    /// <summary>Voz em português do Brasil, ou qualquer português, ou a voz padrão do aparelho.</summary>
    private async Task PrepararVozAsync()
    {
        try
        {
            var locais = (await TextToSpeech.Default.GetLocalesAsync()).ToList();
            var escolhido = locais.FirstOrDefault(l => l.Language.Equals("pt", StringComparison.OrdinalIgnoreCase) && l.Country.Equals("BR", StringComparison.OrdinalIgnoreCase))
                ?? locais.FirstOrDefault(l => l.Language.Equals("pt", StringComparison.OrdinalIgnoreCase));
            _opcoes = new SpeechOptions { Locale = escolhido };
            if (escolhido is null) _host.ShowMessage("Sem voz em português neste aparelho: lendo com a voz padrão.");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _opcoes = new SpeechOptions();
        }
    }

    private void AlternarTocar()
    {
        if (_tocando) Pausar();
        else Tocar();
    }

    private void Tocar()
    {
        _tocando = true;
        Recomecar();
    }

    private void Pausar()
    {
        _tocando = false;
        _geracao++;
        _fala?.Cancel();
        Atualizar();
    }

    private void Pular(int passo)
    {
        int novo = Math.Clamp(_indice + passo, 0, _trechos.Count - 1);
        if (novo == _indice && passo > 0) { Parar(); return; } // passou do último trecho
        _indice = novo;
        if (_tocando) Recomecar();
        else
        {
            Atualizar();
            _ = _host.GoToPageAsync(_trechos[_indice].Page);
        }
    }

    /// <summary>Corta a fala atual e começa a ler do trecho de <see cref="_indice"/> em diante.</summary>
    private void Recomecar()
    {
        int geracao = ++_geracao;
        _fala?.Cancel();
        _ = LerAsync(geracao);
    }

    private async Task LerAsync(int geracao)
    {
        try
        {
            while (_tocando && geracao == _geracao && _indice < _trechos.Count)
            {
                var trecho = _trechos[_indice];
                if (trecho.Page != _host.CurrentPage) await _host.GoToPageAsync(trecho.Page);
                Atualizar();
                var fala = _fala = new CancellationTokenSource();
                try
                {
                    await TextToSpeech.Default.SpeakAsync(trecho.Text, _opcoes, fala.Token);
                }
                catch (OperationCanceledException)
                {
                    return; // pausou, pulou ou parou: quem cancelou já decidiu o que vem depois
                }
                if (geracao != _geracao) return;
                _indice++;
            }
            if (geracao == _geracao && _indice >= _trechos.Count)
            {
                Parar();
                _host.ShowMessage("Fim da leitura.");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (geracao != _geracao) return;
            Parar();
            _host.ShowMessage("A voz do aparelho não respondeu. Confira em Configurações do Android, Texto para fala.");
        }
    }

    private void Atualizar()
    {
        var trecho = _trechos[Math.Min(_indice, _trechos.Count - 1)];
        _barra.Mostrar($"Página {trecho.Page + 1} de {_host.PageCount}", trecho.Text, _tocando);
    }

    private void Parar(bool tirarPainel = true)
    {
        _tocando = false;
        _geracao++;
        _fala?.Cancel();
        if (ReferenceEquals(_atual, this)) _atual = null;
        if (tirarPainel) _host.ShowPanel(null);
    }
}
