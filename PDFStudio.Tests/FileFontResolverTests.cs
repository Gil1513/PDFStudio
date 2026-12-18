using PDFStudio.Core;

namespace PDFStudio.Tests;

/// <summary>Localizador de fontes por arquivo (usado fora do Windows, p.ex. no Android).</summary>
public class FileFontResolverTests : IDisposable
{
    private readonly string _temp = Path.Combine(Path.GetTempPath(), "pdfstudio-fr-" + Guid.NewGuid().ToString("N"));

    public FileFontResolverTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        try { Directory.Delete(_temp, true); } catch (IOException) { }
    }

    private static string AppFont(string name) => Path.Combine(FontLibrary.AppFontsFolder, name);

    private static FileFontResolver Twins() => new([FontLibrary.AppFontsFolder]);

    [Theory]
    [InlineData(false, false, "LiberationSans-Regular.ttf")]
    [InlineData(true, false, "LiberationSans-Bold.ttf")]
    [InlineData(false, true, "LiberationSans-Italic.ttf")]
    [InlineData(true, true, "LiberationSans-BoldItalic.ttf")]
    public void Resolve_ExactVariation_WithoutSimulation(bool bold, bool italic, string expectedFile)
    {
        var info = Twins().ResolveTypeface("liberation sans", bold, italic); // sem diferenciar maiúsculas
        Assert.NotNull(info);
        Assert.Equal(expectedFile, Path.GetFileName(info.FaceName));
        Assert.False(info.MustSimulateBold);
        Assert.False(info.MustSimulateItalic);
    }

    [Fact]
    public void Resolve_MissingVariation_FallsBackAndSimulates()
    {
        File.Copy(AppFont("Carlito-Regular.ttf"), Path.Combine(_temp, "Carlito-Regular.ttf"));
        var resolver = new FileFontResolver([_temp]);

        var bold = resolver.ResolveTypeface("Carlito", true, false)!;
        Assert.True(bold.MustSimulateBold);
        Assert.False(bold.MustSimulateItalic);

        var italic = resolver.ResolveTypeface("Carlito", false, true)!;
        Assert.False(italic.MustSimulateBold);
        Assert.True(italic.MustSimulateItalic);

        var both = resolver.ResolveTypeface("Carlito", true, true)!;
        Assert.True(both.MustSimulateBold);
        Assert.True(both.MustSimulateItalic);
        Assert.Equal("Carlito-Regular.ttf", Path.GetFileName(both.FaceName));
    }

    [Fact]
    public void Resolve_PrefersSameItalic_WhenOnlyBoldIsMissing()
    {
        File.Copy(AppFont("Carlito-Regular.ttf"), Path.Combine(_temp, "Carlito-Regular.ttf"));
        File.Copy(AppFont("Carlito-Italic.ttf"), Path.Combine(_temp, "Carlito-Italic.ttf"));
        var info = new FileFontResolver([_temp]).ResolveTypeface("Carlito", true, true)!;
        Assert.Equal("Carlito-Italic.ttf", Path.GetFileName(info.FaceName));
        Assert.True(info.MustSimulateBold);
        Assert.False(info.MustSimulateItalic);
    }

    [Fact]
    public void Resolve_UnknownFamily_IsNull()
    {
        Assert.Null(Twins().ResolveTypeface("Fonte Que Não Existe", false, false));
    }

    [Fact]
    public void GetFont_ReturnsTrueTypeBytes()
    {
        var resolver = Twins();
        var info = resolver.ResolveTypeface("Liberation Serif", true, false)!;
        var bytes = resolver.GetFont(info.FaceName);
        Assert.NotNull(bytes);
        var inspected = FontFiles.Inspect(bytes);
        Assert.Equal(FontFileKind.TrueType, inspected.Kind);
        Assert.Equal("Liberation Serif", inspected.Family);
        Assert.Null(resolver.GetFont("nao-existe.ttf"));
    }

    [Fact]
    public void Forget_FindsFontAddedLater()
    {
        var resolver = new FileFontResolver([_temp]);
        Assert.Null(resolver.ResolveTypeface("Carlito", false, false));
        File.Copy(AppFont("Carlito-Regular.ttf"), Path.Combine(_temp, "Carlito-Regular.ttf"));
        Assert.Null(resolver.ResolveTypeface("Carlito", false, false)); // ainda não varreu
        resolver.Forget();
        Assert.NotNull(resolver.ResolveTypeface("Carlito", false, false));
        Assert.Contains("Carlito", resolver.Families);
    }

    [Fact]
    public void MissingFolder_IsIgnored()
    {
        var resolver = new FileFontResolver([Path.Combine(_temp, "nao-existe"), "", FontLibrary.AppFontsFolder]);
        Assert.NotNull(resolver.ResolveTypeface("Carlito", false, false));
    }

    [Fact]
    public void NotAFont_IsIgnored()
    {
        File.WriteAllText(Path.Combine(_temp, "lixo.ttf"), "isto não é uma fonte, só lixo");
        File.WriteAllBytes(Path.Combine(_temp, "curta.ttf"), File.ReadAllBytes(AppFont("Carlito-Regular.ttf"))[..40]);
        var resolver = new FileFontResolver([_temp]);
        Assert.Empty(resolver.Families);
    }

    [Fact]
    public void Families_AreSortedAndUnique_FirstFolderWins()
    {
        File.Copy(AppFont("LiberationSans-Regular.ttf"), Path.Combine(_temp, "copia.ttf")); // mesma fonte, outra pasta
        var resolver = new FileFontResolver([_temp, FontLibrary.AppFontsFolder]);
        Assert.Equal(resolver.Families.Distinct(StringComparer.OrdinalIgnoreCase).Count(), resolver.Families.Count);
        Assert.Equal(resolver.Families.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase), resolver.Families);
        Assert.Contains("Liberation Sans", resolver.Families);
        Assert.Equal("copia.ttf", Path.GetFileName(resolver.ResolveTypeface("Liberation Sans", false, false)!.FaceName));
    }

    [Theory]
    [InlineData("Regular", false, false)]
    [InlineData("Book", false, false)]
    [InlineData("Medium", false, false)]
    [InlineData("Bold", true, false)]
    [InlineData("SemiBold", true, false)]
    [InlineData("Black Italic", true, true)]
    [InlineData("Oblique", false, true)]
    [InlineData("ExtraBold Oblique", true, true)]
    public void ParseStyle_MapsNames(string style, bool bold, bool italic)
    {
        Assert.Equal((bold, italic), FileFontResolver.ParseStyle(style));
    }

    [Theory]
    [InlineData("Arial", false, false, "LiberationSans-Regular.ttf")]
    [InlineData("Arial", true, false, "LiberationSans-Bold.ttf")]
    [InlineData("Arial", false, true, "LiberationSans-Italic.ttf")]
    [InlineData("arial", true, true, "LiberationSans-BoldItalic.ttf")]
    [InlineData("Helvetica", false, false, "LiberationSans-Regular.ttf")]
    [InlineData("Calibri", false, false, "Carlito-Regular.ttf")]
    [InlineData("Courier New", true, false, "LiberationMono-Bold.ttf")]
    [InlineData("Times New Roman", false, true, "LiberationSerif-Italic.ttf")]
    public void Resolve_WindowsNames_UseTheTwin(string family, bool bold, bool italic, string expectedFile)
    {
        var info = Twins().ResolveTypeface(family, bold, italic);
        Assert.NotNull(info);
        Assert.Equal(expectedFile, Path.GetFileName(info.FaceName));
        Assert.False(info.MustSimulateBold);
        Assert.False(info.MustSimulateItalic);
    }

    [Fact]
    public void Resolve_InventedFamily_IsNull_AndAliasesAreNotListed()
    {
        var resolver = Twins();
        Assert.Null(resolver.ResolveTypeface("Fonte Inventada", false, false));
        Assert.DoesNotContain("Arial", resolver.Families);
        Assert.DoesNotContain("Calibri", resolver.Families);
    }

    [Fact]
    public void InspectFile_MatchesInspect_ForAllTwinFonts()
    {
        var files = Directory.GetFiles(FontLibrary.AppFontsFolder, "*.ttf");
        Assert.NotEmpty(files);
        foreach (var file in files)
            Assert.Equal(FontFiles.Inspect(File.ReadAllBytes(file)), FontFiles.InspectFile(file));
    }

    [Fact]
    public void InspectFile_BrokenFiles_AreInvalid()
    {
        string garbage = Path.Combine(_temp, "lixo.ttf");
        File.WriteAllText(garbage, "isto não é uma fonte, só lixo");
        string cut = Path.Combine(_temp, "cortada.ttf");
        File.WriteAllBytes(cut, File.ReadAllBytes(AppFont("Carlito-Regular.ttf"))[..40]);
        string empty = Path.Combine(_temp, "vazia.ttf");
        File.WriteAllBytes(empty, []);
        foreach (var file in new[] { garbage, cut, empty, Path.Combine(_temp, "nao-existe.ttf") })
            Assert.Equal(FontFileKind.Invalid, FontFiles.InspectFile(file).Kind);
    }

    [Fact]
    public void Scan_DoesNotCacheBytes_GetFontFillsTheCache()
    {
        var resolver = Twins();
        Assert.Equal(0, resolver.CachedCount);
        var face = resolver.ResolveTypeface("Carlito", false, false)!.FaceName;
        Assert.Equal(0, resolver.CachedCount);
        Assert.NotNull(resolver.GetFont(face));
        Assert.Equal(1, resolver.CachedCount);
        resolver.Forget();
        Assert.Equal(1, resolver.CachedCount); // a fonte ainda existe: continua valendo
        resolver.GetFont(face);
        Assert.Equal(1, resolver.CachedCount);
    }
}
