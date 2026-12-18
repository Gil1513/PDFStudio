using System.Security.Cryptography.X509Certificates;
using PDFStudio.Core;

namespace PDFStudio.Tests;

/// <summary>Regras que mudam por sistema (Android/macOS/Linux): chaves do .pfx, maiúsculas em nomes, fontes .TTF.</summary>
public class PlatformRulesTests
{
    [Fact]
    public void KeyFlags_OnWindows_IsEphemeral() =>
        Assert.Equal(X509KeyStorageFlags.EphemeralKeySet, PdfSigning.KeyFlags());

    [Fact]
    public void KeyFlags_WithoutSupport_IsDefault()
    {
        Assert.Equal(X509KeyStorageFlags.DefaultKeySet, PlatformRules.KeyFlags(false));
        Assert.Equal(X509KeyStorageFlags.EphemeralKeySet, PlatformRules.KeyFlags(true));
    }

    [Fact]
    public void PathsIgnoreCase_OnlyWindowsAndApple()
    {
        Assert.True(PlatformRules.PathsIgnoreCase(true, false));
        Assert.True(PlatformRules.PathsIgnoreCase(false, true));
        Assert.False(PlatformRules.PathsIgnoreCase(false, false));
    }

    [Fact]
    public void SamePath_OnWindows_IgnoresCase()
    {
        string dir = TestPdfs.TempDir();
        Assert.True(PlatformRules.SamePath(Path.Combine(dir, "A.pdf"), Path.Combine(dir, "a.PDF")));
        Assert.False(PlatformRules.SamePath(Path.Combine(dir, "a.pdf"), Path.Combine(dir, "b.pdf")));
    }

    [Fact]
    public void EnumerateByExtension_FindsUpperCaseExtension()
    {
        string dir = TestPdfs.TempDir();
        File.WriteAllBytes(Path.Combine(dir, "A.TTF"), [1]);
        File.WriteAllBytes(Path.Combine(dir, "b.ttf"), [1]);
        File.WriteAllBytes(Path.Combine(dir, "c.otf"), [1]);
        Assert.Equal(2, PlatformRules.EnumerateByExtension(dir, "*.ttf").Count());
    }

    [Fact]
    public void MarkAsFromElsewhere_OnWindows_WritesStream()
    {
        if (!OperatingSystem.IsWindows()) return;
        string dir = TestPdfs.TempDir();
        string file = Path.Combine(dir, "x.txt");
        File.WriteAllText(file, "x");
        PdfAttachments.MarkAsFromElsewhere(file);
        Assert.Contains("ZoneId=3", File.ReadAllText(file + ":Zone.Identifier"));
    }
}
