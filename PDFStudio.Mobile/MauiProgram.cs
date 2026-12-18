using Microsoft.Extensions.Logging;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddSingleton<IFileService, AndroidFileService>();
        // Um renderer por documento aberto. Fábrica em vez de AddTransient: o contêiner guardaria o objeto (IAsyncDisposable)
        // e falharia ao fechar a janela; quem dispensa é a tela do visualizador.
        builder.Services.AddSingleton<Func<IPageRenderer>>(() => new AndroidPageRenderer());
        builder.Services.AddTransient<Pages.InicioPage>();
        builder.Services.AddTransient<Pages.ViewerPage>();
        builder.Services.AddTransient<Pages.ConfiguracoesPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
