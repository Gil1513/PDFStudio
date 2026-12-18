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
    private bool _escolhaArea;
    private PointF? _escolhaIni, _escolhaFim;
    private int _escolhaPag = -1;

    public bool Escolhendo => _escolha is not null;

    /// <summary>A pessoa toca num ponto da página. Devolve null se cancelou (botão Cancelar ou voltar do Android).</summary>
    public Task<EscolhaNaPagina?> EscolherPontoAsync(string dica) => ComecarEscolha(dica, area: false);

    /// <summary>A pessoa arrasta o dedo para marcar um retângulo. Devolve null se cancelou. Áreas menores que 8 pt são ignoradas.</summary>
    public Task<EscolhaNaPagina?> EscolherAreaAsync(string dica) => ComecarEscolha(dica, area: true);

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
        _host.BackHandler = () => { TerminarEscolha(null); return true; };
        _host.ShowFloatingBar(BarraDaEscolha(dica));
        return await tcs.Task;
    }

    /// <summary>Cancela uma escolha em andamento (ex.: o modo que pediu foi fechado).</summary>
    public void CancelarEscolha() => TerminarEscolha(null);

    private void TerminarEscolha(EscolhaNaPagina? resultado)
    {
        var tcs = _escolha;
        if (tcs is null) return;
        _escolha = null;
        int pag = _escolhaPag;
        _escolhaIni = _escolhaFim = null;
        _escolhaPag = -1;
        _host.BackHandler = null;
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

    /// <summary>Com uma escolha de área aberta, o dedo é dela.</summary>
    private bool EscolhaCaptura => _escolha is not null && _escolhaArea;

    private void EscolhaInicio(int pagina, PointF pt)
    {
        _escolhaPag = pagina;
        _escolhaIni = _escolhaFim = pt;
    }

    private void EscolhaMover(int pagina, PointF pt)
    {
        if (pagina == _escolhaPag) _escolhaFim = pt;
    }

    private void EscolhaFim(int pagina, PointF pt)
    {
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
        if (!_escolhaArea) TerminarEscolha(new EscolhaNaPagina(pagina, new RectF(pt.X, pt.Y, 0, 0)));
        return true;
    }

    private void DesenharEscolha(ICanvas canvas, int pagina, float k)
    {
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
