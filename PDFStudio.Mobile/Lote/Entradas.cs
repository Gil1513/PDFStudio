using Android.App;
using Android.Content;
using Android.Provider;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Lote;

/// <summary>Um arquivo da lista do Lote: uma cópia local legível (sem senha), com o nome que a pessoa conhece.</summary>
internal sealed record Entrada(string Caminho, string Nome, bool Imagem, long Bytes, int Paginas);

/// <summary>Escolher vários arquivos de uma vez no aparelho e guardar uma cópia de cada um numa pasta temporária do Lote.</summary>
internal static class Entradas
{
    private static string PastaBase => Path.Combine(FileSystem.CacheDirectory, "lote-entradas");

    /// <summary>Uma pasta só desta lista. Pastas com mais de um dia são apagadas (o Android também limpa o cache quando precisa).</summary>
    public static string NovaPasta()
    {
        try
        {
            if (Directory.Exists(PastaBase))
                foreach (string antiga in Directory.EnumerateDirectories(PastaBase))
                    if (DateTime.UtcNow - Directory.GetCreationTimeUtc(antiga) > TimeSpan.FromDays(1))
                        Directory.Delete(antiga, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        string pasta = Path.Combine(PastaBase, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    public static void Apagar(string pasta)
    {
        try { if (Directory.Exists(pasta)) Directory.Delete(pasta, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Abre o seletor do Android com várias escolhas (<c>ACTION_OPEN_DOCUMENT</c> + <c>EXTRA_ALLOW_MULTIPLE</c>) e copia cada arquivo para
    /// uma subpasta de <paramref name="pasta"/>. Devolve (caminho da cópia, nome original); vazio se a pessoa cancelou.
    /// </summary>
    public static async Task<List<(string Caminho, string Nome)>> EscolherAsync(bool imagens, string pasta)
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType(imagens ? "image/*" : "application/pdf");
        intent.PutExtra(Intent.ExtraAllowMultiple, true);

        var (codigo, dados) = await ActivityResults.StartAsync(intent);
        var enderecos = new List<Android.Net.Uri>();
        if (codigo == Result.Ok && dados is not null)
        {
            if (dados.ClipData is { } clipe)
                for (int i = 0; i < clipe.ItemCount; i++)
                    if (clipe.GetItemAt(i)?.Uri is { } uri) enderecos.Add(uri);
            if (enderecos.Count == 0 && dados.Data is { } um) enderecos.Add(um);
        }

        var copias = new List<(string, string)>();
        var resolver = Android.App.Application.Context.ContentResolver ?? throw new IOException("Sem acesso aos arquivos do aparelho.");
        foreach (var uri in enderecos)
        {
            string nome = Resultados.NomeSeguro(NomeDe(resolver, uri) ?? (imagens ? "imagem.jpg" : "documento.pdf"));
            string tipo = resolver.GetType(uri) ?? "";
            if (imagens) nome = ComExtensaoDeImagem(nome, tipo);
            else if (!nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) nome += ".pdf";

            string subpasta = Path.Combine(pasta, Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(subpasta);
            string destino = Path.Combine(subpasta, nome);
            await using (var entrada = resolver.OpenInputStream(uri) ?? throw new IOException("Não foi possível ler o arquivo."))
            await using (var saida = File.Create(destino))
                await entrada.CopyToAsync(saida);

            // O Core só põe PNG e JPG em PDF: as outras fotos (HEIC, WebP...) viram JPG já aqui.
            if (imagens && !PDFStudio.Core.ImagesToPdf.Extensions.Contains(Path.GetExtension(destino), StringComparer.OrdinalIgnoreCase))
            {
                string jpg = Path.ChangeExtension(destino, ".jpg");
                await Task.Run(() => ImagensAndroid.ParaJpeg(destino, jpg));
                File.Delete(destino);
                destino = jpg;
                nome = Path.GetFileName(jpg);
            }
            copias.Add((destino, nome));
        }
        return copias;
    }

    private static string ComExtensaoDeImagem(string nome, string tipo)
    {
        if (Path.GetExtension(nome).Length is >= 2 and <= 5) return nome;
        return nome + (tipo.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg");
    }

    private static string? NomeDe(ContentResolver resolver, Android.Net.Uri uri)
    {
        try
        {
            using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            return cursor is not null && cursor.MoveToFirst() ? cursor.GetString(0) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
