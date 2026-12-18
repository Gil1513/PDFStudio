using Microsoft.Maui.Graphics;
using PDFStudio.Core;

namespace PDFStudio.Mobile.Comentar;

// Seleção de texto (realçar/sublinhar/riscar e copiar) e as palavras das páginas.
public sealed partial class SessaoComentario
{
    /// <summary>Seleção de texto: palavras de A a B (índices na lista de palavras da página, A ≤ B).</summary>
    private sealed record SelTexto(int Pagina, int A, int B);

    private SelTexto? _selTexto;
    private readonly Dictionary<int, List<TextWord>> _palavras = [];
    private readonly HashSet<int> _carregando = [];
    private string? _palavrasDe;

    public bool TemSelecaoDeTexto => _selTexto is not null;

    private List<TextWord>? PalavrasEmCache(int pagina) =>
        _palavrasDe == _host.CurrentFile && _palavras.TryGetValue(pagina, out var l) ? l : null;

    /// <summary>Lê as palavras da página em segundo plano (uma vez por versão do arquivo) e avisa a página quando chegam.</summary>
    private void GarantirPalavras(int pagina)
    {
        string arquivo = _host.CurrentFile;
        if (_palavrasDe != arquivo)
        {
            _palavras.Clear();
            _carregando.Clear();
            _palavrasDe = arquivo;
        }
        if (_palavras.ContainsKey(pagina) || !_carregando.Add(pagina)) return;
        _ = Task.Run(() =>
        {
            var lista = PdfTextLayout.Words(arquivo, pagina);
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_palavrasDe != arquivo) return;
                _palavras[pagina] = lista;
                _carregando.Remove(pagina);
                Notificar(pagina);
            });
        });
    }

    private const int SemAncora = -2;

    private int PalavraMaisProxima(int pagina, double x, double y)
    {
        var palavras = PalavrasEmCache(pagina);
        if (palavras is null || palavras.Count == 0) return -1;
        int melhor = 0;
        double menor = double.MaxValue;
        for (int i = 0; i < palavras.Count; i++)
        {
            double d = palavras[i].DistanceTo(x, y);
            if (d < menor) { menor = d; melhor = i; }
        }
        return melhor;
    }

    private void AtualizarSelecaoPorArrasto(int pagina, PointF pt)
    {
        if (_ancora == SemAncora) return;
        if (_ancora < 0) _ancora = PalavraMaisProxima(pagina, _ptInicio.X, _ptInicio.Y); // as palavras chegaram depois do começo
        if (_ancora < 0) return;
        // A alça fica embaixo da linha: procura a palavra um pouco acima do dedo para o dedo não esconder o que se escolhe.
        double y = _modo == Modo.AlcaTexto ? pt.Y - 7 : pt.Y;
        int b = PalavraMaisProxima(pagina, pt.X, y);
        if (b < 0) return;
        _selTexto = new SelTexto(pagina, Math.Min(_ancora, b), Math.Max(_ancora, b));
    }

    private int? AlcaDeTextoProxima(SelTexto st, PointF pt, PageViewport vp)
    {
        var palavras = PalavrasEmCache(st.Pagina);
        if (palavras is null || st.B >= palavras.Count) return null;
        double tol = vp.DpParaPt(AlvoDp);
        double dIni = Distancia(pt, palavras[st.A].X, palavras[st.A].Bottom);
        double dFim = Distancia(pt, palavras[st.B].Right, palavras[st.B].Bottom);
        if (Math.Min(dIni, dFim) > tol) return null;
        return dIni <= dFim ? 0 : 1;
    }

    private static double Distancia(PointF p, double x, double y) => Math.Sqrt(Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2));

    private List<TextWord> PalavrasSelecionadas()
    {
        if (_selTexto is not { } st || PalavrasEmCache(st.Pagina) is not { } palavras || st.B >= palavras.Count) return [];
        return palavras.Skip(st.A).Take(st.B - st.A + 1).ToList();
    }

    private void LimparSelecaoDeTexto()
    {
        if (_selTexto is null) return;
        int pagina = _selTexto.Pagina;
        _selTexto = null;
        _host.ShowFloatingBar(null);
        Notificar(pagina);
    }

    /// <summary>Menu que aparece colado à seleção: no modo Comentar, marcar ou copiar; em Ler, só copiar.</summary>
    private void MostrarBarraSelecaoTexto()
    {
        if (_selTexto is null) return;
        var itens = new List<(string Icone, string Texto, Func<Task> Acao)>();
        if (Ativo)
        {
            itens.Add(("realce", "Realçar", () => MarcarSelecaoAsync(AnnotationKind.Highlight)));
            itens.Add(("sublinhar", "", () => MarcarSelecaoAsync(AnnotationKind.Underline)));
            itens.Add(("riscar", "", () => MarcarSelecaoAsync(AnnotationKind.StrikeOut)));
        }
        itens.Add(("copiar", "Copiar", CopiarSelecaoAsync));
        _host.ShowFloatingBar(Interface.BarraFlutuante(itens, ["Realçar", "Sublinhar", "Riscar", "Copiar"]));
    }

    private async Task CopiarSelecaoAsync()
    {
        string texto = PdfTextLayout.TextOf(PalavrasSelecionadas());
        if (texto.Length == 0) return;
        await Clipboard.Default.SetTextAsync(texto);
        LimparSelecaoDeTexto();
        _host.ShowMessage("Texto copiado");
    }

    private static AnnotationKind TipoDaFerramenta(Ferramenta f) => f switch
    {
        Ferramenta.Sublinhar => AnnotationKind.Underline,
        Ferramenta.Riscar => AnnotationKind.StrikeOut,
        _ => AnnotationKind.Highlight,
    };

    private Task GravarMarcacaoAsync(Ferramenta f)
    {
        if (_selTexto is null)
        {
            // Nada foi selecionado: ou a página não tem texto, ou as palavras ainda não tinham chegado.
            if (_pagGesto >= 0 && PalavrasEmCache(_pagGesto) is { Count: 0 })
                _host.ShowMessage("Esta página não tem texto para marcar (pode ser uma imagem escaneada).");
            return Task.CompletedTask;
        }
        return MarcarSelecaoAsync(TipoDaFerramenta(f));
    }

    private async Task MarcarSelecaoAsync(AnnotationKind tipo)
    {
        var selecionadas = PalavrasSelecionadas();
        if (selecionadas.Count == 0 || _selTexto is not { } st) return;
        var linhas = PdfTextLayout.LineRects(selecionadas);
        string texto = PdfTextLayout.TextOf(selecionadas);
        int pagina = st.Pagina;
        var cor = AnnotationColor.FromHex(tipo == AnnotationKind.Highlight ? CorRealceHex : CorComentarioHex);
        var estilo = new AnnotationStyle(cor, LineWidth: 1);
        string autor = Autor;
        _host.ShowFloatingBar(null);
        string rotulo = tipo switch { AnnotationKind.Underline => "Sublinhar", AnnotationKind.StrikeOut => "Riscar", _ => "Realçar" };
        await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddTextMarkup(entrada, pagina, tipo, linhas, estilo, autor, saida, texto), rotulo);
        _selTexto = null;
        Notificar(pagina);
    }
}
