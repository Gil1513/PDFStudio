using PDFStudio.Mobile.Assinar;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente H (onda 3): modo Assinar (assinatura digital, certificado, senha, tarja, achatar, campo de assinatura) e as entradas
/// do menu "⋮": Proteger com senha (70), Tirar a senha (71, só se o documento tem proteção) e Assinaturas (72).
/// Só esta frente edita este arquivo.
/// </summary>
public static class FrenteAssinar
{
    public static void Registrar(IServiceCollection services)
    {
        ViewerModes.Add(new ViewerMode("Assinar", EntrarAsync));
        ViewerActions.Add(new ViewerAction("Proteger com senha", 70, Senhas.ProtegerAsync));
        ViewerActions.Add(new ViewerAction("Tirar a senha", 71, Senhas.TirarAsync, host => Senhas.EstadoOriginal(host) != PDFStudio.Core.PasswordState.None));
        ViewerActions.Add(new ViewerAction("Assinaturas", 72, ListaAssinaturas.AbrirAsync));
    }

    private static Task EntrarAsync(IViewerHost host)
    {
        Task Sair()
        {
            host.Comentarios.CancelarEscolha();
            host.BackHandler = null;
            host.ShowSheet(null);
            host.ShowToolbar(null);
            return Task.CompletedTask;
        }
        // Voltar do Android no modo Assinar sai do modo (como em Comentar e Editar), sem fechar o documento.
        host.BackHandler = () => { _ = Sair(); return true; };
        host.ShowToolbar(new BarraAssinar(host, Sair));
        return Task.CompletedTask;
    }
}
