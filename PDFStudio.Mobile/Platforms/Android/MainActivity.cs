using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile;

[Activity(Name = "io.github.gil1513.pdfstudio.MainActivity", Theme = "@style/Maui.SplashTheme", MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask, WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], DataMimeType = "application/pdf")]
public class MainActivity : MauiAppCompatActivity
{
    private double _span;

    /// <summary>
    /// Observa todos os toques (sem tomá-los) para a pinça de dois dedos: mede a distância entre os dois primeiros dedos
    /// e avisa o <see cref="PinchBridge"/>. Mede direto, sem o ScaleGestureDetector: ele só começa depois de uma folga
    /// grande de movimento e perderia o começo do gesto.
    /// </summary>
    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        var tratador = PinchBridge.Handler;
        if (e is not null && tratador is not null)
        {
            switch (e.ActionMasked)
            {
                case MotionEventActions.PointerDown when e.PointerCount == 2:
                    _span = Distancia(e);
                    tratador(GestureStatus.Started, 1);
                    break;
                case MotionEventActions.Move when e.PointerCount >= 2 && _span > 0:
                    double atual = Distancia(e);
                    if (atual > 0) { tratador(GestureStatus.Running, atual / _span); _span = atual; }
                    break;
                case MotionEventActions.PointerUp when _span > 0:
                case MotionEventActions.Up when _span > 0:
                case MotionEventActions.Cancel when _span > 0:
                    _span = 0;
                    tratador(GestureStatus.Completed, 1);
                    break;
            }
        }
        else if (e is not null && e.ActionMasked is MotionEventActions.Up or MotionEventActions.Cancel) _span = 0;
        return base.DispatchTouchEvent(e);
    }

    private static double Distancia(MotionEvent e) => Math.Sqrt(Math.Pow(e.GetX(0) - e.GetX(1), 2) + Math.Pow(e.GetY(0) - e.GetY(1), 2));

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        ObservarTeclado();
        if (savedInstanceState is null) ReceberDe(Intent); // recriar a tela (ex.: tema) não reabre o arquivo
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (ActivityResults.Deliver(requestCode, resultCode, data)) return;
        base.OnActivityResult(requestCode, resultCode, data); // o MAUI usa para FilePicker, MediaPicker etc.
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        ReceberDe(intent);
    }

    /// <summary>Mede o teclado a cada layout e avisa as folhas inferiores (a janela não encolhe sozinha com o teclado).</summary>
    private void ObservarTeclado()
    {
        var raiz = Window!.DecorView;
        raiz.ViewTreeObserver!.GlobalLayout += (_, _) =>
        {
            var insets = AndroidX.Core.View.ViewCompat.GetRootWindowInsets(raiz);
            int teclado = insets?.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.Ime())?.Bottom ?? 0;
            int barras = insets?.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.NavigationBars())?.Bottom ?? 0;
            KeyboardInsets.Height = Math.Max(0, teclado - barras) / Resources!.DisplayMetrics!.Density;
        };
    }

    private static void ReceberDe(Intent? intent)
    {
        if (intent is null) return;
#if DEBUG
        // Gancho de teste (adb shell am start --es debug_update_manifest <URL https do manifesto>; "limpar" desfaz).
        if (intent.GetStringExtra("debug_update_manifest") is { Length: > 0 } manifesto)
        {
            if (manifesto == "limpar") Preferences.Default.Remove("debug_atualizacao_manifesto");
            else Preferences.Default.Set("debug_atualizacao_manifesto", manifesto);
            Preferences.Default.Remove(PDFStudio.Mobile.Services.Atualizacao.FonteDaAtualizacao.ChaveUltimaBusca);
            Preferences.Default.Remove(PDFStudio.Mobile.Services.Atualizacao.FonteDaAtualizacao.ChaveRecusada);
        }
#endif

        if (intent.Action == Intent.ActionView && intent.Data is { } uri)
        {
            var arquivos = IPlatformApplication.Current!.Services.GetRequiredService<IFileService>();
            Navegacao.Receber(() => arquivos.ImportAsync(uri));
        }
#if DEBUG
        // Gancho de teste (adb shell am start --es debug_open_path <caminho dentro da pasta do app>).
        else if (intent.GetStringExtra("debug_open_path") is { Length: > 0 } caminho)
        {
            Navegacao.Receber(() => Task.FromResult(caminho));
        }
#endif
        else return;

        MainThread.BeginInvokeOnMainThread(async () => await Navegacao.ProcessarPendenteAsync());
    }
}
