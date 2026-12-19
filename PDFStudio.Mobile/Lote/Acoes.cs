using System.Globalization;
using PDFStudio.Core;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Organizar;
using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Lote;

/// <summary>O que o Lote devolveu: o resultado de cada arquivo e, quando há, uma frase sobre o conjunto.</summary>
internal sealed record ResultadoLote(List<BatchItemResult> Itens, string? Resumo = null);

/// <summary>Roda a ação nos arquivos, gravando na <paramref name="pasta"/> (uma pasta de trabalho só desta rodada).</summary>
internal delegate Task<ResultadoLote> Rodar(IReadOnlyList<string> entradas, string pasta, string sufixo, IProgress<BatchProgress> progresso, CancellationToken cancelar);

/// <summary>As opções de uma ação: a tela delas, a conferência do que a pessoa digitou e como rodar.</summary>
internal sealed record Opcoes(View Visual, Func<string?> Validar, Func<Rodar> Criar);

/// <summary>Uma ação do Lote. <paramref name="Sufixo"/> null = a ação não usa "acrescentar ao nome" (cria os nomes sozinha).</summary>
internal sealed record AcaoLote(string Id, string Titulo, string Detalhe, string Botao, string Andamento, string? Sufixo, string Extensao,
    string Mime, bool Imagens, int Minimo, Func<IReadOnlyList<Entrada>, Opcoes> Montar);

/// <summary>
/// As ações do Lote (como o BatchPage do programa do PC), com as opções montadas em código no visual do app.
/// Fora, de propósito: Imprimir (depende do Windows), Reconhecer texto/OCR (chega numa próxima versão) e Fundo
/// (cor ou imagem atrás das páginas: cabe melhor na tela Editar de cada documento).
/// </summary>
internal static class Acoes
{
    public const string MimePdf = "application/pdf";
    public const string MimeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static readonly IReadOnlyList<AcaoLote> Todas =
    [
        new("comprimir", "Comprimir", "Arquivos menores, com as fotos reduzidas.", "Comprimir", "Comprimindo…", "-comprimido", ".pdf", MimePdf, false, 1, Comprimir),
        new("juntar", "Juntar num só", "Todos os PDFs da lista, na ordem em que estão.", "Juntar", "Juntando…", null, ".pdf", MimePdf, false, 2, Juntar),
        new("dividir", "Dividir", "Cada PDF em partes: a cada N páginas ou por intervalos.", "Dividir", "Dividindo…", null, ".pdf", MimePdf, false, 1, Dividir),
        new("girar", "Girar páginas", "Todas as páginas, à direita, à esquerda ou meia-volta.", "Girar", "Girando…", "-girado", ".pdf", MimePdf, false, 1, Girar),
        new("recortar", "Recortar margens", "As mesmas margens cortadas (ou os recortes desfeitos) em todos.", "Aplicar", "Recortando…", "-recortado", ".pdf", MimePdf, false, 1, Recortar),
        new("brancas", "Tirar páginas em branco", "Tira as páginas vazias (ex.: verso de escaneados).", "Tirar páginas", "Procurando páginas em branco…", "-sem-brancas", ".pdf", MimePdf, false, 1, PaginasBrancas.Montar),
        new("marcadagua", "Marca d'água", "Um texto na diagonal, por cima ou por baixo.", "Aplicar", "Aplicando a marca d'água…", "-marca", ".pdf", MimePdf, false, 1, MarcaDagua),
        new("cabecalho", "Cabeçalho e rodapé", "Textos no alto e no pé das páginas.", "Aplicar", "Aplicando…", "-cabecalho", ".pdf", MimePdf, false, 1, CabecalhoRodape),
        new("numeropagina", "Número de página", "\"Página 1 de 10\" no pé (ou no alto) de cada página.", "Numerar", "Numerando…", "-numerado", ".pdf", MimePdf, false, 1, NumeroDePagina),
        new("bates", "Numeração Bates", "ABC000001, ABC000002… seguindo de um arquivo para o outro.", "Numerar", "Numerando…", "-bates", ".pdf", MimePdf, false, 1, Bates),
        new("colocarsenha", "Colocar senha", "A mesma senha em todos os arquivos.", "Proteger", "Protegendo…", "-protegido", ".pdf", MimePdf, false, 1, ColocarSenha),
        new("removersenha", "Tirar senha", "Tira a proteção de PDFs só com restrições (os com senha de abrir já entram sem ela).", "Tirar senha", "Tirando a senha…", "-sem-senha", ".pdf", MimePdf, false, 1, TirarSenha),
        new("achatar", "Achatar", "Comentários e campos viram parte da página e deixam de ser editáveis.", "Achatar", "Achatando…", "-achatado", ".pdf", MimePdf, false, 1, Achatar),
        new("paraword", "Converter em Word", "Um arquivo .docx editável por PDF.", "Converter", "Convertendo em Word…", "", ".docx", MimeDocx, false, 1, EmWord),
        new("imagenspdf", "Imagens em PDF", "Cada foto vira um PDF de uma página (adicione fotos à lista).", "Criar PDFs", "Criando os PDFs…", "", ".pdf", MimePdf, true, 1, ImagensEmPdf),
        new("formcsv", "Formulários para planilha", "Os campos preenchidos de todos os PDFs numa planilha CSV.", "Exportar", "Lendo os formulários…", null, ".csv", "text/csv", false, 1, FormulariosCsv),
        new("renomear", "Copiar renomeando", "Cópias com nome pelo título, autor, data ou 1ª linha.", "Copiar", "Copiando…", null, ".pdf", MimePdf, false, 1, Renomear),
    ];

    private static string Fonte => PdfPageContent.CanUseFont("Arial") ? "Arial" : "Liberation Sans";

    private static string Paginas(int n, string depois) => $"{n} {(n == 1 ? "página" : "páginas")} {depois}";

    private static Rodar Sincrona(Func<string, string, string?> operacao, string extensao = ".pdf") =>
        (entradas, pasta, sufixo, progresso, cancelar) =>
            Task.Run(async () => new ResultadoLote(await PdfBatch.RunAsync(entradas, pasta, sufixo, (i, o, _) => Task.FromResult(operacao(i, o)), progresso, cancelar, extensao)));

    private static int MaiorNumeroDePaginas(IReadOnlyList<Entrada> entradas) => Math.Max(1, entradas.Max(e => e.Paginas));

    /// <summary>Intervalo de páginas opcional, conferido só na escrita (cada arquivo corta o que passa do fim dele).</summary>
    private static (View Visual, Func<string?> Texto, Func<string?> Validar) CampoPaginas(string rotulo = "Páginas (vazio = todas)")
    {
        var (visual, entrada) = Controles.Campo(rotulo, "", "ex.: 1-3, 5");
        SemanticProperties.SetDescription(entrada, "Páginas, por exemplo 1-3, 5. Vazio vale todas.");
        string? Texto() => string.IsNullOrWhiteSpace(entrada.Text) ? null : entrada.Text.Trim();
        string? Validar()
        {
            if (Texto() is not { } t) return null;
            try { PageRanges.ParseClipped(t, 0); return null; }
            catch (FormatException ex) { return ex.Message; }
        }
        return (visual, Texto, Validar);
    }

    // ------------------------------------------------------------------ comprimir

    private static Opcoes Comprimir(IReadOnlyList<Entrada> entradas)
    {
        var niveis = new (string Titulo, string Detalhe, CompressLevel Nivel)[]
        {
            ("Leve", "Só limpeza. Textos e imagens ficam exatamente iguais.", CompressLevel.Light),
            ("Médio (recomendado)", "Reduz as fotos grandes, com boa qualidade.", CompressLevel.Medium),
            ("Forte", "Arquivo bem menor; as fotos perdem detalhe.", CompressLevel.Strong),
        };
        var grupo = new GrupoEscolha([.. niveis.Select(n => (n.Titulo, (string?)n.Detalhe))], 1);
        var tela = Controles.Pilha(Montagem.Rotulo("Quanto comprimir"), grupo,
            Montagem.Legenda("Os PDFs assinados digitalmente perdem a assinatura no arquivo comprimido."));
        return new(tela, () => null, () =>
        {
            var nivel = niveis[grupo.Selecionado].Nivel;
            return Sincrona((i, o) =>
            {
                var r = PdfCompressor.Compress(i, o, nivel, ImagensAndroid.Reduzir);
                return r.After >= r.Before ? "já estava compacto" : $"{Formatacao.Tamanho(r.Before)} → {Formatacao.Tamanho(r.After)}";
            });
        });
    }

    // ------------------------------------------------------------------ juntar

    private static Opcoes Juntar(IReadOnlyList<Entrada> entradas)
    {
        var (campo, nome) = Controles.Campo("Nome do arquivo juntado", "Juntado");
        int total = entradas.Sum(e => e.Paginas);
        var tela = Controles.Pilha(
            Montagem.Legenda($"{entradas.Count} PDFs, {total} {(total == 1 ? "página" : "páginas")}, na ordem da lista. Os originais não mudam."),
            campo);
        return new(tela, () => string.IsNullOrWhiteSpace(nome.Text) ? "Digite o nome do arquivo juntado." : null, () =>
        {
            string arquivo = Resultados.NomeSeguro(nome.Text!.Trim());
            if (!arquivo.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) arquivo += ".pdf";
            return (caminhos, pasta, _, progresso, cancelar) => Task.Run(() =>
            {
                progresso.Report(new BatchProgress(0, 1, caminhos[0]));
                cancelar.ThrowIfCancellationRequested();
                string saida = Path.Combine(pasta, arquivo);
                int paginas = PdfOperations.Merge([.. caminhos], saida);
                progresso.Report(new BatchProgress(1, 1, ""));
                return new ResultadoLote([new BatchItemResult($"{caminhos.Count} arquivos", saida, null, Paginas(paginas, "no total"))]);
            }, cancelar);
        });
    }

    // ------------------------------------------------------------------ dividir

    private static Opcoes Dividir(IReadOnlyList<Entrada> entradas)
    {
        var (campoN, numero) = Controles.CampoSimples("1", "N", Keyboard.Numeric);
        var (campoFaixas, faixas) = Controles.CampoSimples("", "ex.: 1-3, 4-6, 8-", Keyboard.Text);
        var grupo = new GrupoEscolha([("A cada N páginas", "Cada parte tem N páginas (a última pode ter menos)."), ("Por intervalos", "Um arquivo para cada intervalo, iguais para todos os PDFs.")], 0,
            i => i == 0 ? campoN : campoFaixas);
        numero.Focused += (_, _) => grupo.Escolher(0);
        faixas.Focused += (_, _) => grupo.Escolher(1);
        var tela = Controles.Pilha(Montagem.Rotulo("Como dividir"), grupo,
            Montagem.Legenda("O que passa do fim de um arquivo é cortado. Nomes como \"contrato_paginas_01-03.pdf\". PDF que daria uma parte só é pulado."));
        return new(tela, () =>
        {
            if (grupo.Selecionado == 0)
                return Campos.LerInteiro(numero.Text, out int n) && n >= 1 ? null : "Digite quantas páginas vai ter cada parte (1 ou mais).";
            try { PageRanges.ParseClipped(faixas.Text ?? "", 0); return null; }
            catch (FormatException ex) { return ex.Message; }
        }, () =>
        {
            int cada = Campos.LerInteiro(numero.Text, out int n) ? n : 1;
            string? intervalos = grupo.Selecionado == 1 ? faixas.Text!.Trim() : null;
            return (caminhos, pasta, _, progresso, cancelar) => PdfBatch.RunToFolderAsync(caminhos, pasta, PdfBatch.Split(cada, intervalos), progresso, cancelar)
                .ContinueWith(t => new ResultadoLote(t.Result), TaskScheduler.Default);
        });
    }

    // ------------------------------------------------------------------ girar

    private static Opcoes Girar(IReadOnlyList<Entrada> entradas)
    {
        var opcoes = new (string Titulo, int Graus)[] { ("À direita (90°)", 90), ("À esquerda (90°)", 270), ("Meia-volta (180°)", 180) };
        var grupo = new GrupoEscolha([.. opcoes.Select(o => (o.Titulo, (string?)null))], 0);
        var tela = Controles.Pilha(Montagem.Rotulo("Girar todas as páginas"), grupo);
        return new(tela, () => null, () =>
        {
            int graus = opcoes[grupo.Selecionado].Graus;
            return Sincrona((i, o) =>
            {
                int n = PdfOperations.GetPageCount(i);
                PdfOperations.Reorganize(i, [.. Enumerable.Range(0, n).Select(p => new PageEdit(p, graus))], o);
                return Paginas(n, "giradas");
            });
        });
    }

    // ------------------------------------------------------------------ recortar

    private static Opcoes Recortar(IReadOnlyList<Entrada> entradas)
    {
        var grupo = new GrupoEscolha([("Cortar margens", "Só a área visível muda: o conteúdo cortado continua no arquivo."), ("Desfazer recortes", "As páginas voltam a mostrar a área toda.")], 0);
        var (cTopo, topo) = Controles.Campo("Em cima (cm)", "1", null, Keyboard.Numeric);
        var (cDireita, direita) = Controles.Campo("À direita (cm)", "1", null, Keyboard.Numeric);
        var (cBaixo, baixo) = Controles.Campo("Embaixo (cm)", "1", null, Keyboard.Numeric);
        var (cEsquerda, esquerda) = Controles.Campo("À esquerda (cm)", "1", null, Keyboard.Numeric);
        var margens = new VerticalStackLayout { Spacing = 4 };
        var linha1 = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 12 };
        linha1.Add(cTopo, 0); linha1.Add(cDireita, 1);
        var linha2 = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 12 };
        linha2.Add(cBaixo, 0); linha2.Add(cEsquerda, 1);
        margens.Add(linha1); margens.Add(linha2);
        var (paginas, texto, validarPaginas) = CampoPaginas();
        grupo.Mudou += (_, _) => margens.IsVisible = grupo.Selecionado == 0;
        var tela = Controles.Pilha(grupo, margens, paginas);

        bool Ler(out PageMargins m)
        {
            m = default;
            if (!Campos.LerNumero(topo.Text, out double t, 0) || !Campos.LerNumero(direita.Text, out double d, 0)
                || !Campos.LerNumero(baixo.Text, out double b, 0) || !Campos.LerNumero(esquerda.Text, out double e, 0)) return false;
            m = PageMargins.FromCentimeters(t, d, b, e);
            return t >= 0 && d >= 0 && b >= 0 && e >= 0;
        }

        return new(tela, () =>
        {
            if (validarPaginas() is { } erro) return erro;
            if (grupo.Selecionado == 1) return null;
            if (!Ler(out var m)) return "Digite as margens em centímetros, por exemplo 1 ou 1,5.";
            return m is { Top: 0, Right: 0, Bottom: 0, Left: 0 } ? "Digite pelo menos uma margem maior que zero." : null;
        }, () =>
        {
            string? intervalos = texto();
            if (grupo.Selecionado == 1) return Sincrona((i, o) => { PdfOperations.RemoveCrop(i, intervalos, o); return "recortes desfeitos"; });
            Ler(out var m);
            return Sincrona((i, o) => { PdfOperations.CropPages(i, intervalos, m, o); return "recortado"; });
        });
    }

    // ------------------------------------------------------------------ marca d'água

    private static Opcoes MarcaDagua(IReadOnlyList<Entrada> entradas)
    {
        var modo = new GrupoEscolha([("Colocar marca d'água", null), ("Tirar as marcas d'água do PDF Studio", "Só as que o PDF Studio colocou.")], 0);
        var (campoTexto, texto) = Controles.Campo("Texto", "CÓPIA", "ex.: CONFIDENCIAL");
        var cores = new (string Nome, string Hex)[] { ("Cinza", "#808080"), ("Vermelho", "#C62828"), ("Azul", "#1565C0"), ("Preto", "#000000") };
        var cor = new GrupoEscolha([.. cores.Select(c => (c.Nome, (string?)null))], 0);
        var forca = new (string Nome, double Opacidade)[] { ("Leve", 0.2), ("Normal", 0.3), ("Forte", 0.5) };
        var intensidade = new GrupoEscolha([.. forca.Select(f => (f.Nome, (string?)null))], 1);
        var camada = new GrupoEscolha([("Por cima do texto", null), ("Por trás do texto", "Só aparece onde a página não tem fundo.")], 0);
        var (paginas, intervalos, validarPaginas) = CampoPaginas();

        var colocar = Controles.Pilha(campoTexto, Montagem.Rotulo("Cor"), cor, Montagem.Rotulo("Intensidade"), intensidade, Montagem.Rotulo("Posição"), camada);
        modo.Mudou += (_, _) => colocar.IsVisible = modo.Selecionado == 0;
        var tela = Controles.Pilha(modo, colocar, paginas);

        return new(tela, () =>
        {
            if (modo.Selecionado == 0 && string.IsNullOrWhiteSpace(texto.Text)) return "Digite o texto da marca d'água.";
            return validarPaginas();
        }, () =>
        {
            string? faixa = intervalos();
            if (modo.Selecionado == 1) return Sincrona((i, o) => Paginas(PdfWatermark.Remove(i, faixa, o), "sem marca"));
            var opcoes = new WatermarkOptions(texto.Text!.Trim(), Fonte, AnnotationColor.FromHex(cores[cor.Selecionado].Hex),
                forca[intensidade.Selecionado].Opacidade, null, 0, true, camada.Selecionado == 0 ? WatermarkLayer.Front : WatermarkLayer.Behind);
            return Sincrona((i, o) => Paginas(PdfWatermark.Add(i, opcoes, faixa, o), "com marca"));
        });
    }

    // ------------------------------------------------------------------ cabeçalho e rodapé

    private static Opcoes CabecalhoRodape(IReadOnlyList<Entrada> entradas)
    {
        var modo = new GrupoEscolha([("Colocar cabeçalho e rodapé", null), ("Tirar os que o PDF Studio colocou", null)], 0);
        var (cAltoE, altoE) = Controles.Campo("No alto, à esquerda", "");
        var (cAltoC, altoC) = Controles.Campo("No alto, no centro", "");
        var (cAltoD, altoD) = Controles.Campo("No alto, à direita", "");
        var (cPeE, peE) = Controles.Campo("No pé, à esquerda", "");
        var (cPeC, peC) = Controles.Campo("No pé, no centro", "Página {n} de {total}");
        var (cPeD, peD) = Controles.Campo("No pé, à direita", "");
        var (paginas, intervalos, validarPaginas) = CampoPaginas();
        var campos = Controles.Pilha(cAltoE, cAltoC, cAltoD, cPeE, cPeC, cPeD,
            Montagem.Legenda("Use {n} para o número da página, {total} para o total e {data} para a data de hoje."));
        modo.Mudou += (_, _) => campos.IsVisible = modo.Selecionado == 0;
        var tela = Controles.Pilha(modo, campos, paginas);

        string T(Entry e) => (e.Text ?? "").Trim();
        return new(tela, () =>
        {
            if (modo.Selecionado == 0 && new[] { altoE, altoC, altoD, peE, peC, peD }.All(e => T(e).Length == 0))
                return "Escreva ao menos um texto de cabeçalho ou rodapé.";
            return validarPaginas();
        }, () =>
        {
            string? faixa = intervalos();
            if (modo.Selecionado == 1) return Sincrona((i, o) => Paginas(PdfHeaderFooter.Remove(i, faixa, o), "limpas"));
            var opcoes = new HeaderFooterOptions(T(altoE), T(altoC), T(altoD), T(peE), T(peC), T(peD), Fonte, 10, new AnnotationColor(0, 0, 0));
            return Sincrona((i, o) => Paginas(PdfHeaderFooter.Add(i, opcoes, faixa, o), "alteradas"));
        });
    }

    private static Opcoes NumeroDePagina(IReadOnlyList<Entrada> entradas)
    {
        var formatos = new (string Titulo, string Texto)[] { ("Página 1 de 10", "Página {n} de {total}"), ("1 / 10", "{n} / {total}"), ("1", "{n}") };
        var formato = new GrupoEscolha([.. formatos.Select(f => (f.Titulo, (string?)null))], 0);
        var (posicao, ler) = Controles.Posicao(altoPadrao: false, colunaPadrao: 1);
        var (campoInicio, inicio) = Controles.Campo("Começar a contar em", "1", null, Keyboard.Numeric);
        var (paginas, intervalos, validarPaginas) = CampoPaginas();
        var tela = Controles.Pilha(Montagem.Rotulo("Como escrever"), formato, posicao, campoInicio, paginas);
        return new(tela, () => Campos.LerInteiro(inicio.Text, out int n) && n >= 0 ? validarPaginas() : "Digite o número da primeira página (0 ou mais).", () =>
        {
            var (alto, coluna) = ler();
            string t = formatos[formato.Selecionado].Texto;
            string[] tres = ["", "", ""];
            tres[coluna] = t;
            Campos.LerInteiro(inicio.Text, out int primeiro);
            string? faixa = intervalos();
            var opcoes = alto
                ? new HeaderFooterOptions(tres[0], tres[1], tres[2], "", "", "", Fonte, 10, new AnnotationColor(0, 0, 0), 28, primeiro)
                : new HeaderFooterOptions("", "", "", tres[0], tres[1], tres[2], Fonte, 10, new AnnotationColor(0, 0, 0), 28, primeiro);
            return Sincrona((i, o) => Paginas(PdfHeaderFooter.Add(i, opcoes, faixa, o), "numeradas"));
        });
    }

    // ------------------------------------------------------------------ Bates

    private static Opcoes Bates(IReadOnlyList<Entrada> entradas)
    {
        var (cPrefixo, prefixo) = Controles.Campo("Prefixo", "", "ex.: ABC");
        var (cFinal, final) = Controles.Campo("Final (opcional)", "");
        var (cAlgarismos, algarismos) = Controles.Campo("Algarismos", "6", null, Keyboard.Numeric);
        var (cPrimeiro, primeiro) = Controles.Campo("Começar em", "1", null, Keyboard.Numeric);
        var (posicao, ler) = Controles.Posicao(altoPadrao: false, colunaPadrao: 2);
        var exemplo = Montagem.Legenda("");
        void Atualizar()
        {
            exemplo.Text = Campos.LerInteiro(algarismos.Text, out int d) && d is >= 1 and <= PdfBates.MaxDigits && Campos.LerInteiro(primeiro.Text, out int p)
                ? "Exemplo: " + PdfBates.Label(new BatesOptions((prefixo.Text ?? "").Trim(), d, (final.Text ?? "").Trim()), p) : "";
        }
        foreach (var e in new[] { prefixo, final, algarismos, primeiro }) e.TextChanged += (_, _) => Atualizar();
        Atualizar();
        var tela = Controles.Pilha(
            Montagem.Legenda("Cada página recebe um número único, que continua de um arquivo para o outro, na ordem da lista. Rodar de novo troca a numeração antiga."),
            cPrefixo, cFinal, cAlgarismos, cPrimeiro, exemplo, posicao);
        return new(tela, () =>
        {
            if (!Campos.LerInteiro(algarismos.Text, out int d) || d < 1 || d > PdfBates.MaxDigits) return $"Os algarismos vão de 1 a {PdfBates.MaxDigits}.";
            if (!long.TryParse((primeiro.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long p) || p < 0) return "Digite o número da primeira página (0 ou mais).";
            return null;
        }, () =>
        {
            var (alto, coluna) = ler();
            var posicaoBates = (alto, coluna) switch
            {
                (false, 0) => BatesPosition.BottomLeft,
                (false, 1) => BatesPosition.BottomCenter,
                (false, _) => BatesPosition.BottomRight,
                (true, 0) => BatesPosition.TopLeft,
                (true, 1) => BatesPosition.TopCenter,
                _ => BatesPosition.TopRight,
            };
            var opcoes = new BatesOptions((prefixo.Text ?? "").Trim(), int.Parse(algarismos.Text!.Trim(), CultureInfo.InvariantCulture), (final.Text ?? "").Trim(),
                posicaoBates, Fonte, 10, new AnnotationColor(0, 0, 0));
            long inicial = long.Parse(primeiro.Text!.Trim(), CultureInfo.InvariantCulture);
            return Sincrona(PdfBatch.Bates(opcoes, inicial));
        });
    }

    // ------------------------------------------------------------------ senhas

    private static Opcoes ColocarSenha(IReadOnlyList<Entrada> entradas)
    {
        var (cSenha, senha) = Controles.Campo("Senha para abrir", "", null, null, senha: true);
        var (cRepetir, repetir) = Controles.Campo("Repita a senha", "", null, null, senha: true);
        var (cAtual, atual) = Controles.Campo("Senha atual (só para PDFs que já têm restrições)", "", null, null, senha: true);
        var tela = Controles.Pilha(
            Montagem.Legenda("Todos os arquivos saem com esta senha (criptografia AES de 128 bits). Guarde a senha: sem ela não dá para recuperar os arquivos."),
            cSenha, cRepetir, cAtual);
        return new(tela, () =>
        {
            if (string.IsNullOrEmpty(senha.Text)) return "Digite a senha.";
            return senha.Text != repetir.Text ? "As duas senhas são diferentes." : null;
        }, () =>
        {
            var opcoes = new PasswordOptions(senha.Text!);
            string? atualSenha = atual.Text;
            return Sincrona(PdfBatch.Protect(opcoes, atualSenha));
        });
    }

    private static Opcoes TirarSenha(IReadOnlyList<Entrada> entradas)
    {
        var (cSenha, senha) = Controles.Campo("Senha de permissões (se houver)", "", null, null, senha: true);
        var tela = Controles.Pilha(
            Montagem.Legenda("PDFs com senha para abrir já entram na lista sem ela (a senha é pedida ao adicionar). Aqui sai a proteção de PDFs que só têm restrições, como não imprimir ou não copiar."),
            cSenha);
        return new(tela, () => null, () => Sincrona(PdfBatch.RemovePassword(senha.Text ?? "")));
    }

    // ------------------------------------------------------------------ achatar

    private static Opcoes Achatar(IReadOnlyList<Entrada> entradas)
    {
        var grupo = new GrupoEscolha([("Comentários e campos de formulário", null), ("Só os comentários", null), ("Só os campos de formulário", null)], 0);
        var tela = Controles.Pilha(Montagem.Rotulo("O que achatar"), grupo,
            Montagem.Legenda("O que for achatado vira parte da página: deixa de poder ser editado ou apagado. Links e assinaturas digitais não são tocados."));
        return new(tela, () => null, () =>
        {
            bool comentarios = grupo.Selecionado != 2, campos = grupo.Selecionado != 1;
            return Sincrona((i, o) =>
            {
                var r = PdfFlatten.Apply(i, o, comentarios, campos);
                return $"{r.Comments} {(r.Comments == 1 ? "comentário" : "comentários")}, {r.Fields} {(r.Fields == 1 ? "campo" : "campos")}";
            });
        });
    }

    // ------------------------------------------------------------------ converter

    private static Opcoes EmWord(IReadOnlyList<Entrada> entradas)
    {
        var tela = Controles.Pilha(Montagem.Legenda("Cada PDF vira um documento do Word (.docx) com o texto e as imagens. PDFs que não permitem copiar o conteúdo dão erro. Tabelas e colunas lado a lado podem precisar de ajuste no Word."));
        return new(tela, () => null, () => Sincrona(PdfBatch.ToWord(), ".docx"));
    }

    private static Opcoes ImagensEmPdf(IReadOnlyList<Entrada> entradas)
    {
        var tamanhos = new (string Titulo, ImagePageSize Valor)[] { ("Tamanho da foto", ImagePageSize.SameAsImage), ("A4", ImagePageSize.A4), ("Carta", ImagePageSize.Letter) };
        var margens = new (string Titulo, ImageMargin Valor)[] { ("Sem margem", ImageMargin.None), ("Pequena (1 cm)", ImageMargin.Small), ("Grande (2 cm)", ImageMargin.Large) };
        var tamanho = new GrupoEscolha([.. tamanhos.Select(t => (t.Titulo, (string?)null))], 1);
        var margem = new GrupoEscolha([.. margens.Select(m => (m.Titulo, (string?)null))], 0);
        var tela = Controles.Pilha(
            Montagem.Legenda("Cada foto vira um PDF de uma página, com o mesmo nome (foto.jpg → foto.pdf). Para juntar várias fotos num PDF só, use \"Fotos em PDF\" em Ferramentas."),
            Montagem.Rotulo("Tamanho da página"), tamanho, Montagem.Rotulo("Margem"), margem);
        return new(tela, () => null, () => Sincrona(PdfBatch.ImageToPdf(tamanhos[tamanho.Selecionado].Valor, margens[margem.Selecionado].Valor)));
    }

    // ------------------------------------------------------------------ formulários e nomes

    private static Opcoes FormulariosCsv(IReadOnlyList<Entrada> entradas)
    {
        var (campo, nome) = Controles.Campo("Nome da planilha", "dados-formularios");
        var tela = Controles.Pilha(
            Montagem.Legenda("Uma planilha CSV (para o Excel) com uma linha por PDF e uma coluna por campo do formulário. PDFs sem formulário ficam de fora."), campo);
        return new(tela, () => string.IsNullOrWhiteSpace(nome.Text) ? "Digite o nome da planilha." : null, () =>
        {
            string arquivo = Resultados.NomeSeguro(nome.Text!.Trim());
            if (!arquivo.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) arquivo += ".csv";
            return (caminhos, pasta, _, progresso, cancelar) => Task.Run(() =>
            {
                var (resultados, csv) = PdfBatch.ExportFormsCsv(caminhos, pasta, progresso, cancelar, arquivo);
                List<BatchItemResult> itens = [.. resultados.Select(r => r.Ok && csv is not null && r.Detail != "sem formulário" ? r with { Output = csv } : r)];
                return new ResultadoLote(itens, csv is null ? "Nenhum dos PDFs tinha campos de formulário preenchidos." : null);
            });
        });
    }

    private static Opcoes Renomear(IReadOnlyList<Entrada> entradas)
    {
        var (campo, modelo) = Controles.Campo("Modelo do nome", "{titulo}");
        var exemplo = Montagem.Legenda("");
        void Atualizar()
        {
            try
            {
                var info = PdfRename.Info(entradas[0].Caminho);
                exemplo.Text = $"Exemplo: {info.FileName} → {PdfRename.NameFor(modelo.Text ?? "", info, 1, entradas.Count)}.pdf";
            }
            catch (Exception) { exemplo.Text = ""; }
        }
        modelo.TextChanged += (_, _) => Atualizar();
        Atualizar();
        var tela = Controles.Pilha(
            Montagem.Legenda("Cada PDF ganha uma cópia com o novo nome; os originais não mudam. Nome repetido ganha \" (2)\"."), campo,
            Montagem.Legenda("{titulo} título · {autor} autor · {data} data de criação · {linha} primeira linha da página 1 · {nome} nome atual · {n} posição (001, 002…). Se faltar a informação, fica o nome atual."),
            exemplo);
        return new(tela, () => string.IsNullOrWhiteSpace(modelo.Text) ? "Digite o modelo do nome." : null, () =>
        {
            string texto = modelo.Text!.Trim();
            return (caminhos, pasta, _, progresso, cancelar) => PdfBatch.CopyRenamed(caminhos, pasta, texto, progresso, cancelar).ContinueWith(t => new ResultadoLote(t.Result), TaskScheduler.Default);
        });
    }
}
