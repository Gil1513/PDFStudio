using PDFStudio.Core;

namespace PDFStudio.Tests;

/// <summary>PDF protegido contra alterações (abre sem senha, mas tem senha de permissões): editar dá uma mensagem clara.</summary>
public class ProtectedEditTests
{
    [Fact]
    public void EditingAPermissionsProtectedPdf_SaysSoClearly()
    {
        string dir = TestPdfs.TempDir();
        string input = ContentBlockTests.Sample(dir);
        string locked = Path.Combine(dir, "protegido.pdf");
        PdfPasswords.Protect(input, new PasswordOptions("", PermissionsPassword: "dono123"), locked);
        byte[] before = File.ReadAllBytes(locked);

        var text = PdfContentBlocks.Detect(locked, 0).First(b => b.Kind == BlockKind.Text);
        var error = Assert.Throws<InvalidOperationException>(() => PdfTextEditor.Move(locked, 0, [text], 0, 10, locked));
        Assert.Equal(PdfAnnotations.ProtectedMessage, error.Message);
        Assert.Equal(before, File.ReadAllBytes(locked)); // o arquivo não muda
    }
}
