using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente B: Início com recentes e miniaturas, biblioteca de documentos e aba Arquivos.
/// Registre aqui serviços (services.Add...), rotas (Routing.RegisterRoute) e ações do menu "⋮" (Services.ViewerActions.Add).
/// Só esta frente edita este arquivo.
/// </summary>
public static class FrenteInicio
{
    public static void Registrar(IServiceCollection services)
    {
        services.AddSingleton(_ => Acervo.Atual);
        services.AddSingleton(sp => new Miniaturas(sp.GetRequiredService<Func<IPageRenderer>>()));
        services.AddTransient<Pages.ArquivosPage>();

        // Recentes e última página lida: ouvem o visualizador.
        ViewerActions.DocumentOpened += Acervo.AoAbrir;
        ViewerActions.DocumentClosed += Acervo.AoFechar;
    }
}
