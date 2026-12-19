using PDFStudio.Core;

namespace PDFStudio.Mobile.Comentar;

/// <summary>
/// O PdfRenderer do Android desenha o conteúdo da página, mas <b>não desenha as anotações</b>: uma caneta, um realce ou uma
/// nota, os campos de formulário e o carimbo de uma assinatura visível gravados no PDF não aparecem na tela do app (aparecem
/// nos outros leitores). Por isso o visualizador desenha uma <i>cópia de exibição</i>: o mesmo documento com tudo isso
/// "achatado" (o Core desenha cada item com a aparência que o próprio PDF guarda). A cópia só serve para mostrar (a assinatura
/// dela deixa de valer, e não importa); as funções do Core e o arquivo salvo usam sempre o documento verdadeiro, com os
/// comentários e campos ainda editáveis e as assinaturas intactas.
/// </summary>
internal static class CopiaDeExibicao
{
    private static string Pasta => Path.Combine(FileSystem.CacheDirectory, "exibicao");

    /// <summary>O arquivo que o renderer deve abrir: o próprio <paramref name="arquivo"/> se ele não tem comentários (ou se não deu para
    /// achatar), senão uma cópia achatada que quem chamou deve apagar com <see cref="Apagar"/> quando não precisar mais.</summary>
    public static async Task<string> PrepararAsync(string arquivo)
    {
        string pasta = Pasta;
        return await Task.Run(() =>
        {
            try
            {
                if (!PrecisaAchatar(arquivo)) return arquivo;
                Directory.CreateDirectory(pasta);
                string saida = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".pdf");
                PdfFlatten.Apply(arquivo, saida, comments: true, fields: true, signatures: true);
                return saida;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"PDFStudio: cópia de exibição falhou, mostrando o original: {ex.Message}");
                return arquivo;
            }
        });
    }

    /// <summary>Tem alguma anotação que o leitor do Android não desenha (qualquer uma, menos links e janelinhas)? Uma passada só pelo arquivo.</summary>
    private static bool PrecisaAchatar(string arquivo)
    {
        using var doc = PdfLoad.Open(arquivo, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
        foreach (var pagina in doc.Pages)
            for (int i = 0; i < pagina.Annotations.Count; i++)
                if (pagina.Annotations[i].Elements.GetName("/Subtype") is not ("/Link" or "/Popup")) return true;
        return false;
    }

    public static void Apagar(string? copia)
    {
        if (copia is null) return;
        try { File.Delete(copia); } catch (Exception) { /* o sistema limpa o cache */ }
    }

    /// <summary>Tira restos de cópias de exibição de execuções anteriores (o app fechou no meio).</summary>
    public static void LimparAntigas()
    {
        try
        {
            if (!Directory.Exists(Pasta)) return;
            foreach (string f in Directory.GetFiles(Pasta)) if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddHours(-6)) File.Delete(f);
        }
        catch (Exception) { }
    }
}
