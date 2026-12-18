using Android.Content;
using Android.Provider;

namespace PDFStudio.Mobile.Services;

public sealed partial class AndroidFileService : IFileService
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Android.Net.Uri> _origens = new();

    public Android.Net.Uri? OriginOf(string localPath) => _origens.TryGetValue(localPath, out var uri) ? uri : null;

    /// <summary>Anota de onde veio uma cópia local (para "Salvar" de volta no lugar original quando houver permissão).</summary>
    internal static void RegistrarOrigem(string localPath, Android.Net.Uri uri) => _origens[localPath] = uri;

    private static readonly TimeSpan IdadeMaxima = TimeSpan.FromDays(7);

    /// <summary>Pasta onde ficam as cópias dos arquivos abertos (uma subpasta por abertura).</summary>
    public static string PastaAbertos => Path.Combine(FileSystem.CacheDirectory, "abertos");

    public async Task<string?> PickPdfAsync()
    {
        var tipos = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            [DevicePlatform.Android] = new[] { "application/pdf" },
        });
        var escolhido = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Escolher PDF", FileTypes = tipos });
        if (escolhido is null) return null;

        await using var origem = await escolhido.OpenReadAsync();
        return await CopiarAsync(origem, escolhido.FileName);
    }

    public async Task<string> ImportAsync(Android.Net.Uri uri)
    {
        var contexto = Android.App.Application.Context;
        var resolver = contexto.ContentResolver ?? throw new IOException("Sem acesso ao arquivo.");
        await using var origem = resolver.OpenInputStream(uri) ?? throw new IOException("Não foi possível ler o arquivo.");
        string copia = await CopiarAsync(origem, NomeDe(resolver, uri));
        RegistrarOrigem(copia, uri);
        return copia;
    }

    private static string NomeDe(ContentResolver resolver, Android.Net.Uri uri)
    {
        try
        {
            using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            if (cursor is not null && cursor.MoveToFirst())
            {
                int coluna = cursor.GetColumnIndex(IOpenableColumns.DisplayName);
                if (coluna >= 0 && cursor.GetString(coluna) is { Length: > 0 } nome) return nome;
            }
        }
        catch (Java.Lang.Exception) { /* sem nome: cai no último trecho do endereço */ }
        return uri.LastPathSegment ?? "documento.pdf";
    }

    private static async Task<string> CopiarAsync(Stream origem, string nomeOriginal)
    {
        string pasta = Path.Combine(PastaAbertos, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        string destino = Path.Combine(pasta, NomeSeguro(nomeOriginal));
        await using (var saida = File.Create(destino))
            await origem.CopyToAsync(saida);
        return destino;
    }

    /// <summary>Tira o que o Android não aceita no nome e garante a extensão .pdf, mantendo o nome que a pessoa conhece.</summary>
    internal static string NomeSeguro(string? nome)
    {
        string limpo = Path.GetFileName((nome ?? "").Replace('\\', '/'));
        foreach (char c in Path.GetInvalidFileNameChars()) limpo = limpo.Replace(c, '_');
        limpo = limpo.Trim();
        if (limpo.Length == 0) limpo = "documento";
        return limpo.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? limpo : limpo + ".pdf";
    }

    /// <summary>Apaga, ao iniciar, as cópias com mais de 7 dias (e as cópias legíveis temporárias).</summary>
    public static void LimparAntigos()
    {
        foreach (string raiz in new[] { PastaAbertos, DocumentPreparer.PastaCopias })
        {
            try
            {
                if (!Directory.Exists(raiz)) continue;
                foreach (string entrada in Directory.EnumerateFileSystemEntries(raiz))
                {
                    if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(entrada) < IdadeMaxima) continue;
                    try
                    {
                        if (Directory.Exists(entrada)) Directory.Delete(entrada, recursive: true);
                        else File.Delete(entrada);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
        }
    }
}
