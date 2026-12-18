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
#if DEBUG
        // Testes do ponto de encaixe "escolher na página" (usado por Editar e Assinar).
        ViewerActions.Add(new ViewerAction("Teste: escolher área", 998, async host =>
        {
            var e = await host.Comentarios.EscolherAreaAsync("Arraste para marcar uma área.");
            host.ShowMessage(e is { } r ? $"Página {r.Pagina + 1}: {r.Area.X:0},{r.Area.Y:0} {r.Area.Width:0}×{r.Area.Height:0} pt" : "Cancelado");
        }));
        ViewerActions.Add(new ViewerAction("Teste: escolher ponto", 999, async host =>
        {
            var e = await host.Comentarios.EscolherPontoAsync("Toque onde deve ficar.");
            host.ShowMessage(e is { } r ? $"Página {r.Pagina + 1}: {r.Ponto.X:0},{r.Ponto.Y:0} pt" : "Cancelado");
        }));
#endif
    }
}
