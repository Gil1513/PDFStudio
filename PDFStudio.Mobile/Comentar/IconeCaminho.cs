using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Comentar;

/// <summary>Ícone de traço feito de um caminho SVG próprio (24x24, traço 2). Existe só para o cursor da ferramenta "Selecionar",
/// que não está na lista de ícones do app (<c>Controls/IconData</c>).</summary>
public sealed class IconeCaminho : GraphicsView, IDrawable
{
    public static readonly BindableProperty CorProperty =
        BindableProperty.Create(nameof(Cor), typeof(Color), typeof(IconeCaminho), Colors.Black, propertyChanged: (b, _, _) => ((IconeCaminho)b).Invalidate());

    public Color Cor { get => (Color)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    private readonly PathF _caminho;

    public IconeCaminho(string caminhoSvg)
    {
        _caminho = PathBuilder.Build(caminhoSvg);
        WidthRequest = 24;
        HeightRequest = 24;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        InputTransparent = true;
        Drawable = this;
    }

    public void Draw(ICanvas canvas, RectF dirty)
    {
        canvas.SaveState();
        canvas.Scale(dirty.Width / 24f, dirty.Height / 24f);
        canvas.StrokeColor = Cor;
        canvas.StrokeSize = 2;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(_caminho);
        canvas.RestoreState();
    }
}
