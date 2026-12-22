using Android.Views;
using Microsoft.Maui.Handlers;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// Deixa rolar com o dedo o texto de um campo de várias linhas (<see cref="Editor"/>) que está dentro de uma folha ou
/// página que também rola. Sem isto a folha toma o gesto e o texto que não cabe no campo fica inalcançável.
/// Quando o campo já está no fim (ou no começo) no sentido do gesto, quem rola é a folha.
/// </summary>
internal sealed class RolagemDoCampo : Java.Lang.Object, Android.Views.View.IOnTouchListener
{
    private float _y0;
    private bool _decidido;

    /// <summary>Vale para todos os campos de várias linhas do app.</summary>
    public static void Registrar() =>
        EditorHandler.Mapper.AppendToMapping(nameof(RolagemDoCampo), (handler, _) => handler.PlatformView.SetOnTouchListener(new RolagemDoCampo()));

    public bool OnTouch(Android.Views.View? v, MotionEvent? e)
    {
        if (v is null || e is null) return false;
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                _y0 = e.GetY();
                _decidido = false;
                // Segura o gesto até saber para que lado o dedo vai.
                v.Parent?.RequestDisallowInterceptTouchEvent(v.CanScrollVertically(1) || v.CanScrollVertically(-1));
                break;
            case MotionEventActions.Move when !_decidido:
                float andou = e.GetY() - _y0;
                if (Math.Abs(andou) < ViewConfiguration.Get(v.Context!)!.ScaledTouchSlop) break;
                _decidido = true;
                // Dedo para cima mostra o que está embaixo (sentido 1); dedo para baixo, o que está em cima (-1).
                if (!v.CanScrollVertically(andou < 0 ? 1 : -1)) v.Parent?.RequestDisallowInterceptTouchEvent(false);
                break;
        }
        return false; // o campo continua tratando o toque: cursor, seleção e a própria rolagem
    }
}
