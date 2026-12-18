using Microsoft.Maui.Graphics;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Comentar;

/// <summary>
/// A camada que cobre cada página (D8): pinta os resultados da pesquisa e o que o modo Comentar mostra (seleção, traço em
/// andamento, comentário selecionado) e recebe o toque. O toque vem do Android já filtrado por <see cref="ToqueNativo"/>,
/// em dp dentro da camada; aqui vira ponto da página (<see cref="PageViewport"/>) e vai para a <see cref="SessaoComentario"/>.
/// </summary>
public sealed class CamadaPagina : GraphicsView, IDrawable
{
    public CamadaPagina()
    {
        Drawable = this;
        InputTransparent = false;
    }

    public PageItem? Item { get; set; }

    /// <summary>Toque duplo (só em Ler e Selecionar): posição como fração da página.</summary>
    public event EventHandler<PagePointEventArgs>? DuploToque;

    private SessaoComentario? Sessao => Item?.Sessao;

    private PageViewport? Viewport()
    {
        if (Item is null || Width <= 0) return null;
        var vp = new PageViewport(Width, Item.Renderer.PageSize(Item.Index));
        return vp.Valido ? vp : null;
    }

    // ------------------------------------------------------------------ desenho

    public List<(PDFStudio.Core.SearchBox Caixa, bool EAtual)> Achados { get; set; } = [];

    public void Draw(ICanvas canvas, RectF dirty)
    {
        if (Item is null) return;
        var tamanho = Item.Renderer.PageSize(Item.Index);
        if (tamanho.Width <= 0) return;
        var vp = new PageViewport(dirty.Width, tamanho);
        float k = (float)vp.Escala;
        if (Achados.Count > 0)
        {
            var normal = (Application.Current?.Resources["MarcaAmarelo"] as Color ?? Colors.Yellow).WithAlpha(0.55f);
            var atual = (Application.Current?.Resources["MarcaLaranja"] as Color ?? Colors.Orange).WithAlpha(0.8f);
            foreach (var (c, eAtual) in Achados)
            {
                var r = new RectF((float)c.X * k - 1, (float)c.Y * k - 1, (float)c.Width * k + 2, (float)c.Height * k + 2);
                canvas.FillColor = eAtual ? atual : normal;
                canvas.FillRoundedRectangle(r, 2);
                if (eAtual)
                {
                    canvas.StrokeColor = Colors.Black.WithAlpha(0.45f);
                    canvas.StrokeSize = 1.5f;
                    canvas.DrawRoundedRectangle(r, 2);
                }
            }
        }
        Sessao?.Desenhar(canvas, Item.Index, vp);
    }

    // ------------------------------------------------------------------ toque (chamado pelo ToqueNativo, na linha principal)

    private PointF Pt(PointF dp) => Viewport() is { } vp ? vp.ParaPt(dp.X, dp.Y) : dp;

    /// <summary>Começo do toque: este dedo é da ferramenta (true) ou da lista (false)?</summary>
    internal bool AoBaixar(PointF dp)
    {
        if (Sessao is not { } s || Item is null || Viewport() is not { } vp) return false;
        return s.QuerCapturar(Item.Index, vp.ParaPt(dp.X, dp.Y), vp);
    }

    internal void AoComecarArrasto(PointF dpDown)
    {
        if (Sessao is { } s && Item is not null && Viewport() is { } vp) s.ArrastoInicio(Item.Index, vp.ParaPt(dpDown.X, dpDown.Y), vp);
    }

    internal void AoArrastar(PointF dp)
    {
        if (Sessao is { } s && Item is not null && Viewport() is { } vp) s.ArrastoMover(Item.Index, vp.ParaPt(dp.X, dp.Y), vp);
    }

    internal void AoSoltar(PointF dp)
    {
        if (Sessao is { } s && Item is not null && Viewport() is { } vp) s.ArrastoFim(Item.Index, vp.ParaPt(dp.X, dp.Y), vp);
    }

    internal void AoCancelar() => Sessao?.ArrastoCancelar();

    internal void AoToque(PointF dp)
    {
        if (Sessao is { } s && Item is not null && Viewport() is { } vp) s.Toque(Item.Index, vp.ParaPt(dp.X, dp.Y), vp);
    }

    /// <summary>Devolve true se o toque longo começou uma seleção que o mesmo dedo pode continuar arrastando.</summary>
    internal bool AoToqueLongo(PointF dp)
    {
        if (Sessao is { } s && Item is not null && Viewport() is { } vp) return s.ToqueLongo(Item.Index, vp.ParaPt(dp.X, dp.Y), vp);
        return false;
    }

    internal void AoToqueDuplo(PointF dp)
    {
        if (Sessao?.Escolhendo == true) return;
        var f = Sessao?.Ferramenta;
        if (f is Ferramenta.Realcar or Ferramenta.Sublinhar or Ferramenta.Riscar or Ferramenta.Caneta or Ferramenta.Forma
            or Ferramenta.Texto or Ferramenta.Nota or Ferramenta.Carimbo) return;
        DuploToque?.Invoke(this, new PagePointEventArgs(Item, 2.5,
            Width <= 0 ? 0.5 : Math.Clamp(dp.X / Width, 0, 1), Height <= 0 ? 0.5 : Math.Clamp(dp.Y / Height, 0, 1)));
    }
}
