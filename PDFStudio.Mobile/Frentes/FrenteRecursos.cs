using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente C: ações do visualizador (propriedades, marcadores, compartilhar, imprimir, ouvir), Configurações e Ferramentas.
/// Registre aqui serviços (services.Add...), rotas (Routing.RegisterRoute) e ações do menu "⋮" (Services.ViewerActions.Add).
/// Só esta frente edita este arquivo.
/// </summary>
public static class FrenteRecursos
{
    public static void Registrar(IServiceCollection services)
    {
        Tema.AplicarNoInicio();
        AcoesDoVisualizador.Registrar();
    }
}
