using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UserAppTheme = Recursos.Tema.ComoAppTheme(); // tema escolhido em Configurações, antes da primeira tela
        AppStartup.Iniciar();
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(new AppShell());
}
