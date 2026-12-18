using PDFStudio.Core;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// Deixa um PDF pronto para o renderer (decisão D6): confere a proteção e, quando preciso, faz uma cópia legível
/// em pasta temporária. O arquivo original nunca é alterado e a senha nunca é gravada.
/// </summary>
public static class DocumentPreparer
{
    public static string PastaCopias => Path.Combine(FileSystem.CacheDirectory, "legiveis");

    /// <summary>Como o PDF está protegido. Lança se o PDFsharp não conseguir ler o arquivo.</summary>
    public static PasswordState Inspect(string path) => PdfPasswords.Inspect(path);

    /// <summary>Tira a senha de abrir para uma cópia temporária. Lança <see cref="PdfPasswordException"/> se a senha não serve.</summary>
    public static string Unlock(string path, string password)
    {
        string copia = NovaCopia();
        try
        {
            try
            {
                PdfPasswords.Remove(path, password, copia);
            }
            catch (PdfPasswordException)
            {
                // O Remove exige a senha de permissões. Quem só tem a senha de ABRIR (PDF com as duas senhas
                // diferentes) ainda pode ler: copia as páginas abrindo só para importar.
                CopiarPaginas(path, password, copia);
            }
            return copia;
        }
        catch
        {
            Apagar(copia);
            throw;
        }
    }

    private static void CopiarPaginas(string path, string password, string copia)
    {
        try
        {
            using var origem = PdfLoad.Open(path, password, PdfDocumentOpenMode.Import);
            using var destino = new PdfDocument();
            for (int i = 0; i < origem.PageCount; i++) destino.AddPage(origem.Pages[i]);
            destino.Save(copia);
        }
        catch (PdfReaderException ex)
        {
            throw new PdfPasswordException("Senha incorreta.", ex);
        }
    }

    /// <summary>Cópia sem as restrições, para quando o leitor do aparelho recusa o arquivo. Null se não foi possível.</summary>
    public static string? ReadableCopy(string path)
    {
        string copia = NovaCopia();
        if (PdfPasswords.TryWriteReadableCopy(path, copia)) return copia;
        Apagar(copia);
        return null;
    }

    public static void Apagar(string? caminho)
    {
        try { if (caminho is not null && File.Exists(caminho)) File.Delete(caminho); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string NovaCopia()
    {
        Directory.CreateDirectory(PastaCopias);
        return Path.Combine(PastaCopias, Guid.NewGuid().ToString("N") + ".pdf");
    }
}
