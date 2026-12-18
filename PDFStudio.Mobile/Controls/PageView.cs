using Microsoft.Maui.Graphics;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Services.Documento;

namespace PDFStudio.Mobile.Controls;

/// <summary>
/// Uma página desenhada: retângulo branco que ganha a imagem quando o renderer termina, com a camada de comentários
/// (<see cref="CamadaPagina"/>) por cima. É o mesmo controle da lista e do modo zoom. Guarda o desenho só enquanto está na tela.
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
    private readonly CamadaPagina _marcas = new();
    private CancellationTokenSource? _cts;
    private DestaquesBusca? _ouvindo;
    private SessaoComentario? _sessao;


    public PageView()
    {
        var quadro = new Grid { BackgroundColor = Colors.White, Children = { _imagem, _marcas } };
        quadro.Shadow = new Shadow { Brush = Brush.Black, Offset = new Point(0, 1), Radius = 4, Opacity = 0.25f };
        Content = quadro;

        // O toque duplo vem da camada (o toque nativo dela detecta toque curto, duplo e longo).
        _marcas.DuploToque += (_, e) => DoubleTapped?.Invoke(this, e);

        Loaded += (_, _) =>
        {
            if (Item is not null && _imagem.Source is null) Desenhar();
            Ouvir(Item?.Destaques);
            OuvirSessao(Item?.Sessao);
        };
        Unloaded += (_, _) => { _cts?.Cancel(); Ouvir(null); OuvirSessao(null); };
    }

    private void AoTrocarItem(PageItem? antigo, PageItem? novo)
    {
        _cts?.Cancel();
        Ouvir(novo?.Destaques);
        OuvirSessao(novo?.Sessao);
        _marcas.Item = novo;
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

    private void OuvirSessao(SessaoComentario? quem)
    {
        if (ReferenceEquals(_sessao, quem)) return;
        if (_sessao is not null) _sessao.Mudou -= AoMudarSessao;
        _sessao = quem;
        if (_sessao is not null) _sessao.Mudou += AoMudarSessao;
    }

    private void AoMudarSessao(int pagina)
    {
        if (pagina < 0 || pagina == Item?.Index) Dispatcher.Dispatch(() => _marcas.Invalidate());
    }

    private void AtualizarMarcas()
    {
        var item = Item;
        _marcas.Achados = item?.Destaques is { } d ? d.DaPagina(item.Index).ToList() : [];
        _marcas.Invalidate();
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
