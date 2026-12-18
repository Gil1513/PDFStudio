using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Converter;

/// <summary>
/// PDF → imagens: páginas (todas, a atual ou um intervalo), PNG ou JPG, resolução. Cada página é desenhada por um renderer próprio
/// na largura pedida; os nomes e as contas de tamanho vêm de <see cref="PageImages"/>.
/// </summary>
internal static class PdfParaImagens
{
    private static readonly (string Titulo, string? Detalhe, PageImageFormat Formato)[] Formatos =
    [
        ("PNG", "Sem perda, melhor para texto.", PageImageFormat.Png),
        ("JPG", "Arquivo menor, melhor para fotos.", PageImageFormat.Jpeg),
    ];

    private static readonly string[] NomesResolucao = ["Tela (96 ppp)", "Padrão (150 ppp)", "Impressão (300 ppp)"];

    public static Task AbrirAsync(Page origem, Fonte fonte) =>
        Falhas.AbrirFolhaAsync(origem, "Converter em imagens", fonte.Caminho, exigirCopia: true, folha => MontarAsync(folha, fonte));

    private static async Task MontarAsync(FolhaConversao folha, Fonte fonte)
    {
        var renderer = IPlatformApplication.Current!.Services.GetRequiredService<Func<IPageRenderer>>()();
        folha.AoFechar(async () => await renderer.DisposeAsync());
        await renderer.OpenAsync(fonte.Caminho);

        int total = renderer.PageCount;
        int atual = Math.Clamp(fonte.PaginaAtual, 0, Math.Max(0, total - 1));

        // Páginas
        Entry intervalo = new() { Placeholder = "ex.: 1-3, 5", Keyboard = Keyboard.Default, ReturnType = ReturnType.Done, HeightRequest = 48, MaximumWidthRequest = 220, HorizontalOptions = LayoutOptions.Start };
        Montagem.Tema(intervalo, Entry.TextColorProperty, "Texto");
        Montagem.Tema(intervalo, Entry.PlaceholderColorProperty, "TextoSuave");
        SemanticProperties.SetDescription(intervalo, "Páginas para converter, por exemplo 1-3, 5");
        var paginasItens = new List<(string, string?)> { ($"Todas as páginas ({total})", null) };
        if (fonte.Host is not null) paginasItens.Add(($"Só a página atual ({atual + 1})", null));
        paginasItens.Add(("Escolher páginas", null));
        int indiceEscolher = paginasItens.Count - 1;
        var paginas = new GrupoEscolha(paginasItens, 0, i => i == indiceEscolher ? intervalo : null);
        intervalo.Focused += (_, _) => paginas.Escolher(indiceEscolher);

        var formato = new GrupoEscolha([.. Formatos.Select(f => (f.Titulo, f.Detalhe))], 0);
        var resolucao = new GrupoEscolha([.. NomesResolucao.Select(n => (n, (string?)null))], 1);

        var opcoes = new VerticalStackLayout { Spacing = 8 };
        opcoes.Add(Montagem.Rotulo("Páginas"));
        opcoes.Add(paginas);
        opcoes.Add(Montagem.Rotulo("Formato"));
        opcoes.Add(formato);
        opcoes.Add(Montagem.Rotulo("Qualidade"));
        opcoes.Add(resolucao);
        opcoes.Add(Montagem.Legenda("Depois você escolhe onde guardar as imagens ou compartilha. O PDF não muda."));

        folha.DefinirOpcoes(opcoes, "Converter", async () =>
        {
            List<int> escolhidas;
            try
            {
                escolhidas = paginas.Selecionado == 0 ? PageImages.Pages(null, total)
                    : paginas.Selecionado == indiceEscolher ? PageImages.Pages(intervalo.Text, total)
                    : [atual];
            }
            catch (FormatException ex)
            {
                await folha.DisplayAlertAsync("Páginas inválidas", ex.Message, "OK");
                return;
            }
            if (escolhidas.Count == 0)
            {
                await folha.DisplayAlertAsync("Páginas inválidas", "Escolha ao menos uma página.", "OK");
                return;
            }
            await ExecutarAsync(folha, renderer, fonte, escolhidas, total, Formatos[formato.Selecionado].Formato, PageImages.Resolutions[resolucao.Selecionado]);
        });
    }

    private static async Task ExecutarAsync(FolhaConversao folha, IPageRenderer renderer, Fonte fonte, List<int> paginas, int total, PageImageFormat formato, int ppp)
    {
        string pasta = Resultados.NovaPastaDeTrabalho();
        var arquivos = new List<string>();
        folha.MostrarAndamento("Convertendo em imagens…");
        var ct = folha.Cancelamento;
        try
        {
            for (int n = 0; n < paginas.Count; n++)
            {
                int indice = paginas[n];
                ct.ThrowIfCancellationRequested();
                folha.Andar(n / (double)paginas.Count, $"Página {indice + 1} ({n + 1} de {paginas.Count})");
                var tamanho = renderer.PageSize(indice); // pontos PDF (1/72"); a conta do Core usa 1/96"
                var (largura, _) = PageImages.PixelSize(tamanho.Width * 96.0 / 72, tamanho.Height * 96.0 / 72, ppp);
                var imagem = await renderer.RenderAsync(indice, (int)largura, ct);
                if (imagem is not StreamImageSource fluxo) throw new IOException("A página não foi desenhada.");
                byte[] png;
                await using (var origem = await fluxo.Stream(ct))
                using (var memoria = new MemoryStream())
                {
                    await origem.CopyToAsync(memoria, ct);
                    png = memoria.ToArray();
                }
                byte[] bytes = formato == PageImageFormat.Png ? png : await Task.Run(() => ImagensAndroid.PngParaJpeg(png), ct);
                string arquivo = PageImages.FreePath(pasta, PageImages.FileName(fonte.Nome, indice + 1, total, formato));
                await File.WriteAllBytesAsync(arquivo, bytes, ct);
                arquivos.Add(arquivo);
            }
        }
        catch (OperationCanceledException)
        {
            foreach (string f in arquivos) File.Delete(f);
            folha.VerOpcoes();
            return;
        }
        catch (Exception ex)
        {
            folha.MostrarErro("Não foi possível converter em imagens", Falhas.Mensagem(ex, "converter em imagens"));
            return;
        }

        string mime = formato == PageImageFormat.Png ? "image/png" : "image/jpeg";
        bool uma = arquivos.Count == 1;
        string titulo = uma ? "Imagem pronta" : $"{arquivos.Count} imagens prontas";
        string detalhe = uma ? Path.GetFileName(arquivos[0]) : $"{Path.GetFileName(arquivos[0])} até {Path.GetFileName(arquivos[^1])}";
        folha.MostrarResultado(titulo, detalhe,
        [
            new AcaoFolha(uma ? "Salvar imagem…" : "Salvar na pasta…", true, async () =>
            {
                if (uma)
                {
                    string? nome = await Resultados.SalvarComoAsync(arquivos[0], Path.GetFileName(arquivos[0]), mime);
                    if (nome is not null) folha.Avisar($"Salvo em {nome}");
                }
                else if (await Resultados.SalvarNaPastaAsync(arquivos, mime) is { } gravados)
                {
                    folha.Avisar($"{gravados} imagens salvas");
                }
            }),
            new AcaoFolha("Compartilhar", false, () => Share.Default.RequestAsync(new ShareMultipleFilesRequest
            {
                Title = detalhe,
                Files = [.. arquivos.Select(a => new ShareFile(a, mime))],
            })),
        ]);
    }
}
