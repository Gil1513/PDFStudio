using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Controls;

/// <summary>Uma página do documento: índice, tamanho em dp na tela e o renderer que a desenha.</summary>
public sealed record PageItem(int Index, double WidthDp, double HeightDp, IPageRenderer Renderer)
{
    public PageItem Scaled(double factor) => this with { WidthDp = WidthDp * factor, HeightDp = HeightDp * factor };
}
