using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Controls;

/// <summary>
/// Ícone de traço (24x24, traço 2, pontas redondas) desenhado com Microsoft.Maui.Graphics a partir dos dados SVG de
/// <see cref="IconData"/>. A cor vem de uma propriedade, então segue o tema com {t:Tema ...}; um SVG pronto
/// (Image) teria a cor presa no arquivo e exigiria um arquivo por cor e por tema.
/// </summary>
public sealed class Icone : GraphicsView
{
    public static readonly BindableProperty NomeProperty =
        BindableProperty.Create(nameof(Nome), typeof(string), typeof(Icone), "", propertyChanged: (b, _, _) => ((Icone)b).Atualizar());

    public static readonly BindableProperty CorProperty =
        BindableProperty.Create(nameof(Cor), typeof(Color), typeof(Icone), Colors.Black, propertyChanged: (b, _, _) => ((Icone)b).Atualizar());

    public string Nome { get => (string)GetValue(NomeProperty); set => SetValue(NomeProperty, value); }
    public Color Cor { get => (Color)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    private readonly Desenho _desenho = new();

    public Icone()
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
        _desenho.Path = IconData.Paths.TryGetValue(Nome ?? "", out var d) ? PathBuilder.Build(d) : null;
        _desenho.Cor = Cor;
        Invalidate();
    }

    private sealed class Desenho : IDrawable
    {
        public PathF? Path;
        public Color Cor = Colors.Black;

        public void Draw(ICanvas canvas, RectF dirty)
        {
            if (Path is null) return;
            canvas.SaveState();
            canvas.Scale(dirty.Width / 24f, dirty.Height / 24f);
            canvas.StrokeColor = Cor;
            canvas.StrokeSize = 2;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;
            canvas.DrawPath(Path);
            canvas.RestoreState();
        }
    }
}
