using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Comentar;

/// <summary>
/// Único lugar que converte "ponto da página" ⇄ "pixel (dp) na tela". Os comentários do Core falam em pontos PDF
/// (1/72 pol.) a partir do canto superior esquerdo da página <b>como ela aparece</b>: o Core já aplica o recorte
/// (/CropBox) e a rotação (/Rotate). O PdfRenderer do Android também desenha a página já recortada e girada, e
/// <see cref="Services.IPageRenderer.PageSize"/> devolve esse mesmo tamanho. Por isso aqui só existe uma escala:
/// dp por ponto = largura da página na tela ÷ largura da página em pontos.
/// </summary>
public readonly record struct PageViewport(double LarguraDp, SizeF PaginaPt)
{
    /// <summary>Quantos dp tem um ponto da página (muda com o zoom).</summary>
    public double Escala => PaginaPt.Width <= 0 || LarguraDp <= 0 ? 1 : LarguraDp / PaginaPt.Width;

    public bool Valido => PaginaPt.Width > 0 && PaginaPt.Height > 0 && LarguraDp > 0;

    public PointF ParaDp(double xPt, double yPt) => new((float)(xPt * Escala), (float)(yPt * Escala));

    public PointF ParaPt(double xDp, double yDp)
    {
        double k = Escala;
        return new PointF(
            (float)Math.Clamp(xDp / k, 0, PaginaPt.Width),
            (float)Math.Clamp(yDp / k, 0, PaginaPt.Height));
    }

    public RectF ParaDp(RectF pt) => new((float)(pt.X * Escala), (float)(pt.Y * Escala), (float)(pt.Width * Escala), (float)(pt.Height * Escala));

    public RectF ParaPt(RectF dp)
    {
        double k = Escala;
        return new RectF((float)(dp.X / k), (float)(dp.Y / k), (float)(dp.Width / k), (float)(dp.Height / k));
    }

    /// <summary>Distância em dp convertida para pontos da página (para tolerâncias de toque).</summary>
    public double DpParaPt(double dp) => dp / Escala;
}
