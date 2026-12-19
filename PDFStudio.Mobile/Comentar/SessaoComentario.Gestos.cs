using Microsoft.Maui.Graphics;
using PDFStudio.Core;

namespace PDFStudio.Mobile.Comentar;

// Gestos: a camada nativa (CamadaPagina) manda os eventos já em pontos da página; aqui se decide o que cada um faz.
// Regra de rolagem × desenho: no começo do toque a camada pergunta QuerCapturar. Com "sim" o dedo é nosso (a lista não
// rola); com "não" o dedo é da lista. Segundo dedo sempre devolve o gesto à lista (rolagem com dois dedos).
public sealed partial class SessaoComentario
{
    private enum Modo { Nenhum, Escolha, Traco, Forma, Marcacao, AlcaTexto, SelecaoLonga, Mover, Redimensionar }

    /// <summary>Tamanho do alvo das alças e da área de toque em volta dos comentários, em dp.</summary>
    private const double AlvoDp = 28;

    private Modo _candidato, _modo;
    private int _pagGesto;
    private PointF _ptInicio;
    private int _ancora = -1;
    private int _canto;
    private int _alcaEscolhida; // 0 = início da seleção de texto, 1 = fim
    private RectF _rectOrig;
    private RectF? _previaRect;

    // desenho livre
    private readonly List<List<PointF>> _tracos = [];
    private List<PointF>? _tracoAtual;
    private int _tracoPag = -1;

    // forma em andamento
    private PointF? _formaIni, _formaFim;
    private int _formaPag = -1;

    // ------------------------------------------------------------------ começo do toque

    /// <summary>O dedo que acabou de tocar em <paramref name="pt"/> é da ferramenta (true) ou é da lista, para rolar (false)?</summary>
    public bool QuerCapturar(int pagina, PointF pt, PageViewport vp)
    {
        GarantirPalavras(pagina);
        _candidato = Classificar(pagina, pt, vp);
        return _candidato != Modo.Nenhum;
    }

    private Modo Classificar(int pagina, PointF pt, PageViewport vp)
    {
        if (EscolhaCapturaEm(pagina, pt, vp)) return Modo.Escolha;
        if (_escolha is not null) return Modo.Nenhum; // escolha de ponto: um dedo rola, o toque curto escolhe
        if (_selTexto is { } st && st.Pagina == pagina && AlcaDeTextoProxima(st, pt, vp) is { } alca)
        {
            _alcaEscolhida = alca;
            return Modo.AlcaTexto;
        }
        switch (Ferramenta)
        {
            case Ferramenta.Realcar or Ferramenta.Sublinhar or Ferramenta.Riscar: return Modo.Marcacao;
            case Ferramenta.Caneta: return Modo.Traco;
            case Ferramenta.Forma: return Modo.Forma;
            case Ferramenta.Selecionar when ComentarioSelecionadoEm(pagina) is { } c && PdfAnnotations.CanMove(c.Kind):
                double tol = vp.DpParaPt(AlvoDp);
                if (PdfAnnotations.CanResize(c.Kind) && CantoProximo(c, pt, tol) is { } canto)
                {
                    _canto = canto;
                    return Modo.Redimensionar;
                }
                if (Contem(c, pt, vp.DpParaPt(8))) return Modo.Mover;
                return Modo.Nenhum;
            default: return Modo.Nenhum;
        }
    }

    public void ArrastoInicio(int pagina, PointF ptDown, PageViewport vp)
    {
        _modo = _candidato;
        _pagGesto = pagina;
        _ptInicio = ptDown;
        switch (_modo)
        {
            case Modo.Escolha:
                EscolhaInicio(pagina, ptDown);
                break;
            case Modo.Traco:
                if (_tracos.Count > 0 && _tracoPag != pagina) _ = GravarTracosAsync(); // começou em outra página: grava o que havia
                _tracoPag = pagina;
                _tracoAtual = [ptDown];
                _host.ShowFloatingBar(null);
                break;
            case Modo.Forma:
                _formaPag = pagina;
                _formaIni = _formaFim = ptDown;
                break;
            case Modo.Marcacao:
                LimparSelecaoDeTexto();
                _ancora = PalavraMaisProxima(pagina, ptDown.X, ptDown.Y);
                // Começou longe de qualquer texto (num espaço em branco, numa imagem): não marca nada, em vez de pegar a palavra mais próxima.
                if (_ancora >= 0 && PalavrasEmCache(pagina) is { } pals && pals[_ancora].DistanceTo(ptDown.X, ptDown.Y) > vp.DpParaPt(28)) _ancora = SemAncora;
                break;
            case Modo.AlcaTexto when _selTexto is { } st:
                _ancora = _alcaEscolhida == 0 ? st.B : st.A;
                break;
            case Modo.Mover or Modo.Redimensionar when ComentarioSelecionadoEm(pagina) is { } c:
                _rectOrig = new RectF((float)c.X, (float)c.Y, (float)c.Width, (float)c.Height);
                _previaRect = _rectOrig;
                _host.ShowFloatingBar(null);
                break;
        }
        Notificar(pagina);
    }

    public void ArrastoMover(int pagina, PointF pt, PageViewport vp)
    {
        if (pagina != _pagGesto) return;
        switch (_modo)
        {
            case Modo.Escolha:
                EscolhaMover(pagina, pt);
                break;
            case Modo.Traco when _tracoAtual is { } traco:
                var ultimo = traco[^1];
                if (Math.Abs(pt.X - ultimo.X) + Math.Abs(pt.Y - ultimo.Y) >= vp.DpParaPt(1.2)) traco.Add(pt);
                break;
            case Modo.Forma:
                _formaFim = pt;
                break;
            case Modo.Marcacao or Modo.SelecaoLonga or Modo.AlcaTexto:
                AtualizarSelecaoPorArrasto(pagina, pt);
                break;
            case Modo.Mover:
                _previaRect = Mover(_rectOrig, pt.X - _ptInicio.X, pt.Y - _ptInicio.Y, vp.PaginaPt);
                break;
            case Modo.Redimensionar:
                _previaRect = Redimensionar(_rectOrig, _canto, pt, vp.PaginaPt);
                break;
        }
        Notificar(pagina);
    }

    public void ArrastoFim(int pagina, PointF pt, PageViewport vp)
    {
        if (pagina != _pagGesto) { ArrastoCancelar(); return; }
        ArrastoMover(pagina, pt, vp);
        var modo = _modo;
        _modo = Modo.Nenhum;
        switch (modo)
        {
            case Modo.Escolha:
                EscolhaFim(pagina, pt, vp);
                return;
            case Modo.Traco:
                if (_tracoAtual is { Count: >= 2 } t) _tracos.Add(t);
                _tracoAtual = null;
                if (_tracos.Count > 0) MostrarBarraDesenho();
                break;
            case Modo.Forma:
                _ = GravarFormaAsync(pagina, vp);
                break;
            case Modo.Marcacao:
                _ = GravarMarcacaoAsync(Ferramenta);
                break;
            case Modo.AlcaTexto or Modo.SelecaoLonga:
                MostrarBarraSelecaoTexto();
                break;
            case Modo.Mover or Modo.Redimensionar:
                _ = GravarMovimentoAsync();
                break;
        }
        Notificar(pagina);
    }

    /// <summary>O gesto foi tomado de volta (segundo dedo para rolar, ou a lista assumiu): descarta o que estava em andamento.</summary>
    public void ArrastoCancelar()
    {
        var modo = _modo;
        _modo = Modo.Nenhum;
        if (modo == Modo.Escolha) { EscolhaCancelarArrasto(); return; }
        _tracoAtual = null;
        _formaIni = _formaFim = null;
        _previaRect = null;
        if (modo is Modo.Marcacao) _selTexto = null;
        if (modo is Modo.AlcaTexto or Modo.SelecaoLonga && _selTexto is not null) MostrarBarraSelecaoTexto();
        if (_tracos.Count > 0) MostrarBarraDesenho();
        else if (modo is Modo.Mover or Modo.Redimensionar) AtualizarBarraDeComentario();
        Notificar(_pagGesto);
    }

    // ------------------------------------------------------------------ toque curto e longo

    public void Toque(int pagina, PointF pt, PageViewport vp)
    {
        if (EscolhaToque(pagina, pt)) return;
        if (_selTexto is not null)
        {
            LimparSelecaoDeTexto();
            Notificar();
            if (Ferramenta is Ferramenta.Ler) return;
        }
        switch (Ferramenta)
        {
            case Ferramenta.Selecionar:
                var c = ComentarioEm(pagina, pt, vp.DpParaPt(10));
                if (c is null) { if (_selCom is not null) { LimparSelecaoDeComentario(); Notificar(); } return; }
                SelecionarComentario(c);
                if (Marcacao(c.Kind)) AbrirFolhaDoComentario();
                break;
            case Ferramenta.Texto:
                AbrirFolhaTexto(pagina, pt, vp);
                break;
            case Ferramenta.Nota:
                AbrirFolhaNota(pagina, pt);
                break;
            case Ferramenta.Carimbo:
                _ = ColocarCarimboAsync(pagina, pt);
                break;
        }
    }

    /// <summary>Toque longo. Devolve true se começou uma seleção de texto que o mesmo dedo pode continuar arrastando.</summary>
    public bool ToqueLongo(int pagina, PointF pt, PageViewport vp)
    {
        if (_escolha is not null) return false;
        if (Ferramenta.Desenha() || Ferramenta is Ferramenta.Texto or Ferramenta.Nota or Ferramenta.Carimbo) return false;
        if (Ferramenta == Ferramenta.Selecionar && ComentarioEm(pagina, pt, vp.DpParaPt(10)) is { } c)
        {
            SelecionarComentario(c);
            AbrirFolhaDoComentario();
            return false;
        }
        var palavras = PalavrasEmCache(pagina);
        if (palavras is null || palavras.Count == 0) return false;
        int i = PalavraMaisProxima(pagina, pt.X, pt.Y);
        if (i < 0 || palavras[i].DistanceTo(pt.X, pt.Y) > vp.DpParaPt(24)) return false;
        LimparSelecaoDeComentario();
        _selTexto = new SelTexto(pagina, i, i);
        _ancora = i;
        _pagGesto = pagina;
        _modo = Modo.SelecaoLonga;
        _host.ShowFloatingBar(null);
        Notificar(pagina);
        return true;
    }

    // ------------------------------------------------------------------ geometria dos comentários

    private static bool Marcacao(AnnotationKind k) => k is AnnotationKind.Highlight or AnnotationKind.Underline or AnnotationKind.StrikeOut;

    private static bool Contem(AnnotationInfo c, PointF p, double folga) =>
        p.X >= c.X - folga && p.X <= c.X + c.Width + folga && p.Y >= c.Y - folga && p.Y <= c.Y + c.Height + folga;

    /// <summary>O comentário sob o ponto (entre os que cobrem o ponto, o de menor área).</summary>
    private AnnotationInfo? ComentarioEm(int pagina, PointF pt, double folga) =>
        ComentariosDa(pagina).Where(c => Contem(c, pt, folga)).OrderBy(c => c.Width * c.Height).FirstOrDefault();

    /// <summary>0 = canto superior esquerdo, 1 = superior direito, 2 = inferior esquerdo, 3 = inferior direito; null = nenhum perto.</summary>
    private static int? CantoProximo(AnnotationInfo c, PointF p, double tol)
    {
        (double X, double Y)[] cantos = [(c.X, c.Y), (c.X + c.Width, c.Y), (c.X, c.Y + c.Height), (c.X + c.Width, c.Y + c.Height)];
        int melhor = -1;
        double menor = tol;
        for (int i = 0; i < 4; i++)
        {
            double d = Math.Sqrt(Math.Pow(cantos[i].X - p.X, 2) + Math.Pow(cantos[i].Y - p.Y, 2));
            if (d <= menor) { menor = d; melhor = i; }
        }
        return melhor < 0 ? null : melhor;
    }

    private static RectF Mover(RectF r, double dx, double dy, SizeF pagina)
    {
        double x = Math.Clamp(r.X + dx, 0, Math.Max(0, pagina.Width - r.Width));
        double y = Math.Clamp(r.Y + dy, 0, Math.Max(0, pagina.Height - r.Height));
        return new RectF((float)x, (float)y, r.Width, r.Height);
    }

    /// <summary>Puxa o canto <paramref name="canto"/> até <paramref name="p"/>; o canto oposto fica parado.</summary>
    private static RectF Redimensionar(RectF r, int canto, PointF p, SizeF pagina)
    {
        double min = PdfAnnotations.MinCommentSide;
        double esq = r.X, topo = r.Y, dir = r.X + r.Width, base_ = r.Y + r.Height;
        double px = Math.Clamp(p.X, 0, pagina.Width), py = Math.Clamp(p.Y, 0, pagina.Height);
        if (canto is 0 or 2) esq = Math.Min(px, dir - min); else dir = Math.Max(px, esq + min);
        if (canto is 0 or 1) topo = Math.Min(py, base_ - min); else base_ = Math.Max(py, topo + min);
        return new RectF((float)esq, (float)topo, (float)(dir - esq), (float)(base_ - topo));
    }

    // ------------------------------------------------------------------ seleção de comentário

    private (int Pagina, int Indice)? _selCom;

    public AnnotationInfo? ComentarioSelecionado => _selCom is { } s ? ComentariosDa(s.Pagina).FirstOrDefault(a => a.Index == s.Indice) : null;

    private AnnotationInfo? ComentarioSelecionadoEm(int pagina) => _selCom is { } s && s.Pagina == pagina ? ComentarioSelecionado : null;

    public void SelecionarComentario(AnnotationInfo c)
    {
        LimparSelecaoDeTexto();
        _selCom = (c.PageIndex, c.Index);
        Notificar(c.PageIndex);
        AtualizarBarraDeComentario();
        EstadoMudou?.Invoke();
    }

    private void LimparSelecaoDeComentario()
    {
        _selCom = null;
        _previaRect = null;
        _host.ShowFloatingBar(null);
    }

    /// <summary>Depois de recarregar o arquivo: a seleção continua se o mesmo índice ainda é um comentário do mesmo tipo.</summary>
    private void ResolverSelecaoDeComentario()
    {
        if (_selCom is null) return;
        if (ComentarioSelecionado is null) { _selCom = null; _host.ShowFloatingBar(null); }
        else if (_modo == Modo.Nenhum) AtualizarBarraDeComentario();
    }

    private void LimparSelecoes(bool avisar = true)
    {
        _selTexto = null;
        _selCom = null;
        _previaRect = null;
        if (avisar) _host.ShowFloatingBar(null);
    }

    /// <summary>Seleciona (e leva à tela) um comentário da lista de comentários.</summary>
    public async Task IrParaComentarioAsync(AnnotationInfo c)
    {
        if (!Ativo) await EntrarAsync();
        if (Ferramenta != Ferramenta.Selecionar) await EscolherAsync(Ferramenta.Selecionar);
        await _host.GoToPageAsync(c.PageIndex);
        if (_porPagina.Count == 0 || ComentariosDa(c.PageIndex).All(a => a.Index != c.Index)) await RecarregarComentariosAsync();
        var atual = ComentariosDa(c.PageIndex).FirstOrDefault(a => a.Index == c.Index);
        if (atual is not null) SelecionarComentario(atual);
    }
}
