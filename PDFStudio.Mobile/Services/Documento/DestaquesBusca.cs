using PDFStudio.Core;

namespace PDFStudio.Mobile.Services.Documento;

/// <summary>
/// Resultados da pesquisa que as páginas desenham por cima (na lista e no modo zoom). Um objeto por documento aberto;
/// as páginas ouvem <see cref="Mudou"/> e se redesenham. As caixas estão em pontos PDF, como vêm do Core.
/// </summary>
public sealed class DestaquesBusca
{
    private IReadOnlyList<SearchHit> _achados = [];
    private Dictionary<int, List<int>> _porPagina = [];
    private int _atual = -1;

    public event EventHandler? Mudou;

    public IReadOnlyList<SearchHit> Achados => _achados;
    public int Atual => _atual;

    public void Definir(IReadOnlyList<SearchHit> achados, int atual)
    {
        _achados = achados;
        _porPagina = [];
        for (int i = 0; i < achados.Count; i++)
        {
            if (!_porPagina.TryGetValue(achados[i].Page, out var lista)) _porPagina[achados[i].Page] = lista = [];
            lista.Add(i);
        }
        _atual = achados.Count == 0 ? -1 : Math.Clamp(atual, 0, achados.Count - 1);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void DefinirAtual(int atual)
    {
        _atual = _achados.Count == 0 ? -1 : Math.Clamp(atual, 0, _achados.Count - 1);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void Limpar() => Definir([], -1);

    /// <summary>Caixas a pintar na página (e se são as do resultado atual).</summary>
    public IEnumerable<(SearchBox Caixa, bool EAtual)> DaPagina(int pagina)
    {
        if (!_porPagina.TryGetValue(pagina, out var indices)) yield break;
        foreach (int i in indices)
            foreach (var caixa in _achados[i].Boxes)
                yield return (caixa, i == _atual);
    }
}
