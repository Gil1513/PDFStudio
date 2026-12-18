using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Recursos;

public enum TipoSimbolo { Tocar, Pausar, Parar }

/// <summary>Símbolos de mídia (tocar, pausar, parar) cheios, na cor do tema. O conjunto de ícones de traço não os tem.</summary>
public sealed class SimboloMidia : GraphicsView
{
    public static readonly BindableProperty TipoProperty =
        BindableProperty.Create(nameof(Tipo), typeof(TipoSimbolo), typeof(SimboloMidia), TipoSimbolo.Tocar, propertyChanged: (b, _, _) => ((SimboloMidia)b).Atualizar());

    public static readonly BindableProperty CorProperty =
        BindableProperty.Create(nameof(Cor), typeof(Color), typeof(SimboloMidia), Colors.Black, propertyChanged: (b, _, _) => ((SimboloMidia)b).Atualizar());

    public TipoSimbolo Tipo { get => (TipoSimbolo)GetValue(TipoProperty); set => SetValue(TipoProperty, value); }
    public Color Cor { get => (Color)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    private readonly Desenho _desenho = new();

    public SimboloMidia()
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
        _desenho.Tipo = Tipo;
        _desenho.Cor = Cor;
        Invalidate();
    }

    private sealed class Desenho : IDrawable
    {
        public TipoSimbolo Tipo;
        public Color Cor = Colors.Black;

        public void Draw(ICanvas canvas, RectF dirty)
        {
            canvas.SaveState();
            canvas.Scale(dirty.Width / 24f, dirty.Height / 24f);
            canvas.FillColor = Cor;
            switch (Tipo)
            {
                case TipoSimbolo.Tocar:
                    var triangulo = new PathF();
                    triangulo.MoveTo(7, 4);
                    triangulo.LineTo(20, 12);
                    triangulo.LineTo(7, 20);
                    triangulo.Close();
                    canvas.FillPath(triangulo);
                    break;
                case TipoSimbolo.Pausar:
                    canvas.FillRoundedRectangle(6, 4, 4, 16, 1);
                    canvas.FillRoundedRectangle(14, 4, 4, 16, 1);
                    break;
                default:
                    canvas.FillRoundedRectangle(6, 6, 12, 12, 2);
                    break;
            }
            canvas.RestoreState();
        }
    }
}
