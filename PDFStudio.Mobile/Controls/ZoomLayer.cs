using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Controls;

/// <summary>
/// Modo zoom (D11): uma página sozinha, de 1x a 4x, num ScrollView nas duas direções. Durante a pinça só aplica
/// Scale (barato); ao soltar, redesenha nítido na nova largura. Toque duplo alterna 1x e 2,5x. Pinça abaixo de 1x fecha.
/// </summary>
public sealed class ZoomLayer : Grid
{
    private const double Margem = 12;
    private const double Maximo = 4;

    private readonly ScrollView _rolagem;
    private readonly Grid _area;
    private readonly PageView _pagina = new();
    private PageItem? _base;
    private double _escala = 1;
    private double _pinca = 1;

    public event EventHandler? Fechado;

    public bool EstaAberto => IsVisible;

    public ZoomLayer()
    {
        IsVisible = false;
        _area = new Grid { Padding = new Thickness(Margem), VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Start };
        _pagina.HorizontalOptions = LayoutOptions.Start;
        _pagina.VerticalOptions = LayoutOptions.Start;
        _pagina.DoubleTapped += (_, e) =>
        {
            if (_escala < 1.2) MudarEscala(2.5, e.X, e.Y); else MudarEscala(1, e.X, e.Y);
        };
        _area.Children.Add(_pagina);
        _rolagem = new ScrollView { Orientation = ScrollOrientation.Both, Content = _area };
        Children.Add(_rolagem);
    }

    /// <summary>Abre a página <paramref name="item"/> (tamanho de 1x) já na escala pedida, centrada no ponto (fx, fy) da página.</summary>
    public void Abrir(PageItem item, double escala, double fx = 0.5, double fy = 0.5)
    {
        _base = item;
        _escala = 1;
        _pagina.Item = item; // 1x
        IsVisible = true;
        PinchBridge.Handler = AoPinçar;
        _ = _rolagem.ScrollToAsync(0, 0, false);
        if (escala > 1.01) MudarEscala(escala, fx, fy);
    }

    /// <summary>Leva o modo zoom (já aberto) a um ponto de uma página, na escala atual; troca de página se preciso.</summary>
    public void IrPara(PageItem item, double fx, double fy)
    {
        if (!IsVisible) return;
        if (_base is null || _base.Index != item.Index || _base.Destaques != item.Destaques) _base = item;
        MudarEscala(_escala, fx, fy);
    }

    /// <summary>Onde o modo zoom está (página, escala e o ponto da página no centro da tela), para reabri-lo igual depois de recarregar o documento.</summary>
    public (int Pagina, double Escala, double Fx, double Fy)? Estado()
    {
        if (!IsVisible || _base is null) return null;
        double w = _base.WidthDp * _escala, h = _base.HeightDp * _escala;
        double fx = w <= 0 ? 0.5 : Math.Clamp((_rolagem.ScrollX + _rolagem.Width / 2 - Margem) / w, 0, 1);
        double fy = h <= 0 ? 0.5 : Math.Clamp((_rolagem.ScrollY + _rolagem.Height / 2 - Margem) / h, 0, 1);
        return (_base.Index, _escala, fx, fy);
    }

    public void Fechar()
    {
        if (!IsVisible) return;
        IsVisible = false;
        PinchBridge.Handler = null;
        _pagina.Item = null;
        _base = null;
        Fechado?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Pinça vinda do detector nativo (a rolagem do Android toma os toques de dois dedos dos reconhecedores do MAUI).</summary>
    private void AoPinçar(GestureStatus status, double fator)
    {
        switch (status)
        {
            case GestureStatus.Started:
                _pinca = 1;
                break;
            case GestureStatus.Running:
                _pinca = Math.Clamp(_pinca * fator, 0.4 / _escala, Maximo / _escala);
                _area.Scale = _pinca;
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                double nova = _escala * _pinca;
                _pinca = 1;
                _area.Scale = 1;
                if (nova < 0.9) Fechar();
                else MudarEscala(Math.Clamp(nova, 1, Maximo), 0.5, 0.5, mantemCentro: true);
                break;
        }
    }

    /// <summary>Muda a escala. Com <paramref name="mantemCentro"/> o centro visível continua o mesmo; senão centra no ponto (fx, fy).</summary>
    private void MudarEscala(double nova, double fx, double fy, bool mantemCentro = false)
    {
        if (_base is null) return;
        double larguraVista = _rolagem.Width, alturaVista = _rolagem.Height;
        double antigaW = _base.WidthDp * _escala, antigaH = _base.HeightDp * _escala;
        if (mantemCentro)
        {
            fx = antigaW <= 0 ? 0.5 : (_rolagem.ScrollX + larguraVista / 2 - Margem) / antigaW;
            fy = antigaH <= 0 ? 0.5 : (_rolagem.ScrollY + alturaVista / 2 - Margem) / antigaH;
        }

        _escala = nova;
        _pagina.Item = _base.Scaled(nova);
        double novaW = _base.WidthDp * nova, novaH = _base.HeightDp * nova;
        double x = Math.Max(0, Margem + fx * novaW - larguraVista / 2);
        double y = Math.Max(0, Margem + fy * novaH - alturaVista / 2);
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(60), () => _ = _rolagem.ScrollToAsync(x, y, false));
    }
}
