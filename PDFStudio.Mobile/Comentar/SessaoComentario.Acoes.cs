using Microsoft.Maui.Graphics;
using PDFStudio.Core;

namespace PDFStudio.Mobile.Comentar;

// O que grava no PDF e as folhas/barras que o modo mostra. Tudo que altera o arquivo passa por IViewerHost.ApplyAsync.
public sealed partial class SessaoComentario
{
    private List<List<PointF>>? _tracosGravando;
    private int _paginaGravando = -1;

    // ------------------------------------------------------------------ desenho livre

    private void MostrarBarraDesenho()
    {
        _host.ShowFloatingBar(Interface.BarraFlutuante(
            [
                ("check", "Concluir desenho", GravarTracosAsync),
                ("desfazer", "", () => { DesfazerTraco(); return Task.CompletedTask; }),
            ],
            ["Concluir desenho", "Desfazer o último traço"]));
    }

    private void DesfazerTraco()
    {
        if (_tracos.Count == 0) return;
        int pagina = _tracoPag;
        _tracos.RemoveAt(_tracos.Count - 1);
        if (_tracos.Count == 0) _host.ShowFloatingBar(null);
        Notificar(pagina);
    }

    /// <summary>Todos os traços feitos até agora viram um comentário só (como no PC).</summary>
    private async Task GravarTracosAsync()
    {
        if (_tracos.Count == 0) return;
        int pagina = _tracoPag;
        var tracos = _tracos.Select(t => (IReadOnlyList<(double X, double Y)>)t.Select(p => ((double)p.X, (double)p.Y)).ToList()).ToList();
        var estilo = Estilo;
        string autor = Autor;
        _tracosGravando = [.. _tracos.Select(t => new List<PointF>(t))];
        _paginaGravando = pagina;
        _tracos.Clear();
        _host.ShowFloatingBar(null);
        try
        {
            await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddInk(entrada, pagina, tracos, estilo, autor, saida), "Desenho livre");
        }
        finally
        {
            _tracosGravando = null;
            Notificar(pagina);
        }
    }

    // ------------------------------------------------------------------ formas

    private async Task GravarFormaAsync(int pagina, PageViewport vp)
    {
        if (_formaIni is not { } a || _formaFim is not { } b) return;
        var forma = Forma;
        var estilo = Estilo;
        string autor = Autor;
        double min = PdfAnnotations.MinCommentSide;
        try
        {
            if (forma is TipoForma.Retangulo or TipoForma.Oval)
            {
                double x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y), w = Math.Abs(b.X - a.X), h = Math.Abs(b.Y - a.Y);
                if (w < min || h < min) return;
                var tipo = forma == TipoForma.Retangulo ? AnnotationKind.Rectangle : AnnotationKind.Oval;
                await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddShape(entrada, pagina, tipo, x, y, w, h, estilo, autor, saida), "Adicionar forma");
            }
            else
            {
                if (Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2)) < min) return;
                bool seta = forma == TipoForma.Seta;
                await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddLine(entrada, pagina, a.X, a.Y, b.X, b.Y, seta, estilo, autor, saida), "Adicionar linha");
            }
        }
        finally
        {
            _formaIni = _formaFim = null;
            Notificar(pagina);
        }
    }

    // ------------------------------------------------------------------ mover / redimensionar

    private async Task GravarMovimentoAsync()
    {
        var c = ComentarioSelecionado;
        if (c is null || _previaRect is not { } r) { _previaRect = null; return; }
        int pagina = c.PageIndex, indice = c.Index;
        bool mudou = Math.Abs(r.X - c.X) > 0.5 || Math.Abs(r.Y - c.Y) > 0.5 || Math.Abs(r.Width - c.Width) > 0.5 || Math.Abs(r.Height - c.Height) > 0.5;
        if (!mudou) { _previaRect = null; Notificar(pagina); AtualizarBarraDeComentario(); return; }
        double x = r.X, y = r.Y, w = r.Width, h = r.Height;
        try
        {
            await _host.ApplyAsync((entrada, saida) => PdfAnnotations.MoveResize(entrada, pagina, indice, x, y, w, h, saida),
                "Mover comentário");
        }
        finally
        {
            _previaRect = null;
            Notificar(pagina);
        }
    }

    // ------------------------------------------------------------------ nota, texto e carimbo

    private void AbrirFolhaNota(int pagina, PointF pt)
    {
        Interface.MostrarFolhaTexto(_host, "Nota", "", "Adicionar nota", null, async texto =>
        {
            string autor = Autor;
            var cor = Cor;
            double x = Math.Max(0, pt.X - PdfAnnotations.NoteIconSize / 2), y = Math.Max(0, pt.Y - PdfAnnotations.NoteIconSize / 2);
            await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddNote(entrada, pagina, x, y, texto, cor, autor, saida), "Adicionar nota");
        });
    }

    private void AbrirFolhaTexto(int pagina, PointF pt, PageViewport vp)
    {
        Interface.MostrarFolhaTexto(_host, "Caixa de texto", "", "Adicionar texto", this, async texto =>
        {
            string autor = Autor;
            var estilo = new AnnotationStyle(Cor, LineWidth: 0);
            double fonte = TamanhoLetra;
            double largura = Math.Min(200, Math.Max(80, vp.PaginaPt.Width * 0.7));
            double altura = PdfAnnotations.TextHeight(1, fonte);
            double x = pt.X, y = pt.Y;
            await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddTextBox(entrada, pagina, x, y, largura, altura, texto, fonte, estilo, autor, saida), "Adicionar caixa de texto");
        });
    }

    public void AbrirFolhaCarimbo() => Interface.MostrarFolhaCarimbo(_host, this);

    private async Task ColocarCarimboAsync(int pagina, PointF pt)
    {
        if (CarimboAtual() is not { } desenho)
        {
            AbrirFolhaCarimbo();
            return;
        }
        string autor = Autor;
        await _host.ApplyAsync((entrada, saida) => PdfAnnotations.AddStamp(entrada, pagina, pt.X, pt.Y, desenho, autor, saida), "Adicionar carimbo");
    }

    // ------------------------------------------------------------------ comentário selecionado

    public void AbrirFolhaEstilo() => Interface.MostrarFolhaEstilo(_host, this);

    public void AbrirFolhaDoComentario()
    {
        if (ComentarioSelecionado is { } c) Interface.MostrarFolhaComentario(_host, this, c);
    }

    private void AtualizarBarraDeComentario()
    {
        if (ComentarioSelecionado is not { } c) { _host.ShowFloatingBar(null); return; }
        if (Marcacao(c.Kind) || !Ativo)
        {
            _host.ShowFloatingBar(null);
            return;
        }
        _host.ShowFloatingBar(Interface.BarraFlutuante(
            [
                ("config", "Opções", () => { AbrirFolhaDoComentario(); return Task.CompletedTask; }),
                ("lixo", "Excluir", () => ExcluirAsync(c)),
            ],
            ["Opções do comentário", "Excluir comentário"]));
    }

    public async Task ExcluirAsync(AnnotationInfo c)
    {
        int pagina = c.PageIndex, indice = c.Index;
        _host.ShowSheet(null);
        _selCom = null;
        _host.ShowFloatingBar(null);
        await _host.ApplyAsync((entrada, saida) => PdfAnnotations.Delete(entrada, pagina, indice, saida), Marcacao(c.Kind) ? "Remover marcação" : "Excluir comentário");
    }

    public async Task TrocarCorAsync(AnnotationInfo c, string hex)
    {
        int pagina = c.PageIndex, indice = c.Index;
        var cor = AnnotationColor.FromHex(hex);
        await _host.ApplyAsync((entrada, saida) => PdfAnnotations.SetColor(entrada, pagina, indice, cor, saida), "Trocar a cor");
    }

    public async Task TrocarTextoAsync(AnnotationInfo c, string texto)
    {
        int pagina = c.PageIndex, indice = c.Index;
        await _host.ApplyAsync((entrada, saida) => PdfAnnotations.SetContents(entrada, pagina, indice, texto, saida), "Alterar o texto");
    }

    public async Task CopiarTextoDoComentarioAsync(AnnotationInfo c)
    {
        if (string.IsNullOrWhiteSpace(c.Contents)) return;
        await Clipboard.Default.SetTextAsync(c.Contents);
        _host.ShowMessage("Texto copiado");
    }

    public static string NomeDoTipo(AnnotationKind k) => k switch
    {
        AnnotationKind.Rectangle => "Retângulo",
        AnnotationKind.Oval => "Elipse",
        AnnotationKind.Line => "Linha",
        AnnotationKind.Ink => "Desenho",
        AnnotationKind.TextBox => "Caixa de texto",
        AnnotationKind.Note => "Nota",
        AnnotationKind.Highlight => "Realce",
        AnnotationKind.Underline => "Sublinhado",
        AnnotationKind.StrikeOut => "Riscado",
        AnnotationKind.Stamp => "Carimbo",
        _ => "Comentário",
    };
}
