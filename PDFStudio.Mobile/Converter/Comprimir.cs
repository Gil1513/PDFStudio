using PDFStudio.Core;
using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Converter;

/// <summary>Comprimir PDF (menu ⋮ do visualizador e aba Ferramentas): níveis do Core, mostra antes × depois e deixa aplicar ao documento ou salvar à parte.</summary>
internal static class Comprimir
{
    private static readonly (string Titulo, string Detalhe, CompressLevel Nivel)[] Niveis =
    [
        ("Leve", "Só limpeza. Textos e imagens ficam exatamente iguais.", CompressLevel.Light),
        ("Médio (recomendado)", "Reduz as fotos grandes, com boa qualidade. Bom para enviar por e-mail.", CompressLevel.Medium),
        ("Forte", "Arquivo bem menor; as fotos perdem detalhe. Para textos, a leitura continua boa.", CompressLevel.Strong),
    ];

    public static Task AbrirAsync(Page origem, Fonte fonte) =>
        Falhas.AbrirFolhaAsync(origem, "Comprimir", fonte.Caminho, exigirCopia: false, folha => MontarAsync(folha, fonte));

    private static async Task MontarAsync(FolhaConversao folha, Fonte fonte)
    {
        long tamanho = new FileInfo(fonte.Caminho).Length;
        bool assinado = await Task.Run(() => { try { return DocumentPropertiesService.HasSignatures(fonte.Caminho); } catch (Exception) { return false; } });

        var niveis = new GrupoEscolha([.. Niveis.Select(n => (n.Titulo, (string?)n.Detalhe))], 1);
        var opcoes = new VerticalStackLayout { Spacing = 8 };
        opcoes.Add(Montagem.Legenda($"Tamanho atual: {Formatacao.Tamanho(tamanho)}. O arquivo só muda se você escolher aplicar o resultado."));
        opcoes.Add(Montagem.Rotulo("Quanto comprimir"));
        opcoes.Add(niveis);
        if (assinado)
            opcoes.Add(Montagem.Legenda("Este PDF é assinado digitalmente. No arquivo comprimido a assinatura deixa de valer (o arquivo muda).", "Alerta"));

        string pasta = Resultados.NovaPastaDeTrabalho();
        string saida = Path.Combine(pasta, Path.GetFileNameWithoutExtension(fonte.Nome) + "-comprimido.pdf");
        folha.DefinirOpcoes(opcoes, "Comprimir", () => ExecutarAsync(folha, fonte, Niveis[niveis.Selecionado].Nivel, saida, tamanho));
    }

    private static async Task ExecutarAsync(FolhaConversao folha, Fonte fonte, CompressLevel nivel, string saida, long antes)
    {
        folha.MostrarAndamento("Comprimindo…");
        folha.Andar(0, "Fotos grandes podem levar alguns segundos.");
        var ct = folha.Cancelamento;
        CompressResult resultado;
        try
        {
            var relato = new Relato(ct, f => folha.Andar(f));
            resultado = await Task.Run(() => PdfCompressor.Compress(fonte.Caminho, saida, nivel, ImagensAndroid.Reduzir, null, relato), ct);
        }
        catch (OperationCanceledException)
        {
            if (File.Exists(saida)) File.Delete(saida);
            folha.VerOpcoes();
            return;
        }
        catch (Exception ex)
        {
            folha.MostrarErro("Não foi possível comprimir", Falhas.Mensagem(ex, "comprimir"));
            return;
        }

        string tamanhos = $"{Formatacao.Tamanho(resultado.Before)} → {Formatacao.Tamanho(resultado.After)}";
        if (resultado.Saved < 0.01)
        {
            string dica = nivel == CompressLevel.Light ? "Tente o nível Médio ou Forte, que reduz as fotos." : "Não havia fotos grandes para reduzir.";
            folha.MostrarResultado("Este PDF já estava compacto", $"{tamanhos}. {dica} Nada foi trocado.",
                [new AcaoFolha("Escolher outro nível", true, () => { folha.VerOpcoes(); return Task.CompletedTask; })], sucesso: false);
            return;
        }

        int porcento = (int)Math.Round(resultado.Saved * 100);
        string detalhe = tamanhos +
            (resultado.ImagesReduced > 0 ? $" ({resultado.ImagesReduced} {(resultado.ImagesReduced == 1 ? "imagem reduzida" : "imagens reduzidas")})" : "");
        var acoes = new List<AcaoFolha>();
        if (fonte.Host is { } host)
            acoes.Add(new AcaoFolha("Aplicar a este documento", true, () => AplicarAsync(folha, host, saida, porcento)));
        acoes.Add(new AcaoFolha("Salvar como novo arquivo", fonte.Host is null, async () =>
        {
            string? nome = await Resultados.SalvarComoAsync(saida, Path.GetFileName(saida), "application/pdf");
            if (nome is not null) folha.Avisar($"Salvo em {nome}");
        }));
        acoes.Add(new AcaoFolha(fonte.Host is null ? "Guardar no app e abrir" : "Abrir como outro documento", false, async () =>
        {
            string caminho = await Resultados.GuardarNaBibliotecaAsync(saida, Path.GetFileName(saida));
            await folha.FecharAsync();
            await Navegacao.AbrirVisualizadorAsync(caminho);
        }));
        folha.MostrarResultado($"PDF comprimido: {porcento}% menor", detalhe, acoes);
    }

    /// <summary>Troca o documento aberto pelo comprimido, como um passo que dá para desfazer.</summary>
    private static async Task AplicarAsync(FolhaConversao folha, IViewerHost host, string comprimido, int porcento)
    {
        await folha.FecharAsync();
        await host.ApplyAsync((_, destino) => File.Copy(comprimido, destino, overwrite: true), "Comprimir");
        host.ShowMessage($"PDF comprimido: {porcento}% menor");
    }
}
