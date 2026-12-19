using PDFStudio.Core;
using PDFStudio.Mobile.Comentar;

namespace PDFStudio.Mobile.Editar;

// "Editar texto" (M14): o "Editar tudo" do programa do PC no toque. Toca-se num texto ou imagem da página (escolher um ponto),
// uma folha mostra o que foi achado e oferece Editar texto (mesma fonte, tamanho, cor e linha de base do original),
// Mover (até para outra página), Copiar/Colar, Separar linhas e Apagar. Várias coisas da mesma página podem ser juntadas.
internal sealed partial class SessaoEditar
{
    private readonly List<ContentBlock> _selecao = [];
    private int _paginaSel = -1;
    private readonly Dictionary<int, HashSet<long>> _separadas = [];
    private string? _separadasDoc;
    private (List<ContentBlock> Blocos, int Pagina, string Documento)? _copiado;

    private static long ChaveDaLinha(BlockLine l) => (long)Math.Round(l.Baseline * 2);

    /// <summary>Os blocos de texto e as imagens da página, lidos do arquivo de agora (com as linhas que a pessoa separou).</summary>
    private async Task<List<ContentBlock>> BlocosDaPagina(int pagina)
    {
        string arquivo = _host.CurrentFile;
        if (_separadasDoc != _host.OriginalPath) { _separadas.Clear(); _separadasDoc = _host.OriginalPath; }
        var separar = _separadas.TryGetValue(pagina, out var s) ? s.ToHashSet() : [];
        return await Task.Run(() => PdfContentBlocks.Detect(arquivo, pagina)
            .SelectMany(b => b.Lines.Any(l => separar.Contains(ChaveDaLinha(l))) ? PdfContentBlocks.SplitLines(b) : [b])
            .ToList());
    }

    private static ContentBlock? BlocoEm(List<ContentBlock> blocos, PointF p)
    {
        static bool Dentro(ContentBlock b, double x, double y, double folga) =>
            x >= b.X - folga && x <= b.Right + folga && y >= b.Y - folga && y <= b.Bottom + folga;
        foreach (double folga in new[] { 0.0, 10.0 }) // o dedo é grosso: se não acertou em cheio, aceita um pouco de folga
        {
            var achado = blocos.Where(b => Dentro(b, p.X, p.Y, folga))
                .OrderBy(b => b.Kind == BlockKind.Text ? 0 : 1).ThenBy(b => b.Width * b.Height).FirstOrDefault();
            if (achado is not null) return achado;
        }
        return null;
    }

    private static bool Mesmo(ContentBlock a, ContentBlock b) =>
        a.Kind == b.Kind && Math.Abs(a.X - b.X) < 0.6 && Math.Abs(a.Y - b.Y) < 0.6 && Math.Abs(a.Width - b.Width) < 0.6 && Math.Abs(a.Height - b.Height) < 0.6;

    private static string Nome(ContentBlock b) => b.Kind == BlockKind.Image ? "imagem" : "texto";

    private static string Descrever(ContentBlock b)
    {
        static string Cm(double pt) => (pt / 72 * 2.54).ToString("0.0");
        if (b.Kind == BlockKind.Image) return $"Imagem · {Cm(b.Width)} × {Cm(b.Height)} cm";
        var estilo = new List<string> { $"{b.FontFamily} {b.FontSize:0.#} pt" };
        if (b.Bold) estilo.Add("negrito");
        if (b.Italic) estilo.Add("itálico");
        string primeira = b.Lines[0].Text;
        if (primeira.Length > 40 || b.Lines.Count > 1) primeira = primeira[..Math.Min(40, primeira.Length)] + "…";
        return $"Texto · {string.Join(", ", estilo)} · {Pecas.Plural(b.Lines.Count, "linha", "linhas")}: “{primeira}”";
    }

    // ------------------------------------------------------------------ escolher

    // ------------------------------------------------------------------ contornos dos blocos (as guias do PC)

    private readonly Dictionary<int, List<ContentBlock>> _contornos = [];
    private readonly HashSet<int> _lendoContornos = [];
    private string? _contornosDe;

    /// <summary>Enquanto "Editar texto" está em uso, a camada de cada página mostra o contorno de cada texto e imagem.</summary>
    private void LigarContornos()
    {
        _host.Comentarios.Contornos = ContornosDa;
        _host.Comentarios.Redesenhar();
    }

    private void DesligarContornos()
    {
        if (_host.Comentarios.Contornos is null) return;
        _host.Comentarios.Contornos = null;
        _contornos.Clear();
        _host.Comentarios.Redesenhar();
    }

    /// <summary>O documento ou as linhas separadas mudaram: lê de novo.</summary>
    private void RenovarContornos()
    {
        _contornos.Clear();
        _host.Comentarios.Redesenhar();
    }

    private IEnumerable<(RectF, bool)>? ContornosDa(int pagina)
    {
        if (_contornosDe != _host.CurrentFile) { _contornos.Clear(); _contornosDe = _host.CurrentFile; }
        if (_contornos.TryGetValue(pagina, out var blocos))
            return blocos.Select(b => (new RectF((float)b.X, (float)b.Y, (float)b.Width, (float)b.Height),
                                       pagina == _paginaSel && _selecao.Any(x => Mesmo(x, b))));
        if (_lendoContornos.Add(pagina)) _ = LerContornosAsync(pagina, _contornosDe);
        return null;
    }

    private async Task LerContornosAsync(int pagina, string? arquivo)
    {
        try
        {
            var blocos = await BlocosDaPagina(pagina);
            if (arquivo == _host.CurrentFile) { _contornos[pagina] = blocos; _host.Comentarios.Redesenhar(pagina); }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"PDFStudio: contornos da página {pagina + 1}: {ex.Message}"); }
        finally { _lendoContornos.Remove(pagina); }
    }

    public async Task EditarBlocosAsync()
    {
        LigarContornos();
        var e = await EscolherPonto("Toque no texto ou na imagem que quer mudar.");
        if (e is { } escolha) await SelecionarEm(escolha, juntar: false);
    }

    private async Task SelecionarEm(EscolhaNaPagina escolha, bool juntar)
    {
        var blocos = await BlocosDaPagina(escolha.Pagina);
        var alvo = BlocoEm(blocos, escolha.Ponto);
        if (alvo is null)
        {
            if (!juntar) _selecao.Clear();
            MostrarNadaAqui(escolha, blocos);
            return;
        }
        if (!juntar || _paginaSel != escolha.Pagina) _selecao.Clear();
        _paginaSel = escolha.Pagina;
        int ja = _selecao.FindIndex(b => Mesmo(b, alvo));
        if (ja >= 0 && juntar) _selecao.RemoveAt(ja); else if (ja < 0) _selecao.Add(alvo);
        if (_selecao.Count == 0) { await EditarBlocosAsync(); return; }
        await MostrarSelecaoAsync();
    }

    private void MostrarNadaAqui(EscolhaNaPagina escolha, List<ContentBlock> blocos)
    {
        var pilha = new VerticalStackLayout { Spacing = 4 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Não achei texto aqui"));
        pilha.Add(Pecas.Legenda(blocos.Count == 0
            ? "Esta página não tem texto nem imagem que dê para editar (pode ser uma página escaneada)."
            : "Toque em cima das letras ou da imagem. Texto girado não aparece aqui."));
        if (_copiado is not null) pilha.Add(Pecas.Linha("copiar", "Colar aqui", () => ColarEmAsync(escolha), detalhe: DescreverCopia()));
        pilha.Add(Pecas.Linha("editar_texto", "Tentar de novo", async () => { Fechar(); await EditarBlocosAsync(); }));
        if (blocos.Count > 0)
            pilha.Add(Pecas.Linha("camadas", "Escolher tudo da página", async () => { _selecao.Clear(); _selecao.AddRange(blocos); _paginaSel = escolha.Pagina; await MostrarSelecaoAsync(); }));
        pilha.Add(Pecas.BotaoSecundario("Fechar", Fechar));
        _host.ShowSheet(pilha, null);
    }

    private string DescreverCopia() => _copiado is { } c ? (c.Blocos.Count == 1 ? $"1 item copiado da página {c.Pagina + 1}" : $"{c.Blocos.Count} itens copiados da página {c.Pagina + 1}") : "";

    // ------------------------------------------------------------------ o que foi escolhido

    private async Task<FontChoice?> FonteDe(ContentBlock b) =>
        b.Kind == BlockKind.Text && b.FontFamily.Length > 0 ? await Task.Run(() => FontLibrary.Resolve(b.FontFamily)) : null;

    private async Task MostrarSelecaoAsync()
    {
        _host.Comentarios.Redesenhar();
        var itens = _selecao.ToList();
        int pagina = _paginaSel;
        bool um = itens.Count == 1;
        var bloco = itens[0];
        var fonte = um ? await FonteDe(bloco) : null;

        var pilha = new VerticalStackLayout { Spacing = 2 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo(um ? (bloco.Kind == BlockKind.Image ? "Imagem escolhida" : "Texto escolhido") : $"{itens.Count} itens escolhidos"));
        pilha.Add(Pecas.Legenda(um ? $"Página {pagina + 1} · {Descrever(bloco)}" : $"Página {pagina + 1} · {itens.Count(i => i.Kind == BlockKind.Text)} de texto, {itens.Count(i => i.Kind == BlockKind.Image)} imagem(ns)"));
        if (fonte is { Source: not PDFStudio.Core.FontSource.Original } f)
        {
            var aviso = Pecas.Corpo($"Esta fonte (“{f.Original}”) não está no app; o texto novo vai sair em {f.Use}.", "Alerta");
            pilha.Add(aviso);
            if (f.CanTryDownload && !FontesDoDocumento.SabidamenteNaoExiste(f.Original))
                pilha.Add(Pecas.BotaoSecundario($"Baixar “{f.Original}”", () => _ = BaixarEVoltarAsync(f.Original, MostrarSelecaoAsync)));
        }
        if (um && bloco.Kind == BlockKind.Text)
        {
            pilha.Add(Pecas.Linha("editar_texto", "Editar texto", () => EditarTextoAsync(bloco, pagina)));
            if (bloco.Lines.Count > 1) pilha.Add(Pecas.Linha("dividir", "Separar linhas", () => SepararLinhasAsync(bloco, pagina), detalhe: "Cada linha vira um item para mover ou apagar sozinha"));
        }
        pilha.Add(Pecas.Linha("seta_dir", "Mover", () => ArrastarAsync(itens, pagina), detalhe: "Arraste com o dedo para o lugar novo"));
        pilha.Add(Pecas.Linha("seta_dir", "Mover para outra página", () => MoverAsync(itens, pagina), detalhe: "Toque no novo lugar, em qualquer página"));
        pilha.Add(Pecas.Linha("copiar", "Copiar", () => CopiarAsync(itens, pagina)));
        if (_copiado is not null) pilha.Add(Pecas.Linha("novo", "Colar", () => ColarEmAsync(null), detalhe: DescreverCopia()));
        pilha.Add(Pecas.Linha("lixo", "Apagar", () => ApagarAsync(itens, pagina), perigo: true));
        pilha.Add(Pecas.Linha("novo", "Escolher mais um", async () => { Fechar(); var e = await EscolherPonto("Toque em outro item desta página para juntar (tocar de novo num escolhido tira)."); if (e is { } x) await SelecionarEm(x, juntar: true); else await MostrarSelecaoAsync(); }));
        pilha.Add(Pecas.Linha("camadas", "Escolher tudo da página", async () => { var todos = await BlocosDaPagina(pagina); _selecao.Clear(); _selecao.AddRange(todos); await MostrarSelecaoAsync(); }));
        pilha.Add(Pecas.BotaoSecundario("Fechar", Fechar));
        _host.ShowSheet(pilha, null);
    }

    private async Task BaixarEVoltarAsync(string familia, Func<Task> voltar)
    {
        _host.ShowMessage($"Procurando “{familia}” no Google Fontes…");
        var r = await FontesDoDocumento.BaixarAsync(familia);
        EsquecerFamilias();
        _host.ShowMessage(FontesDoDocumento.Mensagem(familia, r));
        await voltar();
    }

    // ------------------------------------------------------------------ editar o texto (igual ao PC: mesma fonte, tamanho, cor, estilo)

    private async Task EditarTextoAsync(ContentBlock bloco, int pagina)
    {
        var familias = await FamiliasAsync();
        var escolha = await Task.Run(() => FontLibrary.Resolve(bloco.FontFamily));
        string fonteInicial = familias.FirstOrDefault(f => f.Equals(escolha.Use, StringComparison.OrdinalIgnoreCase)) ?? escolha.Use;
        string corInicial = bloco.Color.ToHex();
        double tamanhoInicial = bloco.FontSize > 0 ? bloco.FontSize : 12;
        double tamanho = tamanhoInicial; string cor = corInicial; bool negrito = bloco.Bold, italico = bloco.Italic;

        // AcceptsReturn: o Editor aceita várias linhas; o texto inicial é o do bloco, linha por linha.
        var campo = Pecas.CampoLongo(bloco.Text, "Texto vazio apaga este texto", "Texto do bloco", 150);
        var erro = Pecas.Erro();
        var fonte = Pecas.Escolha("Fonte", familias.Contains(fonteInicial) ? familias : familias.Prepend(fonteInicial), fonteInicial);
        var tam = Pecas.Campo(tamanho.ToString("0.#"), "Tamanho", "Tamanho da letra em pontos", Keyboard.Numeric);
        tam.WidthRequest = 90; tam.HorizontalOptions = LayoutOptions.Start;
        tam.TextChanged += (_, ev) =>
        {
            if (double.TryParse(ev.NewTextValue?.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) && v is >= 2 and <= 400) tamanho = v;
        };

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Editar texto"));
        string original = $"Original: {bloco.FontFamily} {bloco.FontSize:0.#} pt" + (bloco.Bold ? ", negrito" : "") + (bloco.Italic ? ", itálico" : "");
        pilha.Add(Pecas.Legenda(escolha.Source == PDFStudio.Core.FontSource.Original ? original + ". Só muda se você mudar aqui." : original));
        if (escolha.Source != PDFStudio.Core.FontSource.Original)
        {
            pilha.Add(Pecas.Corpo($"Esta fonte não está no app; o texto vai sair em {escolha.Use}.", "Alerta"));
            if (escolha.CanTryDownload && !FontesDoDocumento.SabidamenteNaoExiste(escolha.Original))
                pilha.Add(Pecas.BotaoSecundario($"Baixar “{escolha.Original}” e usar a fonte certa", () => _ = BaixarEVoltarAsync(escolha.Original, () => EditarTextoAsync(bloco, pagina))));
        }
        pilha.Add(campo);
        pilha.Add(Pecas.Legenda("Fonte"));
        pilha.Add(fonte);
        pilha.Add(Pecas.Legenda("Tamanho da letra (pontos)"));
        pilha.Add(tam);
        pilha.Add(Pecas.Legenda("Cor"));
        var cores = new List<(string, string)> { ("Cor original", corInicial) };
        cores.AddRange(CoresDeTexto.Where(c => !c.Hex.Equals(corInicial, StringComparison.OrdinalIgnoreCase)));
        pilha.Add(PecasSeletor.SeletorDeCor(cores, cor, h => cor = h));
        var estilos = new HorizontalStackLayout { Spacing = 8 };
        estilos.Add(PecasSeletor.Alternar("Negrito", negrito, v => negrito = v));
        estilos.Add(PecasSeletor.Alternar("Itálico", italico, v => italico = v));
        pilha.Add(estilos);
        pilha.Add(erro);
        pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", async () => await MostrarSelecaoAsync()), Pecas.BotaoPrimario("Aplicar", async () =>
        {
            string texto = (campo.Text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            bool mudouFonte = !string.Equals(fonte.SelectedItem as string, fonteInicial, StringComparison.OrdinalIgnoreCase);
            bool mudouEstilo = mudouFonte || Math.Abs(tamanho - tamanhoInicial) > 0.01 || !cor.Equals(corInicial, StringComparison.OrdinalIgnoreCase) || negrito != bloco.Bold || italico != bloco.Italic;
            if (texto == bloco.Text && !mudouEstilo) { Fechar(); _host.ShowMessage("Nada mudou."); return; }
            if (mudouFonte && fonte.SelectedItem is string nomeFonte && !await Task.Run(() => PdfPageContent.CanUseFont(nomeFonte)))
            { erro.Text = $"A fonte \"{nomeFonte}\" não pode ser gravada no PDF. Escolha outra."; erro.IsVisible = true; return; }
            Fechar();
            // Só o que a pessoa mudou sai diferente do original: fontFamily null = a mesma fonte do PDF (ou a gêmea/baixada).
            var alvo = mudouEstilo ? bloco with { FontSize = tamanho, Color = AnnotationColor.FromHex(cor), Bold = negrito, Italic = italico } : bloco;
            string? familia = mudouFonte ? fonte.SelectedItem as string : null;
            TextEditResult? resultado = null;
            if (!await Aplicar((i, o) => resultado = PdfTextEditor.Replace(i, pagina, alvo, texto, o, familia), "Editar texto")) { await MostrarSelecaoAsync(); return; }
            var notas = new List<string>();
            if (resultado is { } r && !r.FontUsed.Equals(bloco.FontFamily, StringComparison.OrdinalIgnoreCase)) notas.Add($"Original: {bloco.FontFamily} → usando: {r.FontUsed}.");
            if (resultado?.Covered == true) notas.Add("Parte do texto antigo não pôde ser apagada e foi coberta com branco.");
            notas.Add("Use Desfazer para voltar.");
            _host.ShowMessage((texto.Trim().Length == 0 ? "Texto removido. " : "Texto alterado. ") + string.Join(" ", notas));
            await ReselecionarAsync(pagina, [alvo with { Lines = bloco.Lines }], 0, 0);
        })));
        _host.ShowSheet(pilha, null);
    }

    // ------------------------------------------------------------------ mover, copiar, colar, apagar, separar

    private async Task ReselecionarAsync(int pagina, IEnumerable<ContentBlock> esperados, double dx, double dy)
    {
        var agora = await BlocosDaPagina(pagina);
        _selecao.Clear();
        _paginaSel = pagina;
        foreach (var e in esperados)
        {
            var par = agora.Where(b => b.Kind == e.Kind && Math.Abs(b.X - (e.X + dx)) < 3 && Math.Abs(b.Y - (e.Y + dy)) < 3).OrderBy(b => Math.Abs(b.X - (e.X + dx)) + Math.Abs(b.Y - (e.Y + dy))).FirstOrDefault();
            if (par is not null && !_selecao.Any(b => Mesmo(b, par))) _selecao.Add(par);
        }
        if (_selecao.Count > 0) await MostrarSelecaoAsync(); else Fechar();
    }

    private static (double Esq, double Topo, double Larg, double Alt) Caixa(IReadOnlyList<ContentBlock> b)
    {
        double e = b.Min(x => x.X), t = b.Min(x => x.Y);
        return (e, t, b.Max(x => x.Right) - e, b.Max(x => x.Bottom) - t);
    }

    /// <summary>Mover arrastando: a área dos itens acompanha o dedo; ao soltar, grava (mesma página).</summary>
    private async Task ArrastarAsync(List<ContentBlock> itens, int pagina)
    {
        _host.ShowSheet(null);
        var (esq, topo, larg, alt) = Caixa(itens);
        var origem = new RectF((float)esq, (float)topo, (float)larg, (float)alt);
        var r = await _host.Comentarios.EscolherArrastoAsync("Arraste o item para o lugar novo e solte.", pagina, origem);
        if (Ativo) _host.BackHandler = AoVoltar;
        if (r is not { } destino) { await MostrarSelecaoAsync(); return; }
        double dx = destino.Area.X - esq, dy = destino.Area.Y - topo;
        bool um = itens.Count == 1;
        bool ok = await Aplicar((i, o) => PdfTextEditor.Move(i, pagina, itens, dx, dy, o), um ? $"Mover {Nome(itens[0])}" : "Mover itens");
        if (!ok) { await MostrarSelecaoAsync(); return; }
        _host.ShowMessage((um ? $"{char.ToUpper(Nome(itens[0])[0])}{Nome(itens[0])[1..]} movido" : $"{itens.Count} itens movidos") + ". A formatação continua a mesma.");
        await ReselecionarAsync(pagina, itens, dx, dy);
    }

    private async Task MoverAsync(List<ContentBlock> itens, int pagina)
    {
        var e = await EscolherPonto("Toque onde o canto de cima, à esquerda, deve ficar. Pode ser em outra página.");
        if (e is not { } destino) { await MostrarSelecaoAsync(); return; }
        var (esq, topo, larg, alt) = Caixa(itens);
        var pag = _host.PageSize(destino.Pagina);
        double dx = Math.Clamp(destino.Ponto.X, 0, Math.Max(0, pag.Width - larg)) - esq;
        double dy = Math.Clamp(destino.Ponto.Y, 0, Math.Max(0, pag.Height - alt)) - topo;
        int para = destino.Pagina;
        bool outra = para != pagina;
        if (!outra && Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5) { await MostrarSelecaoAsync(); return; }
        bool um = itens.Count == 1;
        string nome = um ? $"Mover {Nome(itens[0])}" : "Mover itens";
        bool ok = await Aplicar((i, o) => { if (outra) PdfTextEditor.MoveToPage(i, pagina, itens, para, dx, dy, o); else PdfTextEditor.Move(i, pagina, itens, dx, dy, o); }, nome);
        if (!ok) { await MostrarSelecaoAsync(); return; }
        _host.ShowMessage((um ? $"{char.ToUpper(Nome(itens[0])[0])}{Nome(itens[0])[1..]} movido" : $"{itens.Count} itens movidos") + (outra ? $" para a página {para + 1}" : "") + ". A formatação continua a mesma. Use Desfazer para voltar.");
        if (outra) await _host.GoToPageAsync(para);
        await ReselecionarAsync(para, itens, dx, dy);
    }

    private async Task CopiarAsync(List<ContentBlock> itens, int pagina)
    {
        _copiado = (itens.ToList(), pagina, _host.OriginalPath);
        string texto = string.Join("\n\n", itens.Where(b => b.Kind == BlockKind.Text).Select(b => b.Text));
        if (texto.Length > 0) { try { await Clipboard.Default.SetTextAsync(texto); } catch (Exception) { /* área de transferência ocupada: colar no PDF continua valendo */ } }
        _host.ShowMessage(itens.Count == 1 ? "Copiado. Para colar, escolha “Colar” (aqui ou em qualquer página)." : $"{itens.Count} itens copiados. Para colar, escolha “Colar”.");
        await MostrarSelecaoAsync();
    }

    private async Task ColarEmAsync(EscolhaNaPagina? onde)
    {
        if (_copiado is not { } clip) return;
        if (!string.Equals(clip.Documento, _host.OriginalPath, StringComparison.OrdinalIgnoreCase)) { _host.ShowMessage("O que foi copiado é de outro arquivo. Por enquanto dá para colar só no mesmo PDF."); return; }
        var escolha = onde ?? await EscolherPonto("Toque onde o canto de cima, à esquerda, da cópia deve ficar.");
        if (escolha is not { } alvo) { await MostrarSelecaoOuNada(); return; }
        var (esq, topo, larg, alt) = Caixa(clip.Blocos);
        var pag = _host.PageSize(alvo.Pagina);
        double dx = Math.Clamp(alvo.Ponto.X, 0, Math.Max(0, pag.Width - larg)) - esq;
        double dy = Math.Clamp(alvo.Ponto.Y, 0, Math.Max(0, pag.Height - alt)) - topo;
        int de = clip.Pagina, para = alvo.Pagina;
        var blocos = clip.Blocos;
        Fechar();
        if (!await Aplicar((i, o) => PdfTextEditor.CopyToPage(i, de, blocos, para, dx, dy, o), blocos.Count == 1 ? $"Colar {Nome(blocos[0])}" : "Colar itens")) return;
        _host.ShowMessage($"Colado na página {para + 1}, com a mesma formatação. Use Desfazer para voltar.");
        await ReselecionarAsync(para, blocos, dx, dy);
    }

    private async Task MostrarSelecaoOuNada() { if (_selecao.Count > 0) await MostrarSelecaoAsync(); else Fechar(); }

    private async Task ApagarAsync(List<ContentBlock> itens, int pagina)
    {
        Fechar();
        bool um = itens.Count == 1;
        TextEditResult? resultado = null;
        if (!await Aplicar((i, o) => resultado = PdfTextEditor.Delete(i, pagina, itens, o), um ? $"Apagar {Nome(itens[0])}" : "Apagar itens")) { await MostrarSelecaoAsync(); return; }
        _selecao.Clear();
        _host.ShowMessage((um ? "Apagado. " : $"{itens.Count} itens apagados. ") + (resultado?.Covered == true ? "Parte do texto não pôde ser apagada e foi coberta com branco. " : "") + "Use Desfazer para voltar.");
    }

    private async Task SepararLinhasAsync(ContentBlock bloco, int pagina)
    {
        if (!_separadas.TryGetValue(pagina, out var set)) _separadas[pagina] = set = [];
        foreach (var l in bloco.Lines) set.Add(ChaveDaLinha(l));
        _selecao.Clear();
        RenovarContornos();
        Fechar();
        _host.ShowMessage($"{bloco.Lines.Count} linhas separadas. Agora cada uma é um item.");
        await EditarBlocosAsync();
    }
}
