using Android.App;
using Android.Content;
using Android.Provider;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>
/// O certificado (.pfx / .p12) que a pessoa usa para assinar: o seletor do Android copia o arquivo para a pasta privada do app
/// e o nome da última cópia fica em <see cref="Preferences"/>. A senha do certificado <b>nunca</b> é guardada.
/// </summary>
internal static class Certificados
{
    private const string ChaveUltimo = "assinar.ultimo_pfx";
    private const string ChaveConfiaveis = "assinar.confiaveis";

    private static string Pasta => Path.Combine(FileSystem.AppDataDirectory, "certificados");

    /// <summary>O último certificado escolhido, se o arquivo ainda existe.</summary>
    public static string? Ultimo
    {
        get
        {
            string nome = Preferences.Get(ChaveUltimo, "");
            if (nome.Length == 0) return null;
            string caminho = Path.Combine(Pasta, nome);
            return File.Exists(caminho) ? caminho : null;
        }
    }

    /// <summary>Abre o seletor de arquivos do Android e guarda uma cópia do que a pessoa escolheu. Null = cancelou.</summary>
    public static async Task<string?> EscolherAsync()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        // Muitos aparelhos não conhecem a extensão .pfx e dão um tipo genérico: por isso aceita qualquer arquivo.
        intent.PutExtra(Intent.ExtraMimeTypes, new[] { "application/x-pkcs12", "application/pkcs12", "application/octet-stream", "application/x-x509-ca-cert" });
        var (codigo, dados) = await ActivityResults.StartAsync(intent);
        if (codigo != Result.Ok || dados?.Data is not { } uri) return null;

        var resolver = Android.App.Application.Context.ContentResolver ?? throw new IOException("Sem acesso aos arquivos do aparelho.");
        string nome = "certificado.pfx";
        try
        {
            using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            if (cursor is not null && cursor.MoveToFirst() && cursor.GetString(0) is { Length: > 0 } n) nome = n;
        }
        catch (Exception) { /* fica o nome padrão */ }

        string destino = NovoNome(nome);
        await using (var entrada = resolver.OpenInputStream(uri) ?? throw new IOException("Não foi possível ler este arquivo."))
        await using (var saida = File.Create(destino))
            await entrada.CopyToAsync(saida);
        Lembrar(destino);
        return destino;
    }

    /// <summary>Guarda no app uma cópia de um .pfx que já está no aparelho (certificado recém-criado) e a lembra como a última usada.</summary>
    public static string Guardar(string origem, string nome)
    {
        string destino = NovoNome(nome);
        File.Copy(origem, destino, overwrite: true);
        Lembrar(destino);
        return destino;
    }

    /// <summary>Apaga a cópia do certificado guardada no app.</summary>
    public static void Esquecer()
    {
        try
        {
            if (Directory.Exists(Pasta)) Directory.Delete(Pasta, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Preferences.Remove(ChaveUltimo);
    }

    private static string NovoNome(string nome)
    {
        Directory.CreateDirectory(Pasta);
        string limpo = Resultados.NomeSeguro(nome);
        return Path.Combine(Pasta, limpo);
    }

    private static void Lembrar(string caminho) => Preferences.Set(ChaveUltimo, Path.GetFileName(caminho));

    // ------------------------------------------------------------------ "confiar neste certificado" (só vale neste aparelho)

    public static bool Confiavel(string? sha256) =>
        sha256 is not null && Preferences.Get(ChaveConfiaveis, "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Contains(sha256, StringComparer.OrdinalIgnoreCase);

    public static void DefinirConfianca(string sha256, bool confiar)
    {
        var lista = Preferences.Get(ChaveConfiaveis, "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        lista.RemoveAll(x => string.Equals(x, sha256, StringComparison.OrdinalIgnoreCase));
        if (confiar) lista.Add(sha256);
        Preferences.Set(ChaveConfiaveis, string.Join(';', lista));
    }
}
