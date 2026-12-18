using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Controls;

/// <summary>Seta (chevron) para cima ou para baixo, traço 2 com pontas redondas, igual aos ícones. Usada nos botões anterior/próximo da pesquisa.</summary>
public sealed class SetaBusca : GraphicsView
{
    public static readonly BindableProperty CimaProperty =
        BindableProperty.Create(nameof(Cima), typeof(bool), typeof(SetaBusca), false, propertyChanged: (b, _, _) => ((SetaBusca)b).Atualizar());

    public static readonly BindableProperty CorProperty =
        BindableProperty.Create(nameof(Cor), typeof(Color), typeof(SetaBusca), Colors.Black, propertyChanged: (b, _, _) => ((SetaBusca)b).Atualizar());

    public bool Cima { get => (bool)GetValue(CimaProperty); set => SetValue(CimaProperty, value); }
    public Color Cor { get => (Color)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    private readonly Desenho _desenho = new();

    public SetaBusca()
    {
        WidthRequest = 24;
        HeightRequest = 24;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        InputTransparent = true;
        Drawable = _desenho;
    }

    private void Atualizar()
    {
        _desenho.Cima = Cima;
        _desenho.Cor = Cor;
        Invalidate();
    }

    private sealed class Desenho : IDrawable
    {
        public bool Cima;
        public Color Cor = Colors.Black;

        public void Draw(ICanvas canvas, RectF dirty)
        {
            float k = dirty.Width / 24f;
            canvas.StrokeColor = Cor;
            canvas.StrokeSize = 2 * k;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;
            var p = new PathF();
            if (Cima) { p.MoveTo(6 * k, 15 * k); p.LineTo(12 * k, 9 * k); p.LineTo(18 * k, 15 * k); }
            else { p.MoveTo(6 * k, 9 * k); p.LineTo(12 * k, 15 * k); p.LineTo(18 * k, 9 * k); }
            canvas.DrawPath(p);
        }
    }
}
