using Android.Views;
using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Comentar;

/// <summary>
/// O toque nativo da <see cref="CamadaPagina"/>. Resolve a briga entre rolar a lista e desenhar:
/// <list type="bullet">
/// <item>Ao encostar o dedo, pergunta à sessão se ele é da ferramenta. Se for, pede aos pais (a lista, o ScrollView do
/// zoom) que não roubem o toque (<c>RequestDisallowInterceptTouchEvent</c>) e o gesto vira desenho/arraste.</item>
/// <item>Se não for, o toque continua aqui só para detectar toque curto, duplo e longo; assim que o dedo anda, a lista
/// o toma (recebemos CANCEL) e rola normalmente.</item>
/// <item>Quando um <b>segundo dedo</b> encosta, o gesto da ferramenta é cancelado e a trava é solta: a lista passa a
/// rolar com dois dedos (e a pinça do zoom, que observa tudo na Activity, continua funcionando).</item>
/// </list>
/// </summary>
internal sealed class ToqueNativo : Java.Lang.Object, Android.Views.View.IOnTouchListener
{
    private readonly CamadaPagina _camada;
    private readonly float _densidade;
    private readonly float _folga; // px
    private readonly int _tempoLongo;
    private readonly Java.Lang.Runnable _aoSegurar;
    private float _x0, _y0;
    private bool _capturando, _arrastando, _moveu, _longo, _invalido;
    private long _ultimoToque;
    private float _ultimoX, _ultimoY;
    private Android.Views.View? _vista;

    private ToqueNativo(Android.Views.View vista, CamadaPagina camada)
    {
        _camada = camada;
        _densidade = vista.Context!.Resources!.DisplayMetrics!.Density;
        _folga = ViewConfiguration.Get(vista.Context)!.ScaledTouchSlop;
        _tempoLongo = ViewConfiguration.LongPressTimeout;
        _aoSegurar = new Java.Lang.Runnable(AoSegurar);
    }

    public static void Ligar(Android.Views.View vista, CamadaPagina camada)
    {
        var ouvinte = new ToqueNativo(vista, camada) { _vista = vista };
        vista.SetOnTouchListener(ouvinte);
    }

    private PointF Dp(float x, float y) => new(x / _densidade, y / _densidade);

    private void Travar(bool travar) => _vista?.Parent?.RequestDisallowInterceptTouchEvent(travar);

    private void AoSegurar()
    {
        if (_invalido || _moveu || _longo) return;
        _longo = true;
        if (_camada.AoToqueLongo(Dp(_x0, _y0)))
        {
            _capturando = true;
            _arrastando = true; // o mesmo dedo continua escolhendo o fim da seleção
            Travar(true);
        }
    }

    public bool OnTouch(Android.Views.View? v, MotionEvent? e)
    {
        if (e is null || v is null) return false;
        _vista = v;
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                _x0 = e.GetX();
                _y0 = e.GetY();
                _moveu = _longo = _invalido = _arrastando = false;
                _capturando = _camada.AoBaixar(Dp(_x0, _y0));
                if (_capturando) Travar(true);
                v.RemoveCallbacks(_aoSegurar);
                v.PostDelayed(_aoSegurar, _tempoLongo);
                return true;

            case MotionEventActions.PointerDown:
                // Segundo dedo: o gesto da ferramenta acaba; a lista pode rolar com dois dedos.
                v.RemoveCallbacks(_aoSegurar);
                _invalido = true;
                if (_capturando) _camada.AoCancelar();
                _capturando = _arrastando = false;
                Travar(false);
                return true;

            case MotionEventActions.Move:
                if (_invalido) return true;
                if (!_moveu && Math.Abs(e.GetX() - _x0) + Math.Abs(e.GetY() - _y0) > _folga)
                {
                    _moveu = true;
                    v.RemoveCallbacks(_aoSegurar);
                    if (_capturando && !_arrastando)
                    {
                        _arrastando = true;
                        _camada.AoComecarArrasto(Dp(_x0, _y0));
                    }
                }
                if (_arrastando)
                {
                    // O Android junta vários toques num evento só quando o dedo anda rápido: os pontos do meio vêm no histórico.
                    for (int h = 0; h < e.HistorySize; h++) _camada.AoArrastar(Dp(e.GetHistoricalX(h), e.GetHistoricalY(h)));
                    _camada.AoArrastar(Dp(e.GetX(), e.GetY()));
                }
                return true;

            case MotionEventActions.Up:
                v.RemoveCallbacks(_aoSegurar);
                Travar(false);
                if (_invalido) { _invalido = false; return true; }
                if (_arrastando) _camada.AoSoltar(Dp(e.GetX(), e.GetY()));
                else if (!_moveu && !_longo) AoTocar(e);
                _capturando = _arrastando = false;
                return true;

            case MotionEventActions.Cancel:
                v.RemoveCallbacks(_aoSegurar);
                if (_capturando || _arrastando) _camada.AoCancelar();
                _capturando = _arrastando = false;
                return true;
        }
        return true;
    }

    private void AoTocar(MotionEvent e)
    {
        var dp = Dp(e.GetX(), e.GetY());
        bool duplo = _ultimoToque > 0 && e.EventTime - _ultimoToque < 320 &&
                     Math.Abs(e.GetX() - _ultimoX) + Math.Abs(e.GetY() - _ultimoY) < 48 * _densidade;
        if (duplo)
        {
            _ultimoToque = 0;
            _camada.AoToqueDuplo(dp);
            return;
        }
        _ultimoToque = e.EventTime;
        _ultimoX = e.GetX();
        _ultimoY = e.GetY();
        _camada.AoToque(dp);
    }
}
