using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>"Juntar com outro PDF": acrescenta outros PDFs no fim do documento aberto, num só passo de desfazer.</summary>
internal static class JuntarNoFim
{
    /// <param name="paginaBase">A tela por cima da qual a escolha aparece (o visualizador ou a tela Organizar).</param>
    /// <param name="irParaAsNovas">Depois de juntar, leva o visualizador à primeira página acrescentada.</param>
    public static async Task ExecutarAsync(IViewerHost host, Page paginaBase, bool irParaAsNovas = false)
    {
        string? fixo = $"{host.DisplayName} · {host.PageCount} {(host.PageCount == 1 ? "página" : "páginas")}";
        var outros = await JuntarPage.AbrirAsync(paginaBase, "Juntar com outro PDF", "Juntar no fim", 1, fixo);
        if (outros is null || outros.Count == 0) return;

        int antes = host.PageCount;
        string arquivoAntes = host.CurrentFile;
        await host.ApplyAsync((entrada, saida) =>
        {
            string atual = entrada;
            var temporarios = new List<string>();
            try
            {
                for (int k = 0; k < outros.Count; k++)
                {
                    bool ultimo = k == outros.Count - 1;
                    string destino = ultimo ? saida : Path.Combine(Path.GetDirectoryName(saida)!, $"{Guid.NewGuid():N}.juntar.tmp");
                    if (!ultimo) temporarios.Add(destino);
                    PdfOperations.InsertPagesFromPdf(atual, outros[k], null, PdfOperations.GetPageCount(atual), destino);
                    atual = destino;
                }
            }
            finally
            {
                foreach (string t in temporarios) { try { File.Delete(t); } catch (IOException) { } }
            }
        }, outros.Count == 1 ? "Juntar com outro PDF" : "Juntar PDFs");

        if (host.CurrentFile == arquivoAntes) return;
        int novas = host.PageCount - antes;
        host.ShowMessage(novas == 1 ? "1 página acrescentada no fim." : $"{novas} páginas acrescentadas no fim.");
        if (irParaAsNovas) await host.GoToPageAsync(Math.Min(antes, host.PageCount - 1));
    }
}
