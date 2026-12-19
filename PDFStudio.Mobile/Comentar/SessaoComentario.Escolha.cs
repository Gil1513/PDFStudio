using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Comentar;

/// <summary>Onde a pessoa escolheu na página: índice da página (base 0) e o ponto ou a área em pontos do PDF,
/// no mesmo sistema que as funções de <c>PdfAnnotations</c> usam (origem no canto de cima, à esquerda, da página como aparece).</summary>
public readonly record struct EscolhaNaPagina(int Pagina, RectF Area)
{
    public PointF Ponto => new(Area.X, Area.Y);
}

// Ponto de encaixe para outros modos (Editar, Assinar...): pedir à pessoa um ponto (toque) ou uma área (arrastar) numa página,
// usando a mesma camada de toque do modo Comentar. Enquanto a escolha está aberta, um dedo escolhe e dois dedos rolam.
public sealed partial class SessaoComentario
{
    private TaskCompletionSource<EscolhaNaPagina?>? _escolha;
    private Func<bool>? _voltarAntes; // o "Voltar" de quem pediu a escolha (ex.: sair do modo Assinar), devolvido ao terminar
    private bool _escolhaArea;
    private PointF? _escolhaIni, _escolhaFim;
    private int _escolhaPag = -1;
    private RectF? _arrastoOrigem;
    private int _arrastoPag = -1;

    /// <summary>
    /// Contornos desenhados por cima das páginas enquanto alguém (ex.: "Editar texto") quiser: para cada página, as áreas em pontos
    /// do PDF e se cada uma está escolhida (cor mais forte). Null = nada. Depois de mudar o que o provedor devolve, chame
    /// <see cref="Redesenhar"/>.
    /// </summary>
    public Func<int, IEnumerable<(RectF Area, bool Escolhido)>?>? Contornos { get; set; }

    /// <summary>Pede para a camada da página (ou de todas, com -1) se desenhar de novo.</summary>
    public void Redesenhar(int pagina = -1) => Notificar(pagina);

    public bool Escolhendo => _escolha is not null;

    /// <summary>A pessoa toca num ponto da página. Devolve null se cancelou (botão Cancelar ou voltar do Android).</summary>
    public Task<EscolhaNaPagina?> EscolherPontoAsync(string dica) => ComecarEscolha(dica, area: false);

    /// <summary>A pessoa arrasta o dedo para marcar um retângulo. Devolve null se cancelou. Áreas menores que 8 pt são ignoradas.</summary>
    public Task<EscolhaNaPagina?> EscolherAreaAsync(string dica) => ComecarEscolha(dica, area: true);

    /// <summary>
    /// A pessoa arrasta com o dedo a área <paramref name="origem"/> (pontos do PDF) da página <paramref name="pagina"/> para outro
    /// lugar da mesma página. Devolve a área no lugar novo (mesmo tamanho, dentro da página), ou null se cancelou.
    /// Um dedo que começa fora da área rola a página normalmente.
    /// </summary>
    public Task<EscolhaNaPagina?> EscolherArrastoAsync(string dica, int pagina, RectF origem)
    {
        var tarefa = ComecarEscolha(dica, area: false);
        _arrastoOrigem = origem;
        _arrastoPag = pagina;
        Notificar(pagina);
        return tarefa;
    }

    private async Task<EscolhaNaPagina?> ComecarEscolha(string dica, bool area)
    {
        TerminarEscolha(null);
        if (Ativo) await SairAsync();
        LimparSelecoes(avisar: false);
        var tcs = new TaskCompletionSource<EscolhaNaPagina?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _escolha = tcs;
        _escolhaArea = area;
        _escolhaIni = _escolhaFim = null;
        _escolhaPag = -1;
        _voltarAntes = _host.BackHandler;
        _host.BackHandler = () => { TerminarEscolha(null); return true; };
        _host.ShowFloatingBar(BarraDaEscolha(dica));
        return await tcs.Task;
    }

    /// <summary>Cancela uma escolha em andamento (ex.: o modo que pediu foi fechado).</summary>
    public void CancelarEscolha() => TerminarEscolha(null);

    /// <summary>
    /// O documento fechou (ou foi trocado) com uma escolha em andamento: esquece a escolha sem retomar quem a pediu.
    /// Retomar faria a folha do documento antigo (ex.: Tarja) reaparecer por cima do novo, e o "Voltar" guardado é do antigo.
    /// </summary>
    private void AbandonarEscolha()
    {
        _escolha = null;
        _voltarAntes = null;
        _escolhaIni = _escolhaFim = null;
        _escolhaPag = -1;
        _arrastoOrigem = null;
        _arrastoPag = -1;
    }

    private void TerminarEscolha(EscolhaNaPagina? resultado)
    {
        var tcs = _escolha;
        if (tcs is null) return;
        _escolha = null;
        int pag = _escolhaPag;
        _escolhaIni = _escolhaFim = null;
        _escolhaPag = -1;
        int pagArrasto = _arrastoPag;
        _arrastoOrigem = null;
        _arrastoPag = -1;
        if (pagArrasto >= 0 && pagArrasto != pag) Notificar(pagArrasto);
        _host.BackHandler = _voltarAntes;
        _voltarAntes = null;
        _host.ShowFloatingBar(null);
        Notificar(pag);
        tcs.TrySetResult(resultado);
    }

    private View BarraDaEscolha(string dica)
    {
        var texto = new Label
        {
            Text = dica, TextColor = Colors.White, FontSize = 15, VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.WordWrap, MaxLines = 2,
        };
        var cancelar = new Button
        {
            Text = "Cancelar", TextColor = Colors.White, BackgroundColor = Colors.Transparent, FontAttributes = FontAttributes.Bold,
            MinimumHeightRequest = 48, Padding = new Thickness(12, 0),
        };
        cancelar.Clicked += (_, _) => TerminarEscolha(null);
        var grade = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 8 };
        grade.Add(texto);
        grade.Add(cancelar, 1);
        return new Border
        {
            Content = grade, Padding = new Thickness(18, 6, 6, 6), StrokeThickness = 0, Margin = new Thickness(16, 0),
            BackgroundColor = Color.FromArgb("#1B1F2A"), StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 20 },
        };
    }

    // ------------------------------------------------------------------ chamado pelos gestos (SessaoComentario.Gestos)

    /// <summary>Com uma escolha de área aberta, o dedo é dela; num arrasto, só se começou dentro da área (com folga para o dedo).</summary>
    private bool EscolhaCapturaEm(int pagina, PointF pt, PageViewport vp)
    {
        if (_escolha is null) return false;
        if (_escolhaArea) return true;
        if (_arrastoOrigem is not { } o || pagina != _arrastoPag) return false;
        float folga = (float)vp.DpParaPt(12);
        return pt.X >= o.X - folga && pt.X <= o.Right + folga && pt.Y >= o.Y - folga && pt.Y <= o.Bottom + folga;
    }

    private void EscolhaInicio(int pagina, PointF pt)
    {
        _escolhaPag = pagina;
        _escolhaIni = _escolhaFim = pt;
    }

    private void EscolhaMover(int pagina, PointF pt)
    {
        if (pagina == _escolhaPag) _escolhaFim = pt;
    }

    private void EscolhaFim(int pagina, PointF pt, PageViewport vp)
    {
        if (_arrastoOrigem is { } origem)
        {
            if (pagina != _escolhaPag || _escolhaIni is not { } ini) { EscolhaCancelarArrasto(); return; }
            var movida = Deslocada(origem, pt.X - ini.X, pt.Y - ini.Y, vp.PaginaPt);
            if (Math.Abs(movida.X - origem.X) < 0.5 && Math.Abs(movida.Y - origem.Y) < 0.5) { EscolhaCancelarArrasto(); return; }
            TerminarEscolha(new EscolhaNaPagina(pagina, movida));
            return;
        }
        if (pagina != _escolhaPag || _escolhaIni is not { } a) { EscolhaCancelarArrasto(); return; }
        var r = new RectF(Math.Min(a.X, pt.X), Math.Min(a.Y, pt.Y), Math.Abs(pt.X - a.X), Math.Abs(pt.Y - a.Y));
        if (r.Width < 8 || r.Height < 8)
        {
            EscolhaCancelarArrasto();
            _host.ShowMessage("Arraste o dedo para marcar uma área maior.");
            return;
        }
        TerminarEscolha(new EscolhaNaPagina(pagina, r));
    }

    private void EscolhaCancelarArrasto()
    {
        int pag = _escolhaPag;
        _escolhaIni = _escolhaFim = null;
        Notificar(pag);
    }

    /// <summary>Toque curto: numa escolha de ponto, é o ponto. Devolve true se a escolha tratou o toque.</summary>
    private bool EscolhaToque(int pagina, PointF pt)
    {
        if (_escolha is null) return false;
        if (!_escolhaArea && _arrastoOrigem is null) TerminarEscolha(new EscolhaNaPagina(pagina, new RectF(pt.X, pt.Y, 0, 0)));
        return true;
    }

    /// <summary>A área deslocada, sem sair da página.</summary>
    private static RectF Deslocada(RectF r, float dx, float dy, SizeF pagina) =>
        new(Math.Clamp(r.X + dx, 0, Math.Max(0, pagina.Width - r.Width)), Math.Clamp(r.Y + dy, 0, Math.Max(0, pagina.Height - r.Height)), r.Width, r.Height);

    private void DesenharContornos(ICanvas canvas, int pagina, float k)
    {
        if (Contornos?.Invoke(pagina) is not { } areas) return;
        foreach (var (a, escolhido) in areas)
        {
            canvas.StrokeColor = escolhido ? Azul : Azul.WithAlpha(0.45f);
            canvas.StrokeSize = escolhido ? 2 : 1;
            canvas.StrokeDashPattern = escolhido ? null : [3, 3];
            if (escolhido) { canvas.FillColor = Azul.WithAlpha(0.10f); canvas.FillRectangle(a.X * k, a.Y * k, a.Width * k, a.Height * k); }
            canvas.DrawRectangle(a.X * k, a.Y * k, a.Width * k, a.Height * k);
        }
        canvas.StrokeDashPattern = null;
    }

    private void DesenharEscolha(ICanvas canvas, int pagina, float k, PageViewport vp)
    {
        if (_arrastoOrigem is { } origem && _arrastoPag == pagina)
        {
            var r = origem;
            if (_escolhaPag == pagina && _escolhaIni is { } i0 && _escolhaFim is { } f0) r = Deslocada(origem, f0.X - i0.X, f0.Y - i0.Y, vp.PaginaPt);
            canvas.FillColor = Azul.WithAlpha(0.16f);
            canvas.FillRectangle(r.X * k, r.Y * k, r.Width * k, r.Height * k);
            canvas.StrokeColor = Azul;
            canvas.StrokeSize = 2;
            canvas.StrokeDashPattern = [5, 4];
            canvas.DrawRectangle(r.X * k, r.Y * k, r.Width * k, r.Height * k);
            canvas.StrokeDashPattern = null;
            return;
        }
        if (_escolhaPag != pagina || _escolhaIni is not { } a || _escolhaFim is not { } b) return;
        float x = Math.Min(a.X, b.X) * k, y = Math.Min(a.Y, b.Y) * k, w = Math.Abs(b.X - a.X) * k, h = Math.Abs(b.Y - a.Y) * k;
        canvas.FillColor = Azul.WithAlpha(0.12f);
        canvas.FillRectangle(x, y, w, h);
        canvas.StrokeColor = Azul;
        canvas.StrokeSize = 2;
        canvas.StrokeDashPattern = [5, 4];
        canvas.DrawRectangle(x, y, w, h);
        canvas.StrokeDashPattern = null;
    }
}
