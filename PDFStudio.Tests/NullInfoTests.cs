using System.Text;
using System.Text.RegularExpressions;
using PDFStudio.Core;

namespace PDFStudio.Tests;

/// <summary>
/// PDF com campos null ("/Creator null" nas informações, "/AcroForm null" no catálogo) (gerado pelo iText, ex.: contratos de sistemas do governo):
/// o PDFsharp não editava ("GetString: Object is not a string") nem assinava ("same key has already been added").
/// </summary>
public class NullInfoTests
{
    /// <summary>Acrescenta uma gravação no fim com um /Info que tem campos null (o arquivo continua válido).</summary>
    private static string WithNullInfo(string dir)
    {
        string input = ContentBlockTests.Sample(dir);
        byte[] bytes = File.ReadAllBytes(input);
        string text = Encoding.Latin1.GetString(bytes);
        int s = text.LastIndexOf("startxref", StringComparison.Ordinal);
        string prev = Regex.Match(text[s..], @"\d+").Value;
        int t = text.LastIndexOf("trailer", StringComparison.Ordinal);
        string trailer = t >= 0 ? text[t..s] : "";
        int size = int.Parse(Regex.Match(trailer, @"/Size\s+(\d+)").Groups[1].Value);
        string root = Regex.Match(trailer, @"/Root\s*\d+\s+\d+\s+R").Value;

        // O catálogo regravado com "/AcroForm null" e "/Perms null", como o iText 2.1.7 faz.
        int rootNumber = int.Parse(Regex.Match(root, @"\d+").Value);
        string pages = Regex.Match(text, @"/Pages\s*\d+\s+\d+\s+R").Value;

        var tail = new StringBuilder("\n");
        long infoAt = bytes.Length + tail.Length;
        tail.Append($"{size} 0 obj\n<</Title(Contrato)/Creator null/Keywords null/Trapped null/Producer(iText 2.1.7)>>\nendobj\n");
        long rootAt = bytes.Length + tail.Length;
        tail.Append($"{rootNumber} 0 obj\n<</Type/Catalog{pages}/Perms null/AcroForm null>>\nendobj\n");
        long xrefAt = bytes.Length + tail.Length;
        tail.Append($"xref\n{rootNumber} 1\n{rootAt:D10} 00000 n \n{size} 1\n{infoAt:D10} 00000 n \n" +
            $"trailer\n<</Size {size + 1}{root}/Info {size} 0 R/Prev {prev}>>\nstartxref\n{xrefAt}\n%%EOF\n");

        string path = Path.Combine(dir, "creator-null.pdf");
        File.WriteAllBytes(path, [.. bytes, .. Encoding.Latin1.GetBytes(tail.ToString())]);
        return path;
    }

    [Fact]
    public void EditingAPdfWithNullCreator_Works()
    {
        string dir = TestPdfs.TempDir();
        string input = WithNullInfo(dir);
        string output = Path.Combine(dir, "movido.pdf");

        var text = PdfContentBlocks.Detect(input, 0).First(b => b.Kind == BlockKind.Text);
        PdfTextEditor.Move(input, 0, [text], 0, 10, output);

        Assert.True(File.Exists(output));
        using var doc = PdfLoad.Open(output, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
        Assert.Equal("Contrato", doc.Info.Title); // o resto das informações continua lá
    }

    [Fact]
    public async Task SigningAPdfWithNullCreator_Works()
    {
        string dir = TestPdfs.TempDir();
        string input = WithNullInfo(dir);
        string output = Path.Combine(dir, "assinado.pdf");

        await PdfSigning.SignAsync(new SignatureRequest
        {
            InputPath = input, OutputPath = output, PfxPath = SigningTests.CreatePfx(dir), PfxPassword = SigningTests.Password,
            Visible = false,
        });

        Assert.True(PdfSigning.HasSignatures(output));
    }
}
