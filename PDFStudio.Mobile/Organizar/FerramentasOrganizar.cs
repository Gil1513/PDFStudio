using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>Juntar e dividir pela aba Ferramentas (sem um documento aberto): o resultado vira arquivo novo.</summary>
public static class FerramentasOrganizar
{
    /// <summary>Escolhe vários PDFs, ordena, junta num só, guarda na biblioteca e abre.</summary>
    public static async Task JuntarArquivosAsync(Page origem)
    {
        string? aberto = null;
        await JuntarPage.AbrirAsync(origem, "Juntar PDFs", "Juntar", 2, null, async caminhos =>
        {
            string pasta = Resultados.NovaPastaDeTrabalho();
            string nome = Campos.NomeBase(Path.GetFileName(caminhos[0])) + " e outros (juntado).pdf";
            if (caminhos.Count == 2) nome = $"{Campos.NomeBase(Path.GetFileName(caminhos[0]))} e {Campos.NomeBase(Path.GetFileName(caminhos[1]))}.pdf";
            string saida = Path.Combine(pasta, Resultados.NomeSeguro(nome));
            await Task.Run(() => PdfOperations.Merge(caminhos, saida));
            aberto = await Resultados.GuardarNaBibliotecaAsync(saida, Path.GetFileName(saida));
            return true;
        });
        if (aberto is null) return;
        await Task.Delay(250);
        await Navegacao.AbrirVisualizadorAsync(aberto);
    }

    /// <summary>Escolhe um PDF e segue o fluxo de dividir.</summary>
    public static async Task DividirArquivoAsync(Page origem)
    {
        var arquivos = IPlatformApplication.Current!.Services.GetRequiredService<IFileService>();
        string? caminho = await arquivos.PickPdfAsync();
        if (caminho is null) return;
        string nome = Path.GetFileName(caminho);
        string? legivel = await ArquivoComSenha.PrepararAsync(origem, caminho, nome); // com senha: pede e divide uma cópia sem senha
        if (legivel is null) return;
        await DividirPage.AbrirAsync(origem, legivel, nome, []);
    }
}
