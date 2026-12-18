using PDFStudio.Core;

namespace PDFStudio.Mobile.Editar;

// "Mais": marca d'água, cabeçalho e rodapé (com numeração), fundo, anexos e fontes do documento.
internal sealed partial class SessaoEditar
{
    public Task MostrarMais()
    {
        var pilha = new VerticalStackLayout { Spacing = 2 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Mais ferramentas"));
        pilha.Add(Pecas.Linha("gota", "Marca d'água", MarcaDAguaAsync, detalhe: "Texto na diagonal por cima ou por baixo da página"));
        pilha.Add(Pecas.Linha("cabecalho", "Cabeçalho e rodapé", CabecalhoRodapeAsync, detalhe: "Também numera as páginas"));
        pilha.Add(Pecas.Linha("camadas", "Fundo", FundoAsync, detalhe: "Uma cor ou uma imagem atrás do conteúdo"));
        pilha.Add(Pecas.Linha("anexo", "Anexos", MostrarAnexosAsync, detalhe: "Arquivos guardados dentro do PDF"));
        pilha.Add(Pecas.Linha("fonte", "Fontes do documento", () => { FontesDoDocumento.Mostrar(_host); return Task.CompletedTask; }, detalhe: "Quais fontes o PDF usa e quais o app tem"));
        pilha.Add(Pecas.BotaoSecundario("Fechar", Fechar));
        _host.ShowSheet(pilha, null);
        return Task.CompletedTask;
    }

    // ------------------------------------------------------------------ peças das folhas

    /// <summary>Confere o intervalo digitado (vazio = todas). Devolve a mensagem de erro, ou null se serve.</summary>
    private string? ConferirIntervalo(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        try { PageRanges.Parse(texto, _host.PageCount); return null; }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { return ex.Message; }
    }

    private Entry CampoIntervalo() => Pecas.Campo("", $"Todas as páginas (ou ex.: 1-3, 5; o documento tem {_host.PageCount})", "Em quais páginas", Keyboard.Text);

    private static (string Nome, string Hex)[] Cores => CoresDeTexto;

    private async Task<(int Marca, int Cab, int Fundo)> ContarAsync()
    {
        string f = _host.CurrentFile;
        return await Task.Run(() =>
        {
            try { return (PdfWatermark.Count(f), PdfHeaderFooter.Count(f), PdfBackground.Count(f)); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return (0, 0, 0); }
        });
    }

    // ------------------------------------------------------------------ marca d'água

    private async Task MarcaDAguaAsync()
    {
        var familias = await FamiliasAsync();
        int existentes = (await ContarAsync()).Marca;
        string fonteInicial = familias.Contains("Liberation Sans") ? "Liberation Sans" : familias[0];
        string cor = "#E53935"; double opac = 0.3; double? angulo = null; double tamanho = 0; bool negrito = true; var camada = WatermarkLayer.Front;

        var texto = Pecas.Campo("CONFIDENCIAL", "Texto da marca d'água", "Texto da marca d'água");
        var fonte = Pecas.Escolha("Fonte", familias, fonteInicial);
        var (linhaNegrito, chave) = Pecas.LinhaChave("Negrito", true);
        chave.Toggled += (_, e) => negrito = e.Value;
        var paginas = CampoIntervalo();
        var erro = Pecas.Erro();

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Marca d'água"));
        if (existentes > 0) pilha.Add(Pecas.Legenda($"Este documento já tem marca d'água em {Pecas.Plural(existentes, "página", "páginas")}. Aplicar de novo troca a marca."));
        pilha.Add(texto);
        pilha.Add(Pecas.Legenda("Fonte"));
        pilha.Add(fonte);
        pilha.Add(linhaNegrito);
        pilha.Add(Pecas.Legenda("Cor"));
        pilha.Add(PecasSeletor.SeletorDeCor(Cores, cor, h => cor = h));
        pilha.Add(Pecas.Legenda("Força da marca"));
        pilha.Add(PecasSeletor.Seletor<double>([("10%", 0.1), ("20%", 0.2), ("30%", 0.3), ("50%", 0.5), ("70%", 0.7)], opac, v => opac = v));
        pilha.Add(Pecas.Legenda("Direção"));
        pilha.Add(PecasSeletor.Seletor<double>([("Diagonal", -999), ("Horizontal", 0), ("Vertical", 90)], -999, v => angulo = v < -900 ? null : v));
        pilha.Add(Pecas.Legenda("Tamanho da letra"));
        pilha.Add(PecasSeletor.Seletor<double>([("Automático", 0), ("36", 36), ("60", 60), ("90", 90), ("140", 140)], 0, v => tamanho = v));
        pilha.Add(Pecas.Legenda("Posição"));
        pilha.Add(PecasSeletor.Seletor<WatermarkLayer>([("Na frente do texto", WatermarkLayer.Front), ("Atrás do texto", WatermarkLayer.Behind)], camada, v => camada = v));
        pilha.Add(Pecas.Legenda("Em quais páginas"));
        pilha.Add(paginas);
        pilha.Add(erro);
        pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", Fechar), Pecas.BotaoPrimario("Aplicar", async () =>
        {
            if (string.IsNullOrWhiteSpace(texto.Text)) { erro.Text = "Digite o texto da marca d'água."; erro.IsVisible = true; return; }
            if (ConferirIntervalo(paginas.Text) is { } problema) { erro.Text = problema; erro.IsVisible = true; return; }
            string nomeFonte = fonte.SelectedItem as string ?? fonteInicial;
            if (!await Task.Run(() => PdfPageContent.CanUseFont(nomeFonte))) { erro.Text = $"A fonte \"{nomeFonte}\" não pode ser gravada no PDF. Escolha outra."; erro.IsVisible = true; return; }
            var opcoes = new WatermarkOptions(texto.Text!.Trim(), nomeFonte, AnnotationColor.FromHex(cor), opac, angulo, tamanho, negrito, camada);
            string? faixa = string.IsNullOrWhiteSpace(paginas.Text) ? null : paginas.Text;
            Fechar();
            int n = 0;
            if (await Aplicar((i, o) => n = PdfWatermark.Add(i, opcoes, faixa, o), "Marca d'água"))
                _host.ShowMessage($"Marca d'água em {Pecas.Plural(n, "página", "páginas")}. Use Desfazer para voltar.");
        })));
        if (existentes > 0)
            pilha.Add(Pecas.BotaoSecundario("Remover marca d'água", async () =>
            {
                if (ConferirIntervalo(paginas.Text) is { } problema) { erro.Text = problema; erro.IsVisible = true; return; }
                string? faixa = string.IsNullOrWhiteSpace(paginas.Text) ? null : paginas.Text;
                Fechar();
                int n = 0;
                if (await Aplicar((i, o) => n = PdfWatermark.Remove(i, faixa, o), "Remover marca d'água"))
                    _host.ShowMessage(n == 0 ? "Não havia marca d'água nessas páginas." : $"Marca d'água removida de {Pecas.Plural(n, "página", "páginas")}.");
            }, perigo: true));
        _host.ShowSheet(pilha, null);
    }

    // ------------------------------------------------------------------ cabeçalho e rodapé

    private async Task CabecalhoRodapeAsync()
    {
        var familias = await FamiliasAsync();
        int existentes = (await ContarAsync()).Cab;
        string fonteInicial = familias.Contains("Liberation Sans") ? "Liberation Sans" : familias[0];
        string cor = "#616161"; double tamanho = 10, margem = 28;

        Entry E(string rotulo) => Pecas.Campo("", rotulo, rotulo);
        var ce = E("Cabeçalho, esquerda"); var cc = E("Cabeçalho, centro"); var cd = E("Cabeçalho, direita");
        var re = E("Rodapé, esquerda"); var rc = E("Rodapé, centro"); var rd = E("Rodapé, direita");
        var fonte = Pecas.Escolha("Fonte", familias, fonteInicial);
        var inicio = Pecas.Campo("1", "Número da primeira página", "Número da primeira página", Keyboard.Numeric);
        var paginas = CampoIntervalo();
        var erro = Pecas.Erro();

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Cabeçalho e rodapé"));
        if (existentes > 0) pilha.Add(Pecas.Legenda($"Este documento já tem cabeçalho ou rodapé em {Pecas.Plural(existentes, "página", "páginas")}. Aplicar de novo troca o que existe."));
        pilha.Add(Pecas.Legenda("Use {n} para o número da página, {total} para o total de páginas e {data} para a data de hoje."));
        pilha.Add(Pecas.BotaoSecundario("Numerar páginas (“Página {n} de {total}” no rodapé)", () => { rc.Text = "Página {n} de {total}"; }));
        pilha.Add(Pecas.Legenda("Cabeçalho"));
        pilha.Add(ce); pilha.Add(cc); pilha.Add(cd);
        pilha.Add(Pecas.Legenda("Rodapé"));
        pilha.Add(re); pilha.Add(rc); pilha.Add(rd);
        pilha.Add(Pecas.Legenda("Fonte"));
        pilha.Add(fonte);
        pilha.Add(Pecas.Legenda("Tamanho da letra"));
        pilha.Add(PecasSeletor.Seletor<double>([("8", 8), ("10", 10), ("12", 12), ("14", 14)], tamanho, v => tamanho = v));
        pilha.Add(Pecas.Legenda("Cor"));
        pilha.Add(PecasSeletor.SeletorDeCor(Cores, cor, h => cor = h));
        pilha.Add(Pecas.Legenda("Distância da borda da página"));
        pilha.Add(PecasSeletor.Seletor<double>([("Pequena", 18), ("Média", 28), ("Grande", 42)], margem, v => margem = v));
        pilha.Add(Pecas.Legenda("A primeira página recebe o número"));
        pilha.Add(inicio);
        pilha.Add(Pecas.Legenda("Em quais páginas"));
        pilha.Add(paginas);
        pilha.Add(erro);
        pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", Fechar), Pecas.BotaoPrimario("Aplicar", async () =>
        {
            if (!int.TryParse((inicio.Text ?? "").Trim(), out int primeiro) || primeiro < 0 || primeiro > 100000) { erro.Text = "Digite o número da primeira página (por exemplo 1)."; erro.IsVisible = true; return; }
            if (ConferirIntervalo(paginas.Text) is { } problema) { erro.Text = problema; erro.IsVisible = true; return; }
            string nomeFonte = fonte.SelectedItem as string ?? fonteInicial;
            if (!await Task.Run(() => PdfPageContent.CanUseFont(nomeFonte))) { erro.Text = $"A fonte \"{nomeFonte}\" não pode ser gravada no PDF. Escolha outra."; erro.IsVisible = true; return; }
            var opcoes = new HeaderFooterOptions(ce.Text ?? "", cc.Text ?? "", cd.Text ?? "", re.Text ?? "", rc.Text ?? "", rd.Text ?? "",
                nomeFonte, tamanho, AnnotationColor.FromHex(cor), margem, primeiro);
            if (!opcoes.HasHeader && !opcoes.HasFooter) { erro.Text = "Escreva ao menos um texto de cabeçalho ou rodapé."; erro.IsVisible = true; return; }
            string? faixa = string.IsNullOrWhiteSpace(paginas.Text) ? null : paginas.Text;
            Fechar();
            int n = 0;
            if (await Aplicar((i, o) => n = PdfHeaderFooter.Add(i, opcoes, faixa, o), "Cabeçalho e rodapé"))
                _host.ShowMessage($"Cabeçalho e rodapé em {Pecas.Plural(n, "página", "páginas")}. Use Desfazer para voltar.");
        })));
        if (existentes > 0)
            pilha.Add(Pecas.BotaoSecundario("Remover cabeçalho e rodapé", async () =>
            {
                if (ConferirIntervalo(paginas.Text) is { } problema) { erro.Text = problema; erro.IsVisible = true; return; }
                string? faixa = string.IsNullOrWhiteSpace(paginas.Text) ? null : paginas.Text;
                Fechar();
                int n = 0;
                if (await Aplicar((i, o) => n = PdfHeaderFooter.Remove(i, faixa, o), "Remover cabeçalho e rodapé"))
                    _host.ShowMessage(n == 0 ? "Não havia cabeçalho nem rodapé nessas páginas." : $"Removido de {Pecas.Plural(n, "página", "páginas")}.");
            }, perigo: true));
        _host.ShowSheet(pilha, null);
    }

    // ------------------------------------------------------------------ fundo

    private async Task FundoAsync()
    {
        int existentes = (await ContarAsync()).Fundo;
        string cor = "#FDD835"; double opac = 0.4; var ajuste = BackgroundFit.Cover; bool imagem = false; string? arquivo = null;

        var nomeImagem = Pecas.Legenda("Nenhuma imagem escolhida");
        var cores = new ContentView();
        var imagemBloco = new VerticalStackLayout { Spacing = 8, IsVisible = false };
        var escolher = Pecas.BotaoSecundario("Escolher imagem da galeria", async () =>
        {
            string? f = await ImagemDaGaleriaAsync();
            if (f is null) return;
            arquivo = f;
            nomeImagem.Text = "Imagem escolhida";
        });
        imagemBloco.Add(escolher); imagemBloco.Add(nomeImagem);
        imagemBloco.Add(Pecas.Legenda("Como a imagem ocupa a página"));
        imagemBloco.Add(PecasSeletor.Seletor<BackgroundFit>([("Cobrir", BackgroundFit.Cover), ("Caber inteira", BackgroundFit.Fit), ("Esticar", BackgroundFit.Stretch)], ajuste, v => ajuste = v));
        var corBloco = new VerticalStackLayout { Spacing = 8 };
        corBloco.Add(Pecas.Legenda("Cor"));
        corBloco.Add(PecasSeletor.SeletorDeCor([("Amarelo claro", "#FFF59D"), ("Verde claro", "#C8E6C9"), ("Azul claro", "#BBDEFB"), ("Rosa claro", "#F8BBD0"), ("Cinza claro", "#E0E0E0"), ("Amarelo", "#FDD835"), ("Azul", "#1E88E5"), ("Preto", "#000000")], cor, h => cor = h));
        var paginas = CampoIntervalo();
        var erro = Pecas.Erro();

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Fundo da página"));
        if (existentes > 0) pilha.Add(Pecas.Legenda($"Este documento já tem fundo em {Pecas.Plural(existentes, "página", "páginas")}. Aplicar de novo troca o fundo."));
        pilha.Add(PecasSeletor.Seletor<bool>([("Uma cor", false), ("Uma imagem", true)], false, v => { imagem = v; imagemBloco.IsVisible = v; corBloco.IsVisible = !v; }));
        pilha.Add(corBloco);
        pilha.Add(imagemBloco);
        pilha.Add(Pecas.Legenda("Intensidade"));
        pilha.Add(PecasSeletor.Seletor<double>([("20%", 0.2), ("40%", 0.4), ("60%", 0.6), ("80%", 0.8), ("100%", 1)], opac, v => opac = v));
        pilha.Add(Pecas.Legenda("Em quais páginas"));
        pilha.Add(paginas);
        pilha.Add(Pecas.Legenda("PDFs que pintam a página inteira de branco escondem o fundo."));
        pilha.Add(erro);
        pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", Fechar), Pecas.BotaoPrimario("Aplicar", async () =>
        {
            if (imagem && arquivo is null) { erro.Text = "Escolha uma imagem da galeria."; erro.IsVisible = true; return; }
            if (ConferirIntervalo(paginas.Text) is { } problema) { erro.Text = problema; erro.IsVisible = true; return; }
            var opcoes = new BackgroundOptions(AnnotationColor.FromHex(cor), imagem ? arquivo : null, opac, ajuste);
            string? faixa = string.IsNullOrWhiteSpace(paginas.Text) ? null : paginas.Text;
            Fechar();
            int n = 0;
            if (await Aplicar((i, o) => n = PdfBackground.Add(i, opcoes, faixa, o), "Fundo"))
                _host.ShowMessage($"Fundo em {Pecas.Plural(n, "página", "páginas")}. Use Desfazer para voltar.");
        })));
        if (existentes > 0)
            pilha.Add(Pecas.BotaoSecundario("Remover fundo", async () =>
            {
                if (ConferirIntervalo(paginas.Text) is { } problema) { erro.Text = problema; erro.IsVisible = true; return; }
                string? faixa = string.IsNullOrWhiteSpace(paginas.Text) ? null : paginas.Text;
                Fechar();
                int n = 0;
                if (await Aplicar((i, o) => n = PdfBackground.Remove(i, faixa, o), "Remover fundo"))
                    _host.ShowMessage(n == 0 ? "Não havia fundo nessas páginas." : $"Fundo removido de {Pecas.Plural(n, "página", "páginas")}.");
            }, perigo: true));
        _host.ShowSheet(pilha, null);
    }
}
