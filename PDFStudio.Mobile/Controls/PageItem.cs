using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Documento;

namespace PDFStudio.Mobile.Controls;

/// <summary>Uma página do documento: índice, tamanho em dp na tela, o renderer que a desenha e os destaques da pesquisa (se houver).</summary>
public sealed record PageItem(int Index, double WidthDp, double HeightDp, IPageRenderer Renderer, DestaquesBusca? Destaques = null)
{
    public PageItem Scaled(double factor) => this with { WidthDp = WidthDp * factor, HeightDp = HeightDp * factor };
}
