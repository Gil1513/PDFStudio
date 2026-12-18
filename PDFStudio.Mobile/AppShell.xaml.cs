using PDFStudio.Mobile.Pages;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("viewer", typeof(ViewerPage));
        Routing.RegisterRoute("configuracoes", typeof(ConfiguracoesPage));
        Loaded += async (_, _) => await Navegacao.ProcessarPendenteAsync();
    }
}
