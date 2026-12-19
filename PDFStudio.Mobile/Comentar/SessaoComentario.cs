using Microsoft.Maui.Graphics;
using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Comentar;

/// <summary>
/// Tudo o que o modo Comentar sabe de um documento aberto: ferramenta, cor, traços em andamento, seleção (de texto e de
/// comentário) e a lista de comentários. Um objeto por visualizador. As páginas (<see cref="CamadaPagina"/>) só repassam o
/// toque e pedem para desenhar; toda alteração do PDF passa por <see cref="IViewerHost.ApplyAsync"/>.
/// </summary>
public sealed partial class SessaoComentario
{
    /// <summary>Nome do autor gravado nos comentários. No PC vem do nome do usuário do Windows; no celular não existe
    /// um nome assim, então vem de uma preferência ("autor_comentarios") que a tela de Configurações pode preencher.</summary>
    public const string ChaveAutor = "autor_comentarios";

    private readonly IViewerHost _host;

    public SessaoComentario(IViewerHost host)
    {
        _host = host;
        CarregarPreferencias();
    }

    public IViewerHost Host => _host;

    public bool Ativo { get; private set; }
    public Ferramenta Ferramenta { get; private set; } = Ferramenta.Ler;

    /// <summary>Muda algo que as páginas desenham: o argumento é o índice da página (ou -1 para todas).</summary>
    public event Action<int>? Mudou;

    /// <summary>A ferramenta, a cor ou a seleção mudou: a barra do modo se atualiza.</summary>
    public event Action? EstadoMudou;

    private void Notificar(int pagina = -1) => Mudou?.Invoke(pagina);

    private static string Autor => Preferences.Default.Get(ChaveAutor, "").Trim();

    // ------------------------------------------------------------------ modo

    public async Task EntrarAsync()
    {
        if (Ativo) return;
        Ativo = true;
        Ferramenta = Ferramenta.Selecionar;
        _host.BackHandler = AoVoltar;
        _host.ShowToolbar(new BarraComentar(this));
        _host.ShowMessage(Ferramenta.Dica());
        await RecarregarComentariosAsync();
        Notificar();
        EstadoMudou?.Invoke();
    }

    /// <summary>"Concluído": grava o desenho pendente e volta ao modo Ler.</summary>
    public async Task SairAsync()
    {
        if (!Ativo) return;
        await ConfirmarPendenteAsync();
        Ativo = false;
        Ferramenta = Ferramenta.Ler;
        _host.BackHandler = null;
        LimparSelecoes();
        _host.ShowSheet(null);
        _host.ShowToolbar(null);
        Notificar();
    }

    /// <summary>O visualizador fechou o documento.</summary>
    public void Reiniciar()
    {
        AbandonarEscolha();
        Ativo = false;
        Ferramenta = Ferramenta.Ler;
        _host.BackHandler = null;
        _tracos.Clear();
        _tracoAtual = null;
        _formaIni = _formaFim = null;
        _porPagina = [];
        _palavras.Clear();
        _palavrasDe = null;
        LimparSelecoes(avisar: false);
        _host.ShowToolbar(null);
        _host.ShowFloatingBar(null);
    }

    public async Task EscolherAsync(Ferramenta f)
    {
        if (!Ativo || f == Ferramenta.Ler) return;
        if (f != Ferramenta)
        {
            await ConfirmarPendenteAsync();
            LimparSelecoes();
            Ferramenta = f;
            Notificar();
            EstadoMudou?.Invoke();
            _host.ShowMessage(f.Dica());
        }
        if (f == Ferramenta.Carimbo) AbrirFolhaCarimbo();
    }

    /// <summary>Voltar do Android dentro do modo: fecha o que está em primeiro plano; por último sai do modo.</summary>
    private bool AoVoltar()
    {
        if (_selTexto is not null || _selCom is not null) { LimparSelecoes(); Notificar(); return true; }
        if (_tracos.Count > 0) { _ = ConfirmarPendenteAsync(); return true; }
        _ = SairAsync();
        return true;
    }

    /// <summary>Grava o que ficou pendente (os traços da caneta). Chamado antes de trocar de ferramenta, sair do modo, salvar ou fechar.</summary>
    public async Task ConfirmarPendenteAsync()
    {
        if (_tracos.Count > 0) await GravarTracosAsync();
    }

    public bool TemPendente => _tracos.Count > 0;

    // ------------------------------------------------------------------ chamado pelo visualizador

    /// <summary>O arquivo mudou (alteração, desfazer, refazer): relê os comentários e refaz a seleção.</summary>
    public void AoRecarregar()
    {
        _palavras.Clear();
        _palavrasDe = null;
        _selTexto = null;
        if (Ativo || _selCom is not null) _ = RecarregarComentariosAsync();
        else Notificar();
    }

    // ------------------------------------------------------------------ comentários do documento

    private Dictionary<int, List<AnnotationInfo>> _porPagina = [];

    public IReadOnlyList<AnnotationInfo> ComentariosDa(int pagina) =>
        _porPagina.TryGetValue(pagina, out var l) ? l : [];

    public async Task<List<AnnotationInfo>> ListarAsync()
    {
        string arquivo = _host.CurrentFile;
        try { return await Task.Run(() => PdfAnnotations.List(arquivo)); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return []; }
    }

    private async Task RecarregarComentariosAsync()
    {
        string arquivo = _host.CurrentFile;
        var lista = await ListarAsync();
        if (arquivo != _host.CurrentFile) return; // chegou outra versão enquanto lia
        _porPagina = lista.Where(a => !a.Hidden).GroupBy(a => a.PageIndex).ToDictionary(g => g.Key, g => g.ToList());
        ResolverSelecaoDeComentario();
        Notificar();
        EstadoMudou?.Invoke();
    }

    // ------------------------------------------------------------------ preferências (as mesmas escolhas do PC)

    public static readonly (string Nome, string Hex)[] Paleta =
    [
        ("Vermelho", "#E53935"), ("Laranja", "#FB8C00"), ("Amarelo", "#FDD835"), ("Verde", "#43A047"),
        ("Azul", "#1E88E5"), ("Roxo", "#8E24AA"), ("Preto", "#212121"),
    ];

    /// <summary>Cores de marca-texto do desenho das telas (iguais às de design/mobile/SISTEMA.md).</summary>
    public static readonly (string Nome, string Hex)[] PaletaRealce =
    [
        ("Amarelo", "#FFE066"), ("Verde", "#8CE99A"), ("Azul", "#74C0FC"), ("Rosa", "#F783AC"), ("Laranja", "#FFA94D"), ("Vermelho", "#FF6B6B"),
    ];

    public static readonly double[] Espessuras = [1, 2, 3, 5, 8];
    public static readonly double[] TamanhosLetra = [10, 12, 14, 18, 24, 36];

    public string CorComentarioHex { get; private set; } = "#E53935";
    public string CorRealceHex { get; private set; } = "#FFE066";
    public double Espessura { get; private set; } = 2;
    public double TamanhoLetra { get; private set; } = 12;
    public TipoForma Forma { get; private set; } = TipoForma.Retangulo;
    public int ModeloCarimbo { get; private set; }
    public string TextoCarimboLivre { get; private set; } = "";
    public bool CarimboComDetalhe { get; private set; }

    private void CarregarPreferencias()
    {
        var p = Preferences.Default;
        CorComentarioHex = p.Get("coment_cor", CorComentarioHex);
        CorRealceHex = p.Get("coment_cor_realce", CorRealceHex);
        Espessura = p.Get("coment_espessura", Espessura);
        TamanhoLetra = p.Get("coment_letra", TamanhoLetra);
        Forma = (TipoForma)Math.Clamp(p.Get("coment_forma", (int)Forma), 0, 3);
        ModeloCarimbo = Math.Clamp(p.Get("coment_carimbo", 0), 0, ModelosCarimbo.Length - 1);
        TextoCarimboLivre = p.Get("coment_carimbo_texto", "");
        CarimboComDetalhe = p.Get("coment_carimbo_detalhe", false);
    }

    /// <summary>A cor da ferramenta em uso (o realce guarda a sua separada, como no PC).</summary>
    public string CorHex => Ferramenta == Ferramenta.Realcar ? CorRealceHex : CorComentarioHex;

    public AnnotationColor Cor => AnnotationColor.FromHex(CorHex);

    public void DefinirCor(string hex)
    {
        if (Ferramenta == Ferramenta.Realcar) { CorRealceHex = hex; Preferences.Default.Set("coment_cor_realce", hex); }
        else { CorComentarioHex = hex; Preferences.Default.Set("coment_cor", hex); }
        Notificar();
        EstadoMudou?.Invoke();
    }

    public void DefinirEspessura(double v) { Espessura = v; Preferences.Default.Set("coment_espessura", v); EstadoMudou?.Invoke(); Notificar(); }

    public void DefinirTamanhoLetra(double v) { TamanhoLetra = v; Preferences.Default.Set("coment_letra", v); EstadoMudou?.Invoke(); }

    public void DefinirForma(TipoForma f) { Forma = f; Preferences.Default.Set("coment_forma", (int)f); EstadoMudou?.Invoke(); }

    public void DefinirCarimbo(int modelo, string textoLivre, bool detalhe)
    {
        ModeloCarimbo = Math.Clamp(modelo, 0, ModelosCarimbo.Length - 1);
        TextoCarimboLivre = textoLivre;
        CarimboComDetalhe = detalhe;
        var p = Preferences.Default;
        p.Set("coment_carimbo", ModeloCarimbo);
        p.Set("coment_carimbo_texto", textoLivre);
        p.Set("coment_carimbo_detalhe", detalhe);
        EstadoMudou?.Invoke();
    }

    /// <summary>Modelos de carimbo do PC (o último é o personalizado).</summary>
    public static readonly (string Rotulo, string Texto, string Hex, string Nome, bool SempreDetalhe)[] ModelosCarimbo =
    [
        ("Aprovado", "Aprovado", "#2E7D32", "Approved", false),
        ("Rejeitado", "Rejeitado", "#C62828", "NotApproved", false),
        ("Confidencial", "Confidencial", "#C62828", "Confidential", false),
        ("Rascunho", "Rascunho", "#546E7A", "Draft", false),
        ("Recebido (com data)", "Recebido", "#1565C0", "Received", true),
        ("Personalizado…", "", "", "Custom", false),
    ];

    public bool CarimboLivre => ModeloCarimbo == ModelosCarimbo.Length - 1;

    /// <summary>O carimbo escolhido, com a linha de data e autor quando pedida; null se o personalizado está sem texto.</summary>
    public StampDesign? CarimboAtual()
    {
        var m = ModelosCarimbo[ModeloCarimbo];
        string texto = CarimboLivre ? TextoCarimboLivre : m.Texto;
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var cor = CarimboLivre ? AnnotationColor.FromHex(CorComentarioHex) : AnnotationColor.FromHex(m.Hex);
        string? detalhe = null;
        if (m.SempreDetalhe || CarimboComDetalhe)
        {
            string data = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            detalhe = Autor.Length > 0 ? $"{Autor} · {data}" : data;
        }
        return new StampDesign(texto, cor, detalhe, m.Nome);
    }

    public AnnotationStyle Estilo => new(Cor, Espessura);
}
