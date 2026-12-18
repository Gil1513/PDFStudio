using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente A: documento editável (cópia de trabalho, desfazer/refazer, salvar) e pesquisa no visualizador.
/// Registre aqui serviços (services.Add...), rotas (Routing.RegisterRoute) e ações do menu "⋮" (Services.ViewerActions.Add).
/// Só esta frente edita este arquivo.
/// </summary>
public static class FrenteDocumento
{
    public static void Registrar(IServiceCollection services)
    {
        ViewerActions.Add(new ViewerAction("Salvar", 10, host => host.SaveAsync(), host => host.HasChanges));
        ViewerActions.Add(new ViewerAction("Salvar uma cópia", 11, host => host.SaveCopyAsync()));
#if DEBUG
        // Só para testar o documento editável enquanto as ferramentas de edição não existem.
        ViewerActions.Add(new ViewerAction("Teste: girar página", 5, host =>
        {
            int pagina = host.CurrentPage;
            return host.ApplyAsync((entrada, saida) => PDFStudio.Core.PdfOperations.RotatePage(entrada, pagina, 90, saida), "Girar página");
        }));
        ViewerActions.Add(new ViewerAction("Teste: abrir na página 7", 6, host => Navegacao.AbrirVisualizadorAsync(host.OriginalPath, 6)));
        ViewerActions.Add(new ViewerAction("Teste: tela por cima", 7, async host =>
        {
            var modal = new ContentPage { Content = new Label { Text = "Tela por cima", Margin = 40 } };
            await host.Page.Navigation.PushModalAsync(modal);
            await Task.Delay(1500);
            await host.Page.Navigation.PopModalAsync();
        }));
#endif
    }
}
