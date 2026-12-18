using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>As ações da tela Organizar (barra de baixo e menu "Mais"): cada uma chama o Core por <see cref="IViewerHost.ApplyAsync"/>.</summary>
public sealed partial class OrganizarPage
{
    private string Faixa(IEnumerable<int> indices) => Campos.Faixas(indices);

    // ------------------------------------------------------------------ girar, excluir, duplicar, extrair

    private async Task GirarAsync(int graus)
    {
        var escolhidas = _sel.ToHashSet();
        await AplicarAsync((entrada, saida) =>
        {
            int n = PdfOperations.GetPageCount(entrada);
            PdfOperations.Reorganize(entrada, Enumerable.Range(0, n).Select(i => new PageEdit(i, escolhidas.Contains(i) ? graus : 0)).ToList(), saida);
        }, graus == 90 ? "Girar à direita" : "Girar à esquerda", escolhidas);
    }

    private async Task ExcluirAsync()
    {
        if (_sel.Count >= _total)
        {
            await DisplayAlertAsync("Não dá para excluir tudo", "O PDF precisa ter ao menos uma página. Deixe alguma página sem marcar.", "OK");
            return;
        }
        int n = _sel.Count;
        string pergunta = n == 1 ? $"Excluir a página {_sel.First() + 1}?" : $"Excluir {n} páginas?";
        if (!await DisplayAlertAsync(pergunta, "Dá para desfazer logo depois, pelo botão de desfazer.", "Excluir", "Cancelar")) return;
        string faixas = Faixa(_sel);
        await AplicarAsync((entrada, saida) => PdfOperations.DeletePages(entrada, faixas, saida), n == 1 ? "Excluir página" : "Excluir páginas");
    }

    private async Task DuplicarAsync()
    {
        var corpo = new VerticalStackLayout { Spacing = 4 };
        corpo.Add(Campos.Rotulo("Quantas cópias"));
        var (caixa, copias) = Campos.Entrada("1", "1 a " + PdfOperations.MaxPageCopies, Keyboard.Numeric);
        corpo.Add(caixa);
        corpo.Add(Campos.Rotulo("Onde colocar"));
        var onde = new Escolha(["Logo depois das páginas escolhidas", "No fim do documento"]);
        corpo.Add(onde);

        int n = 0;
        if (!await FolhaAsync(_sel.Count == 1 ? "Duplicar a página" : "Duplicar as páginas", corpo, "Duplicar", () =>
            Campos.LerInteiro(copias.Text, out n) && n is >= 1 and <= PdfOperations.MaxPageCopies ? null : $"Escolha de 1 a {PdfOperations.MaxPageCopies} cópias."))
            return;

        string faixas = Faixa(_sel);
        int posicao = onde.Selecionado == 0 ? _sel.Max() + 1 : _total;
        int quantas = n;
        await AplicarAsync((entrada, saida) => PdfOperations.CopyPages(entrada, faixas, quantas, posicao, saida), "Duplicar páginas");
    }

    private async Task ExtrairAsync()
    {
        string faixas = Faixa(_sel);
        string nome = $"{Campos.NomeBase(_host.DisplayName)} (páginas {faixas}).pdf";
        string pasta = Resultados.NovaPastaDeTrabalho();
        string arquivo = Path.Combine(pasta, Resultados.NomeSeguro(nome));
        string origem = _host.CurrentFile;
        Ocupar(true);
        try
        {
            await Task.Run(() => PdfOperations.ExtractPages(origem, faixas, arquivo));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Ocupar(false);
            await DisplayAlertAsync("Não foi possível extrair", "As páginas não puderam ser copiadas para um PDF novo. O documento continua como estava.", "OK");
            return;
        }
        Ocupar(false);
        await ResultadoArquivoAsync(arquivo, Path.GetFileName(arquivo), _sel.Count == 1 ? "Página extraída" : "Páginas extraídas");
    }

    /// <summary>Folha "Abrir / Salvar no aparelho" para um PDF novo criado nesta tela.</summary>
    private async Task ResultadoArquivoAsync(string arquivo, string nome, string titulo)
    {
        string? escolha = null;
        var abrir = Campos.Botao("Abrir o novo PDF", true);
        var salvar = Campos.Botao("Salvar no aparelho", false);
        abrir.Clicked += (_, _) => { escolha = "abrir"; FecharFolha(true); };
        salvar.Clicked += (_, _) => { escolha = "salvar"; FecharFolha(true); };
        var corpo = new VerticalStackLayout { Spacing = 10, Children = { Campos.Texto($"O PDF \"{nome}\" está pronto.", 15, "TextoSuave"), abrir, salvar } };
        await FolhaAsync(titulo, corpo, null);

        try
        {
            if (escolha == "abrir")
            {
                string guardado = await Resultados.GuardarNaBibliotecaAsync(arquivo, nome);
                await FecharAsync();
                await Task.Delay(250);
                await Navegacao.AbrirVisualizadorAsync(guardado);
            }
            else if (escolha == "salvar")
            {
                string? gravado = await Resultados.SalvarComoAsync(arquivo, nome, "application/pdf");
                if (gravado is not null) Avisar($"Salvo em {gravado}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível concluir", "O arquivo não foi guardado. Confira se há espaço no aparelho e tente de novo.", "OK");
        }
    }

    // ------------------------------------------------------------------ menu Mais

    private async Task MaisAsync()
    {
        string[] itens =
        [
            "Mover páginas",
            "Inserir páginas em branco",
            "Inserir páginas de outro PDF",
            "Recortar margens",
            "Redimensionar páginas",
            "Juntar com outro PDF",
            "Dividir em arquivos",
        ];
        string? escolha = await DisplayActionSheetAsync("Mais opções", "Cancelar", null, itens);
        if (escolha is null || escolha == "Cancelar") return;
        try
        {
            switch (escolha)
            {
                case "Mover páginas": await MoverMenuAsync(); break;
                case "Inserir páginas em branco": await InserirEmBrancoAsync(); break;
                case "Inserir páginas de outro PDF": await InserirDeOutroAsync(); break;
                case "Recortar margens": await RecortarAsync(); break;
                case "Redimensionar páginas": await RedimensionarAsync(); break;
                case "Juntar com outro PDF": await JuntarAsync(); break;
                case "Dividir em arquivos": await DividirAsync(); break;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: Organizar '{escolha}' falhou: {ex}");
            Ocupar(false);
            await DisplayAlertAsync("Não foi possível concluir", "A ação não foi feita e o documento continua como estava.", "OK");
        }
    }

    private int PosicaoPadrao => _sel.Count > 0 ? _sel.Max() + 1 : _total;

    /// <summary>Campo "Depois da página" (0 = no começo). Devolve a caixa pronta e como ler o valor.</summary>
    private (View Visao, Func<int?> Ler) CampoPosicao()
    {
        var pilha = new VerticalStackLayout { Spacing = 4 };
        pilha.Add(Campos.Rotulo($"Colocar depois de qual página (0 = no começo, {_total} = no fim)"));
        var (caixa, entrada) = Campos.Entrada(PosicaoPadrao.ToString(), $"0 a {_total}", Keyboard.Numeric);
        pilha.Add(caixa);
        return (pilha, () => Campos.LerInteiro(entrada.Text, out int p) && p >= 0 && p <= _total ? p : null);
    }

    private async Task InserirEmBrancoAsync()
    {
        var corpo = new VerticalStackLayout { Spacing = 4 };
        corpo.Add(Campos.Rotulo("Quantas páginas"));
        var (caixaQtd, qtd) = Campos.Entrada("1", "1 a 1000", Keyboard.Numeric);
        corpo.Add(caixaQtd);
        var (posicaoView, lerPosicao) = CampoPosicao();
        corpo.Add(posicaoView);
        corpo.Add(Campos.Rotulo("Tamanho"));
        var nomes = new List<string> { "Igual ao da página vizinha" };
        nomes.AddRange(PdfOperations.BlankPageSizes.Select(t => t.Name));
        var tamanho = new Escolha(nomes);
        corpo.Add(tamanho);
        var orientacaoRotulo = Campos.Rotulo("Orientação");
        var orientacao = new Escolha(["Em pé", "Deitada"]);
        orientacaoRotulo.IsVisible = orientacao.IsVisible = false;
        tamanho.Mudou += i => orientacaoRotulo.IsVisible = orientacao.IsVisible = i > 0;
        corpo.Add(orientacaoRotulo);
        corpo.Add(orientacao);

        int n = 0, pos = 0;
        if (!await FolhaAsync("Inserir páginas em branco", corpo, "Inserir", () =>
            {
                if (!Campos.LerInteiro(qtd.Text, out n) || n is < 1 or > 1000) return "Escolha de 1 a 1000 páginas.";
                if (lerPosicao() is not { } p) return $"A posição vai de 0 a {_total}.";
                pos = p;
                return null;
            }))
            return;

        PdfSharp.PageSize? medida = tamanho.Selecionado == 0 ? null : PdfOperations.BlankPageSizes[tamanho.Selecionado - 1].Size;
        bool deitada = orientacao.Selecionado == 1;
        int quantas = n, posicao = pos;
        await AplicarAsync((entrada, saida) => PdfOperations.InsertBlankPages(entrada, posicao, quantas, saida, medida, deitada),
            quantas == 1 ? "Inserir página em branco" : "Inserir páginas em branco", Enumerable.Range(posicao, quantas));
    }

    private async Task InserirDeOutroAsync()
    {
        var arquivos = IPlatformApplication.Current!.Services.GetRequiredService<IFileService>();
        string? outro = await arquivos.PickPdfAsync();
        if (outro is null) return;
        int paginasOutro;
        if (Campos.TemSenha(outro))
        {
            await DisplayAlertAsync("Não foi possível usar este PDF", Campos.AvisoSenha, "OK");
            return;
        }
        try { paginasOutro = await Task.Run(() => PdfOperations.GetPageCount(outro)); }
        catch (Exception)
        {
            await DisplayAlertAsync("Não foi possível usar este PDF", "O arquivo está danificado ou não é um PDF.", "OK");
            return;
        }

        var corpo = new VerticalStackLayout { Spacing = 4 };
        corpo.Add(Campos.Texto($"{Path.GetFileName(outro)} · {paginasOutro} {(paginasOutro == 1 ? "página" : "páginas")}", 15, "TextoSuave"));
        corpo.Add(Campos.Rotulo("Quais páginas dele (vazio = todas)"));
        var (caixaFaixa, faixa) = Campos.Entrada("", "Ex.: 1-3, 8", Keyboard.Text);
        corpo.Add(caixaFaixa);
        var (posicaoView, lerPosicao) = CampoPosicao();
        corpo.Add(posicaoView);

        int pos = 0;
        string? faixas = null;
        if (!await FolhaAsync("Inserir páginas de outro PDF", corpo, "Inserir", () =>
            {
                if (lerPosicao() is not { } p) return $"A posição vai de 0 a {_total}.";
                pos = p;
                faixas = string.IsNullOrWhiteSpace(faixa.Text) ? null : faixa.Text!.Trim();
                if (faixas is not null)
                    try { PageRanges.Parse(faixas, paginasOutro); }
                    catch (FormatException ex) { return ex.Message; }
                return null;
            }))
            return;

        int quantas = faixas is null ? paginasOutro : PageRanges.Parse(faixas, paginasOutro).Sum(g => g.Length);
        int posicao = pos;
        string? intervalo = faixas;
        await AplicarAsync((entrada, saida) => PdfOperations.InsertPagesFromPdf(entrada, outro, intervalo, posicao, saida),
            "Inserir páginas de outro PDF", Enumerable.Range(posicao, quantas));
    }

    // ------------------------------------------------------------------ recortar e redimensionar

    private Escolha EscolhaDePaginas(VerticalStackLayout corpo)
    {
        corpo.Add(Campos.Rotulo("Em quais páginas"));
        var opcoes = new List<string>();
        if (_sel.Count > 0) opcoes.Add($"Nas {(_sel.Count == 1 ? "1 página selecionada" : _sel.Count + " páginas selecionadas")}");
        opcoes.Add("Em todas as páginas");
        var escolha = new Escolha(opcoes);
        corpo.Add(escolha);
        return escolha;
    }

    /// <summary>Intervalo das páginas escolhidas, ou null para todas.</summary>
    private string? FaixaEscolhida(Escolha escolha) => _sel.Count > 0 && escolha.Selecionado == 0 ? Faixa(_sel) : null;

    private IEnumerable<int> PaginasEscolhidas(Escolha escolha) => _sel.Count > 0 && escolha.Selecionado == 0 ? _sel.OrderBy(i => i) : Enumerable.Range(0, _total);

    private async Task RecortarAsync()
    {
        var corpo = new VerticalStackLayout { Spacing = 4 };
        var modo = new Escolha(["Cortar as margens", "Desfazer recortes"]);
        corpo.Add(modo);
        var margens = new VerticalStackLayout { Spacing = 4 };
        margens.Add(Campos.Rotulo("Quanto cortar de cada lado (cm)"));
        var (cEm, em) = Campos.Entrada("0", null, Keyboard.Numeric);
        var (cBaixo, baixo) = Campos.Entrada("0", null, Keyboard.Numeric);
        var (cEsq, esq) = Campos.Entrada("0", null, Keyboard.Numeric);
        var (cDir, dir) = Campos.Entrada("0", null, Keyboard.Numeric);
        var grade = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 12, RowSpacing = 4 };
        grade.RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)];
        grade.Add(Campos.Texto("Em cima", 13, "TextoSuave"), 0, 0);
        grade.Add(Campos.Texto("Embaixo", 13, "TextoSuave"), 1, 0);
        grade.Add(cEm, 0, 1);
        grade.Add(cBaixo, 1, 1);
        grade.Add(Campos.Texto("Esquerda", 13, "TextoSuave"), 0, 2);
        grade.Add(Campos.Texto("Direita", 13, "TextoSuave"), 1, 2);
        grade.Add(cEsq, 0, 3);
        grade.Add(cDir, 1, 3);
        margens.Add(grade);
        margens.Add(Campos.Texto("O que fica fora do recorte é escondido, não apagado: dá para desfazer.", 13, "TextoSuave"));
        corpo.Add(margens);
        modo.Mudou += i => margens.IsVisible = i == 0;
        var paginas = EscolhaDePaginas(corpo);

        PageMargins medidas = default;
        if (!await FolhaAsync("Recortar margens", corpo, "Aplicar", () =>
            {
                if (modo.Selecionado == 1) return null;
                if (!Campos.LerNumero(em.Text, out double t, 0) || !Campos.LerNumero(dir.Text, out double d, 0)
                    || !Campos.LerNumero(baixo.Text, out double b, 0) || !Campos.LerNumero(esq.Text, out double e, 0))
                    return "Digite as medidas em centímetros, por exemplo 1,5.";
                if (t < 0 || d < 0 || b < 0 || e < 0) return "As margens não podem ser negativas.";
                if (t + d + b + e == 0) return "Informe quanto cortar em pelo menos um lado.";
                medidas = PageMargins.FromCentimeters(t, d, b, e);
                foreach (int i in PaginasEscolhidas(paginas))
                {
                    var tamanho = _renderer!.PageSize(i);
                    if (tamanho.Width - medidas.Left - medidas.Right < PdfOperations.MinCroppedSide || tamanho.Height - medidas.Top - medidas.Bottom < PdfOperations.MinCroppedSide)
                        return $"As margens são grandes demais para a página {i + 1}: sobraria quase nada dela.";
                }
                return null;
            }))
            return;

        string? faixas = FaixaEscolhida(paginas);
        var cortar = medidas;
        if (modo.Selecionado == 1)
            await AplicarAsync((entrada, saida) => PdfOperations.RemoveCrop(entrada, faixas, saida), "Desfazer recortes", _sel.ToList());
        else
            await AplicarAsync((entrada, saida) => PdfOperations.CropPages(entrada, faixas, cortar, saida), "Recortar páginas", _sel.ToList());
    }

    private async Task RedimensionarAsync()
    {
        var corpo = new VerticalStackLayout { Spacing = 4 };
        var atual = _renderer!.PageSize(_sel.Count > 0 ? _sel.Min() : 0);
        corpo.Add(Campos.Texto(string.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), $"Página {(_sel.Count > 0 ? _sel.Min() + 1 : 1)} hoje: {atual.Width / PageMargins.PointsPerCm:0.0} x {atual.Height / PageMargins.PointsPerCm:0.0} cm"), 14, "TextoSuave"));
        corpo.Add(Campos.Rotulo("Novo tamanho"));
        var nomes = PdfOperations.BlankPageSizes.Select(t => t.Name).Append("Personalizado").ToList();
        var tamanho = new Escolha(nomes);
        corpo.Add(tamanho);
        var (cLargura, largura) = Campos.Entrada("21", "cm", Keyboard.Numeric);
        var (cAltura, altura) = Campos.Entrada("29,7", "cm", Keyboard.Numeric);
        var personalizado = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 12, RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)], IsVisible = false };
        personalizado.Add(Campos.Texto("Largura (cm)", 13, "TextoSuave"), 0, 0);
        personalizado.Add(Campos.Texto("Altura (cm)", 13, "TextoSuave"), 1, 0);
        personalizado.Add(cLargura, 0, 1);
        personalizado.Add(cAltura, 1, 1);
        corpo.Add(personalizado);
        tamanho.Mudou += i => personalizado.IsVisible = i == nomes.Count - 1;
        corpo.Add(Campos.Rotulo("Orientação"));
        var orientacao = new Escolha(["Manter como está", "Em pé", "Deitada"]);
        corpo.Add(orientacao);
        corpo.Add(Campos.Rotulo("Conteúdo"));
        var conteudo = new Escolha(["Ajustar ao novo tamanho", "Manter o tamanho original, centralizado"]);
        corpo.Add(conteudo);
        corpo.Add(Campos.Texto("Ao manter o tamanho original numa folha menor, as bordas do conteúdo ficam de fora. Links e comentários acompanham o conteúdo.", 13, "TextoSuave"));
        var paginas = EscolhaDePaginas(corpo);

        double larguraPt = 0, alturaPt = 0;
        if (!await FolhaAsync("Redimensionar páginas", corpo, "Aplicar", () =>
            {
                if (tamanho.Selecionado == nomes.Count - 1)
                {
                    if (!Campos.LerNumero(largura.Text, out double l) || !Campos.LerNumero(altura.Text, out double a))
                        return "Digite a largura e a altura em centímetros, por exemplo 21 e 29,7.";
                    if (l is < 1.3 or > 500 || a is < 1.3 or > 500) return "O tamanho vai de 1,3 cm a 500 cm.";
                    (larguraPt, alturaPt) = (l * PageMargins.PointsPerCm, a * PageMargins.PointsPerCm);
                }
                else
                {
                    var s = PdfSharp.PageSizeConverter.ToSize(PdfOperations.BlankPageSizes[tamanho.Selecionado].Size);
                    (larguraPt, alturaPt) = (s.Width, s.Height);
                }
                return null;
            }))
            return;

        string? faixas = FaixaEscolhida(paginas);
        var (w, h) = (larguraPt, alturaPt);
        var direcao = orientacao.Selecionado switch { 1 => PageOrientationChoice.Portrait, 2 => PageOrientationChoice.Landscape, _ => PageOrientationChoice.Auto };
        bool escalar = conteudo.Selecionado == 0;
        await AplicarAsync((entrada, saida) => PdfOperations.ResizePages(entrada, faixas, w, h, direcao, escalar, saida), "Redimensionar páginas", _sel.ToList());
    }

    // ------------------------------------------------------------------ juntar e dividir

    private async Task JuntarAsync()
    {
        string antes = _host.CurrentFile;
        int totalAntes = _total;
        await JuntarNoFim.ExecutarAsync(_host, this);
        if (_host.CurrentFile == antes) return;
        _passosDesfazer++;
        _passosRefazer = 0;
        Ocupar(true);
        try { await RecarregarAsync(Enumerable.Range(totalAntes, Math.Max(0, _host.PageCount - totalAntes))); }
        finally { Ocupar(false); }
        int novas = _total - totalAntes;
        Avisar(novas == 1 ? "1 página acrescentada no fim." : $"{novas} páginas acrescentadas no fim.");
    }

    private Task DividirAsync() =>
        DividirPage.AbrirAsync(this, _host.CurrentFile, _host.DisplayName, _sel.OrderBy(i => i).ToArray());
}
