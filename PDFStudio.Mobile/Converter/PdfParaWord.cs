using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Converter;

/// <summary>PDF → Word (.docx) com <see cref="PdfToWord"/>: andamento, e depois salvar ou compartilhar.</summary>
internal static class PdfParaWord
{
    private const string MimeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static Task AbrirAsync(Page origem, Fonte fonte) =>
        Falhas.AbrirFolhaAsync(origem, "Converter em Word", fonte.Caminho, exigirCopia: true, folha => MontarAsync(folha, fonte));

    private static Task MontarAsync(FolhaConversao folha, Fonte fonte)
    {
        var opcoes = new VerticalStackLayout { Spacing = 8 };
        opcoes.Add(Montagem.Legenda("Cria um documento do Word (.docx) com o texto, na mesma fonte, tamanho e cor, e as imagens. O PDF não muda."));
        opcoes.Add(Montagem.Legenda("Tabelas e colunas lado a lado podem precisar de ajuste no Word."));

        string pasta = Resultados.NovaPastaDeTrabalho();
        string saida = Path.Combine(pasta, Resultados.NomeSeguro(Path.GetFileNameWithoutExtension(fonte.Nome)) + ".docx");
        folha.DefinirOpcoes(opcoes, "Converter", () => ExecutarAsync(folha, fonte, saida));
        return Task.CompletedTask;
    }

    private static async Task ExecutarAsync(FolhaConversao folha, Fonte fonte, string saida)
    {
        folha.MostrarAndamento("Convertendo para Word…");
        folha.Andar(0, "Documentos grandes podem levar alguns segundos.");
        var ct = folha.Cancelamento;
        PdfToWordResult resultado;
        try
        {
            var relato = new Relato(ct, f => folha.Andar(f));
            resultado = await Task.Run(() => PdfToWord.Convert(fonte.Caminho, saida, null, relato), ct);
        }
        catch (OperationCanceledException)
        {
            if (File.Exists(saida)) File.Delete(saida);
            folha.VerOpcoes();
            return;
        }
        catch (Exception ex)
        {
            folha.MostrarErro("Não foi possível converter para Word", Falhas.Mensagem(ex, "converter para Word"));
            return;
        }

        string paginas = $"{resultado.Pages} {(resultado.Pages == 1 ? "página" : "páginas")}";
        bool escaneado = resultado.Paragraphs == 0;
        string detalhe = escaneado
            ? resultado.Images > 0
                ? $"{paginas}, só com imagens: parece um documento escaneado. Para ter o texto editável no Word, faça o OCR antes."
                : $"{paginas}, sem texto nem imagens que dê para levar para o Word."
            : $"{paginas}, {resultado.Paragraphs} {(resultado.Paragraphs == 1 ? "parágrafo" : "parágrafos")} e {resultado.Images} {(resultado.Images == 1 ? "imagem" : "imagens")}. " +
              "Tabelas e colunas lado a lado podem precisar de ajuste.";
        string nomeArquivo = Path.GetFileName(saida);
        folha.MostrarResultado(escaneado ? "Documento do Word criado, sem texto" : "Documento do Word criado", detalhe,
        [
            new AcaoFolha("Salvar como…", true, async () =>
            {
                string? nome = await Resultados.SalvarComoAsync(saida, nomeArquivo, MimeDocx);
                if (nome is not null) folha.Avisar($"Salvo em {nome}");
            }),
            new AcaoFolha("Compartilhar", false, () => Share.Default.RequestAsync(new ShareFileRequest { Title = nomeArquivo, File = new ShareFile(saida, MimeDocx) })),
        ], sucesso: !escaneado || resultado.Images > 0);
    }
}
