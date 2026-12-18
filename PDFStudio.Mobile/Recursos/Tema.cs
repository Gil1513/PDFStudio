using AndroidX.AppCompat.App;

namespace PDFStudio.Mobile.Recursos;

/// <summary>Tema do app escolhido em Configurações: "auto" (segue o celular), "claro" ou "escuro". Guardado em Preferences.</summary>
public static class Tema
{
    public const string Automatico = "auto", Claro = "claro", Escuro = "escuro";
    private const string Chave = "tema";

    public static string Atual => Preferences.Get(Chave, Automatico) is Claro or Escuro ? Preferences.Get(Chave, Automatico) : Automatico;

    public static void Definir(string valor)
    {
        Preferences.Set(Chave, valor);
        Aplicar();
    }

    /// <summary>Põe o tema guardado em uso (na hora, sem reabrir o app). Pode ser chamado de qualquer thread.</summary>
    public static void Aplicar()
    {
        if (!MainThread.IsMainThread)
        {
            MainThread.BeginInvokeOnMainThread(Aplicar);
            return;
        }
        string tema = Atual;
        AppCompatDelegate.DefaultNightMode = tema switch
        {
            Claro => AppCompatDelegate.ModeNightNo,
            Escuro => AppCompatDelegate.ModeNightYes,
            _ => AppCompatDelegate.ModeNightFollowSystem,
        };
        if (Application.Current is { } app)
            app.UserAppTheme = tema switch { Claro => AppTheme.Light, Escuro => AppTheme.Dark, _ => AppTheme.Unspecified };
    }

    /// <summary>Aplica o tema guardado assim que o aplicativo existir (a frente não edita App.xaml.cs nem AppStartup).</summary>
    internal static void AplicarNoInicio()
    {
        // Antes mesmo da tela existir: o Android já cria a janela no tema certo (sem piscar o tema do celular).
        AppCompatDelegate.DefaultNightMode = Atual switch
        {
            Claro => AppCompatDelegate.ModeNightNo,
            Escuro => AppCompatDelegate.ModeNightYes,
            _ => AppCompatDelegate.ModeNightFollowSystem,
        };
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 250 && Application.Current is null; i++) await Task.Delay(20);
            Aplicar();
        });
    }
}
