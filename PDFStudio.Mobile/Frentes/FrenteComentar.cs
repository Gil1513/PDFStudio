using Microsoft.Maui.Handlers;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente D (onda 2): comentários (realçar, caneta, formas, texto, nota, carimbos), copiar texto e a camada de toque sobre
/// as páginas. Registra o modo Comentar, o item "Comentários" do menu ⋮ e a ligação do toque nativo à <see cref="CamadaPagina"/>.
/// Só esta frente edita este arquivo.
/// </summary>
public static class FrenteComentar
{
    public static void Registrar(IServiceCollection services)
    {
        // Toda CamadaPagina (um GraphicsView por página, na lista e no zoom) ganha o ouvinte de toque nativo.
        GraphicsViewHandler.Mapper.AppendToMapping("PdfStudioToque", (handler, view) =>
        {
            if (view is CamadaPagina camada && handler.PlatformView is Android.Views.View nativo) ToqueNativo.Ligar(nativo, camada);
        });

        CopiaDeExibicao.LimparAntigas();
        ViewerModes.Add(new ViewerMode("Comentar", host => host.Comentarios.EntrarAsync()));
        ViewerActions.Add(new ViewerAction("Comentários", 41, ListaDeComentarios.MostrarAsync));
    }
}
