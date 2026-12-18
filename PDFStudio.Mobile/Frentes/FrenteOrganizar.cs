using PDFStudio.Mobile.Organizar;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente E (onda 2): modo Organizar (grade de páginas), juntar e dividir.
/// Registre aqui serviços (services.Add...), rotas, modos (Services.ViewerModes.Add) e ações do menu "⋮"
/// (Services.ViewerActions.Add). Só esta frente edita este arquivo.
/// </summary>
public static class FrenteOrganizar
{
    public static void Registrar(IServiceCollection services)
    {
        ViewerModes.Add(new ViewerMode("Organizar", host => host.Page.Navigation.PushModalAsync(new OrganizarPage(host))));
        ViewerActions.Add(new ViewerAction("Juntar com outro PDF", 60, host => JuntarNoFim.ExecutarAsync(host, host.Page, irParaAsNovas: true)));
        ViewerActions.Add(new ViewerAction("Dividir", 61, host => DividirPage.AbrirAsync(host.Page, host.CurrentFile, host.DisplayName, [])));
#if DEBUG
        // Só para testar no emulador as funções que a aba Ferramentas vai chamar.
        ViewerActions.Add(new ViewerAction("Teste: juntar (Ferramentas)", 962, host => FerramentasOrganizar.JuntarArquivosAsync(host.Page)));
        ViewerActions.Add(new ViewerAction("Teste: dividir (Ferramentas)", 963, host => FerramentasOrganizar.DividirArquivoAsync(host.Page)));
#endif
    }
}
