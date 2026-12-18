using Microsoft.Maui.Graphics;
using PDFStudio.Mobile.Services.Documento;

namespace PDFStudio.Mobile.Controls;

/// <summary>
/// Uma página desenhada: retângulo branco que ganha a imagem quando o renderer termina. É o mesmo controle da lista
/// e do modo zoom (e, no M7, vai receber a camada de comentários). Guarda o desenho só enquanto está na tela.
/// </summary>
public sealed class PageView : ContentView
{
    public static readonly BindableProperty ItemProperty =
        BindableProperty.Create(nameof(Item), typeof(PageItem), typeof(PageView), null,
            propertyChanged: (b, o, n) => ((PageView)b).AoTrocarItem(o as PageItem, n as PageItem));

    public PageItem? Item { get => (PageItem?)GetValue(ItemProperty); set => SetValue(ItemProperty, value); }

    /// <summary>Toque duplo: posição como fração da página (0..1, 0..1).</summary>
    public event EventHandler<PagePointEventArgs>? DoubleTapped;

    private readonly Image _imagem = new() { Aspect = Aspect.Fill, InputTransparent = true };
    private readonly GraphicsView _marcas = new() { InputTransparent = true };
    private readonly MarcasDesenho _desenho = new();
    private CancellationTokenSource? _cts;
    private DestaquesBusca? _ouvindo;


    public PageView()
    {
        var quadro = new Grid { BackgroundColor = Colors.White, Children = { _imagem, _marcas } };
        _marcas.Drawable = _desenho;
        quadro.Shadow = new Shadow { Brush = Brush.Black, Offset = new Point(0, 1), Radius = 4, Opacity = 0.25f };
        Content = quadro;

        var duplo = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        duplo.Tapped += (_, e) =>
        {
            var p = e.GetPosition(quadro) ?? new Point(Width / 2, Height / 2);
            DoubleTapped?.Invoke(this, new PagePointEventArgs(Item, 2.5, Fracao(p.X, Width), Fracao(p.Y, Height)));
        };
        quadro.GestureRecognizers.Add(duplo);


        Loaded += (_, _) =>
        {
            if (Item is not null && _imagem.Source is null) Desenhar();
            Ouvir(Item?.Destaques);
        };
        Unloaded += (_, _) => { _cts?.Cancel(); Ouvir(null); };
    }

    private static double Fracao(double v, double total) => total <= 0 ? 0.5 : Math.Clamp(v / total, 0, 1);

    private void AoTrocarItem(PageItem? antigo, PageItem? novo)
    {
        _cts?.Cancel();
        Ouvir(novo?.Destaques);
        AtualizarMarcas();
        if (novo is null) { _imagem.Source = null; return; }
        WidthRequest = novo.WidthDp;
        HeightRequest = novo.HeightDp;
        // Mesma página em outro tamanho (zoom): a imagem antiga fica esticada até a nítida chegar.
        if (antigo is null || antigo.Index != novo.Index || antigo.Renderer != novo.Renderer) _imagem.Source = null;
        Desenhar();
    }

    private void Ouvir(DestaquesBusca? quem)
    {
        if (ReferenceEquals(_ouvindo, quem)) return;
        if (_ouvindo is not null) _ouvindo.Mudou -= AoMudarDestaques;
        _ouvindo = quem;
        if (_ouvindo is not null) _ouvindo.Mudou += AoMudarDestaques;
    }

    private void AoMudarDestaques(object? sender, EventArgs e) => Dispatcher.Dispatch(AtualizarMarcas);

    private void AtualizarMarcas()
    {
        var item = Item;
        _desenho.Caixas = item?.Destaques is { } d ? d.DaPagina(item.Index).ToList() : [];
        _desenho.TamanhoPagina = item is null ? default : item.Renderer.PageSize(item.Index);
        _marcas.Invalidate();
    }

    /// <summary>Pinta os resultados da pesquisa sobre a página. As caixas vêm em pontos PDF e são escaladas para o tamanho na tela.</summary>
    private sealed class MarcasDesenho : IDrawable
    {
        public List<(PDFStudio.Core.SearchBox Caixa, bool EAtual)> Caixas = [];
        public SizeF TamanhoPagina;

        public void Draw(ICanvas canvas, RectF dirty)
        {
            if (Caixas.Count == 0 || TamanhoPagina.Width <= 0) return;
            float k = dirty.Width / TamanhoPagina.Width;
            var normal = (Application.Current?.Resources["MarcaAmarelo"] as Color ?? Colors.Yellow).WithAlpha(0.55f);
            var atual = (Application.Current?.Resources["MarcaLaranja"] as Color ?? Colors.Orange).WithAlpha(0.8f);
            foreach (var (c, eAtual) in Caixas)
            {
                var r = new RectF((float)c.X * k - 1, (float)c.Y * k - 1, (float)c.Width * k + 2, (float)c.Height * k + 2);
                canvas.FillColor = eAtual ? atual : normal;
                canvas.FillRoundedRectangle(r, 2);
                if (eAtual)
                {
                    canvas.StrokeColor = Colors.Black.WithAlpha(0.45f);
                    canvas.StrokeSize = 1.5f;
                    canvas.DrawRoundedRectangle(r, 2);
                }
            }
        }
    }

    private async void Desenhar()
    {
        var item = Item;
        if (item is null) return;
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        int largura = (int)Math.Round(item.WidthDp * DeviceDisplay.MainDisplayInfo.Density);
        try
        {
            var fonte = await item.Renderer.RenderAsync(item.Index, largura, cts.Token);
            if (!cts.IsCancellationRequested) _imagem.Source = fonte;
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: página {item.Index} não desenhada: {ex.Message}");
        }
    }
}

public sealed class PagePointEventArgs(PageItem? item, double scale, double x, double y) : EventArgs
{
    public PageItem? Item { get; } = item;
    public double Scale { get; } = scale;
    /// <summary>Posição na página, de 0 a 1.</summary>
    public double X { get; } = x;
    public double Y { get; } = y;
}
