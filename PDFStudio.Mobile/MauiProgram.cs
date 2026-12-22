using Microsoft.Extensions.Logging;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        RolagemDoCampo.Registrar();

        builder.Services.AddSingleton<IFileService, AndroidFileService>();
        // Um renderer por documento aberto. Fábrica em vez de AddTransient: o contêiner guardaria o objeto (IAsyncDisposable)
        // e falharia ao fechar a janela; quem dispensa é a tela do visualizador.
        builder.Services.AddSingleton<Func<IPageRenderer>>(() => new AndroidPageRenderer());
        builder.Services.AddTransient<Pages.InicioPage>();
        builder.Services.AddTransient<Pages.ViewerPage>();
        builder.Services.AddTransient<Pages.ConfiguracoesPage>();

        // Cada frente registra aqui os seus serviços, rotas e ações do visualizador, cada uma no seu arquivo.
        Frentes.FrenteDocumento.Registrar(builder.Services);
        Frentes.FrenteInicio.Registrar(builder.Services);
        Frentes.FrenteRecursos.Registrar(builder.Services);
        Frentes.FrenteComentar.Registrar(builder.Services);
        Frentes.FrenteOrganizar.Registrar(builder.Services);
        Frentes.FrenteConverter.Registrar(builder.Services);
        Frentes.FrenteEditar.Registrar(builder.Services);
        Frentes.FrenteAssinar.Registrar(builder.Services);
        Frentes.FrenteLote.Registrar(builder.Services);

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
