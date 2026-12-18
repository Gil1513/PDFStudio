using PDFStudio.Core;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// Copia as fontes gêmeas (MauiAsset em Fonts/) para a pasta de dados do app e liga o localizador de fontes do Core
/// (FileFontResolver): é ele que deixa o PDFsharp gravar texto no Android.
/// </summary>
public static class AndroidFontInstaller
{
    public const string Tag = "PDFStudio";

    public static async Task InstalarAsync()
    {
        string pasta = Path.Combine(FileSystem.AppDataDirectory, "Fonts");
        Directory.CreateDirectory(pasta);

        var assets = Android.App.Application.Context.Assets!;
        foreach (string nome in assets.List("Fonts") ?? [])
        {
            if (!nome.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) continue;
            string destino = Path.Combine(pasta, nome);
            await using var origem = await FileSystem.OpenAppPackageFileAsync("Fonts/" + nome);
            if (File.Exists(destino) && origem.CanSeek && new FileInfo(destino).Length == origem.Length) continue;
            await using var saida = File.Create(destino);
            await origem.CopyToAsync(saida);
        }

        FontLibrary.AppFontsFolder = pasta;
        if (!PdfFonts.ExtraFontFolders.Contains("/system/fonts")) PdfFonts.ExtraFontFolders.Add("/system/fonts");
        PdfFonts.Ensure();
#if DEBUG
        Android.Util.Log.Info(Tag, $"Fontes: {SystemFonts.Installed().Count} famílias (pasta do app: {pasta})");
#endif
    }
}
