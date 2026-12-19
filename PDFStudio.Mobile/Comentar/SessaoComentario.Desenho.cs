using Microsoft.Maui.Graphics;
using PDFStudio.Core;

namespace PDFStudio.Mobile.Comentar;

// O que a camada de cada página pinta por cima da imagem: seleção de texto, traço em andamento, forma, comentário selecionado.
// A página é sempre branca (nos dois temas), então estas cores são fixas.
public sealed partial class SessaoComentario
{
    private static readonly Color Azul = Color.FromArgb("#2F6FEB");

    /// <summary>Desenha o que pertence à página <paramref name="pagina"/>. O canvas está em dp; os pontos da página viram dp pela escala do viewport.</summary>
    public void Desenhar(ICanvas canvas, int pagina, PageViewport vp)
    {
        if (!vp.Valido) return;
        float k = (float)vp.Escala;
        DesenharContornos(canvas, pagina, k);
        DesenharSelecaoDeTexto(canvas, pagina, k);
        DesenharTracos(canvas, pagina, k);
        DesenharForma(canvas, pagina, k);
        DesenharComentarioSelecionado(canvas, pagina, k);
        DesenharEscolha(canvas, pagina, k, vp);
    }

    private void DesenharSelecaoDeTexto(ICanvas canvas, int pagina, float k)
    {
        if (_selTexto is not { } st || st.Pagina != pagina || PalavrasEmCache(pagina) is not { } palavras || st.B >= palavras.Count) return;
        var escolhidas = palavras.Skip(st.A).Take(st.B - st.A + 1).ToList();
        canvas.FillColor = Azul.WithAlpha(0.30f);
        foreach (var (x, y, w, h) in PdfTextLayout.LineRects(escolhidas))
            canvas.FillRoundedRectangle((float)(x * k), (float)(y * k), (float)(w * k), (float)(h * k), 2);
        if (_modo == Modo.Marcacao) return; // durante o arraste de uma marcação só aparece o fundo
        Alca(canvas, (float)escolhidas[0].X * k, (float)escolhidas[0].Bottom * k);
        Alca(canvas, (float)escolhidas[^1].Right * k, (float)escolhidas[^1].Bottom * k);
    }

    /// <summary>Alça de seleção: gota azul com a ponta virada para cima, encostada no texto.</summary>
    private static void Alca(ICanvas canvas, float x, float y)
    {
        canvas.FillColor = Azul;
        canvas.FillCircle(x, y + 9, 8);
        canvas.FillRectangle(x - 1, y, 9, 9);
        canvas.FillCircle(x, y + 9, 8);
        canvas.StrokeColor = Colors.White;
        canvas.StrokeSize = 1.5f;
        canvas.DrawCircle(x, y + 9, 8);
    }

    private void DesenharTracos(ICanvas canvas, int pagina, float k)
    {
        var listas = new List<List<PointF>>();
        if (_tracoPag == pagina) { listas.AddRange(_tracos); if (_tracoAtual is not null) listas.Add(_tracoAtual); }
        if (_tracosGravando is not null && _paginaGravando == pagina) listas.AddRange(_tracosGravando);
        if (listas.Count == 0) return;
        var c = Colors.Black;
        try { c = Color.FromArgb(CorComentarioHex); } catch { }
        canvas.StrokeColor = c;
        canvas.StrokeSize = Math.Max(1.5f, (float)Espessura * k);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        foreach (var traco in listas)
        {
            if (traco.Count < 2) continue;
            var path = new PathF();
            path.MoveTo(traco[0].X * k, traco[0].Y * k);
            for (int i = 1; i < traco.Count; i++) path.LineTo(traco[i].X * k, traco[i].Y * k);
            canvas.DrawPath(path);
        }
    }

    private void DesenharForma(ICanvas canvas, int pagina, float k)
    {
        if (_formaPag != pagina || _formaIni is not { } a || _formaFim is not { } b) return;
        canvas.StrokeColor = Color.FromArgb(CorComentarioHex);
        canvas.StrokeSize = Math.Max(1.5f, (float)Espessura * k);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        switch (Forma)
        {
            case TipoForma.Retangulo:
                canvas.DrawRectangle(Math.Min(a.X, b.X) * k, Math.Min(a.Y, b.Y) * k, Math.Abs(b.X - a.X) * k, Math.Abs(b.Y - a.Y) * k);
                break;
            case TipoForma.Oval:
                canvas.DrawEllipse(Math.Min(a.X, b.X) * k, Math.Min(a.Y, b.Y) * k, Math.Abs(b.X - a.X) * k, Math.Abs(b.Y - a.Y) * k);
                break;
            default:
                canvas.DrawLine(a.X * k, a.Y * k, b.X * k, b.Y * k);
                if (Forma == TipoForma.Seta)
                {
                    double ang = Math.Atan2(b.Y - a.Y, b.X - a.X), cabeca = Math.Max(8, Espessura * 4) * k, abre = Math.PI / 7;
                    canvas.DrawLine(b.X * k, b.Y * k, (float)(b.X * k - cabeca * Math.Cos(ang - abre)), (float)(b.Y * k - cabeca * Math.Sin(ang - abre)));
                    canvas.DrawLine(b.X * k, b.Y * k, (float)(b.X * k - cabeca * Math.Cos(ang + abre)), (float)(b.Y * k - cabeca * Math.Sin(ang + abre)));
                }
                break;
        }
    }

    private void DesenharComentarioSelecionado(ICanvas canvas, int pagina, float k)
    {
        if (ComentarioSelecionadoEm(pagina) is not { } c) return;
        var r = _previaRect ?? new RectF((float)c.X, (float)c.Y, (float)c.Width, (float)c.Height);
        float x = r.X * k, y = r.Y * k, w = r.Width * k, h = r.Height * k;
        canvas.FillColor = Azul.WithAlpha(0.08f);
        canvas.FillRectangle(x, y, w, h);
        canvas.StrokeColor = Azul;
        canvas.StrokeSize = 2;
        canvas.StrokeDashPattern = _previaRect is null ? null : [4, 3];
        canvas.DrawRectangle(x, y, w, h);
        canvas.StrokeDashPattern = null;
        if (!PdfAnnotations.CanResize(c.Kind)) return;
        foreach (var (cx, cy) in new[] { (x, y), (x + w, y), (x, y + h), (x + w, y + h) })
        {
            canvas.FillColor = Colors.White;
            canvas.FillCircle(cx, cy, 7);
            canvas.StrokeColor = Azul;
            canvas.StrokeSize = 2;
            canvas.DrawCircle(cx, cy, 7);
        }
    }
}
