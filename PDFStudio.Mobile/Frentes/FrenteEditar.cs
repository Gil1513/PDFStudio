using PDFStudio.Mobile.Editar;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente G (onda 3): modo Editar (texto, imagem, editar texto existente, link, marca d'água, cabeçalho e rodapé, fundo, anexos).
/// Registra o modo Editar e os itens "Anexos" e "Fontes do documento" do menu ⋮.
/// Só esta frente edita este arquivo.
/// </summary>
public static class FrenteEditar
{
    public static void Registrar(IServiceCollection services)
    {
        ViewerModes.Add(new ViewerMode("Editar", host => SessaoEditar.De(host).EntrarAsync()));
        ViewerActions.Add(new ViewerAction("Anexos", 45, host => SessaoEditar.De(host).MostrarAnexosAsync()));
        ViewerActions.Add(new ViewerAction("Fontes do documento", 46, host => { FontesDoDocumento.Mostrar(host); return Task.CompletedTask; }));
        ViewerActions.DocumentClosed += host => SessaoEditar.De(host).Reiniciar();
    }
}
