using PDFStudio.Core;
using PdfSharp.Pdf.IO;

namespace PDFStudio.Tests;

/// <summary>
/// PDF travado só por senha de permissões (abre sem senha, mas marcado como "não alterar", como os da Carteira
/// de Trabalho Digital): a edição tira a trava e grava uma cópia editável. Com senha para ABRIR, aí não dá.
/// </summary>
public class ProtectedEditTests
{
    [Fact]
    public void EditingAPermissionsProtectedPdf_UnlocksAndEdits()
    {
        string dir = TestPdfs.TempDir();
        string input = ContentBlockTests.Sample(dir);
        string locked = Path.Combine(dir, "protegido.pdf");
        // Senha de permissões diferente da de abrir e sem deixar alterar: é o que trava a edição no PDFsharp.
        PdfPasswords.Protect(input, new PasswordOptions("", PermissionsPassword: "dono123", AllowEdit: false), locked);
        Assert.Equal(PasswordState.Restricted, PdfPasswords.Inspect(locked));

        string output = Path.Combine(dir, "editado.pdf");
        var text = PdfContentBlocks.Detect(locked, 0).First(b => b.Kind == BlockKind.Text);
        PdfTextEditor.Move(locked, 0, [text], 0, 10, output);

        Assert.True(File.Exists(output));
        Assert.Equal(PasswordState.None, PdfPasswords.Inspect(output)); // a trava saiu
        using var doc = PdfLoad.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(1, doc.PageCount);
    }

    [Fact]
    public void EditingAPdfWithOpenPassword_SaysSoClearly()
    {
        string dir = TestPdfs.TempDir();
        string input = ContentBlockTests.Sample(dir);
        string locked = Path.Combine(dir, "com-senha.pdf");
        PdfPasswords.Protect(input, new PasswordOptions("abrir123", PermissionsPassword: "dono123"), locked);
        byte[] before = File.ReadAllBytes(locked);

        // O bloco é detectado na cópia sem senha; a edição é tentada na protegida (que não abre sem a senha).
        var text = PdfContentBlocks.Detect(input, 0).First(b => b.Kind == BlockKind.Text);
        string output = Path.Combine(dir, "nao-sai.pdf");
        var error = Assert.Throws<InvalidOperationException>(() => PdfTextEditor.Move(locked, 0, [text], 0, 10, output));
        Assert.Equal(PdfAnnotations.ProtectedMessage, error.Message);
        Assert.Equal(before, File.ReadAllBytes(locked)); // o arquivo protegido não muda
        Assert.False(File.Exists(output));
    }
}

public class ReadableCopyTests
{
    [Fact]
    public void RestrictedPdf_GetsAReadableCopyWithoutRestrictions()
    {
        string dir = TestPdfs.TempDir();
        string input = ContentBlockTests.Sample(dir);
        string locked = Path.Combine(dir, "protegido.pdf");
        PdfPasswords.Protect(input, new PasswordOptions("", PermissionsPassword: "dono123", AllowEdit: false), locked);
        byte[] before = File.ReadAllBytes(locked);

        string copy = Path.Combine(dir, "copia.pdf");
        Assert.True(PdfPasswords.TryWriteReadableCopy(locked, copy));
        Assert.Equal(PasswordState.None, PdfPasswords.Inspect(copy));
        Assert.Equal(before, File.ReadAllBytes(locked));
    }

    [Fact]
    public void PdfWithOpenPassword_WritesNothing()
    {
        string dir = TestPdfs.TempDir();
        string input = ContentBlockTests.Sample(dir);
        string locked = Path.Combine(dir, "com-senha.pdf");
        PdfPasswords.Protect(input, new PasswordOptions("abrir123", PermissionsPassword: "dono123"), locked);

        string copy = Path.Combine(dir, "copia.pdf");
        Assert.False(PdfPasswords.TryWriteReadableCopy(locked, copy));
        Assert.False(File.Exists(copy));
    }
}
