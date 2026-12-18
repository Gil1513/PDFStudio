using Microsoft.Maui.Graphics;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Organizar;

/// <summary>Seta para cima ou para baixo (traço 2, como os ícones do app). Desenhada aqui porque girar um ícone no Android o corta.</summary>
internal sealed class Seta : GraphicsView
{
    private sealed class Desenho(bool paraCima) : IDrawable
    {
        public Color Cor = Colors.Black;

        public void Draw(ICanvas canvas, RectF dirty)
        {
            canvas.SaveState();
            canvas.Scale(dirty.Width / 24f, dirty.Height / 24f);
            canvas.StrokeColor = Cor;
            canvas.StrokeSize = 2;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;
            var caminho = new PathF();
            if (paraCima) { caminho.MoveTo(6, 15); caminho.LineTo(12, 9); caminho.LineTo(18, 15); }
            else { caminho.MoveTo(6, 9); caminho.LineTo(12, 15); caminho.LineTo(18, 9); }
            canvas.DrawPath(caminho);
            canvas.RestoreState();
        }
    }

    private readonly Desenho _desenho;

    public Seta(bool paraCima)
    {
        _desenho = new Desenho(paraCima);
        WidthRequest = 24;
        HeightRequest = 24;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        InputTransparent = true;
        Drawable = _desenho;
        TemaCor.Aplicar(this, ColorProperty, "Texto");
    }

    public static readonly BindableProperty ColorProperty = BindableProperty.Create(nameof(Color), typeof(Color), typeof(Seta), Colors.Black,
        propertyChanged: (b, _, v) => { var s = (Seta)b; s._desenho.Cor = (Color)v; s.Invalidate(); });

    public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }
}
