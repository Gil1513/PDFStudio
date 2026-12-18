using Android.App;
using Android.Content;
using Android.Provider;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Services;

public sealed partial class AndroidFileService : IFileService
{
    public Android.Net.Uri? OriginOf(string localPath) =>
        OrigensStore.Obter(localPath) is { } uri ? Android.Net.Uri.Parse(uri) : null;

    /// <summary>Anota de onde veio uma cópia local (para "Salvar" de volta no lugar original quando houver permissão).
    /// A anotação é gravada em disco: continua valendo depois de fechar e abrir o app.</summary>
    internal static void RegistrarOrigem(string localPath, Android.Net.Uri uri) =>
        OrigensStore.Definir(localPath, uri.ToString()!);

    /// <summary>Pasta onde ficam as cópias dos arquivos abertos (uma subpasta por documento), fora do cache.</summary>
    public static string PastaAbertos => Acervo.Pasta;

    /// <summary>Mostra o seletor de documentos do Android (só PDF), com permissão que dura entre aberturas do app.</summary>
    public async Task<string?> PickPdfAsync()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/pdf");
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantPersistableUriPermission);

        var (codigo, dados) = await ActivityResults.StartAsync(intent);
        if (codigo != Result.Ok || dados?.Data is not { } uri) return null;

        GuardarPermissao(uri, dados.Flags);
        return await ImportAsync(uri);
    }

    public async Task<string> ImportAsync(Android.Net.Uri uri)
    {
        var contexto = Android.App.Application.Context;
        var resolver = contexto.ContentResolver ?? throw new IOException("Sem acesso ao arquivo.");
        string endereco = uri.ToString()!;
        // Abriu de novo o mesmo arquivo: atualiza a cópia que já existe (mantém estrela e última página) em vez de duplicar.
        string? existente = OrigensStore.CopiaDe(endereco);

        await using var origem = resolver.OpenInputStream(uri) ?? throw new IOException("Não foi possível ler o arquivo.");
        string copia = await CopiarAsync(origem, NomeDe(resolver, uri), existente);
        RegistrarOrigem(copia, uri);
        return copia;
    }

    /// <summary>Pede ao Android para lembrar a permissão (leitura e, se concedida, escrita) depois de fechar o app.</summary>
    private static void GuardarPermissao(Android.Net.Uri uri, ActivityFlags concedidas)
    {
        var resolver = Android.App.Application.Context.ContentResolver;
        if (resolver is null) return;
        var leituraEscrita = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;
        var flags = concedidas & leituraEscrita;
        if (flags == 0) flags = ActivityFlags.GrantReadUriPermission;
        try
        {
            resolver.TakePersistableUriPermission(uri, flags);
        }
        catch (Java.Lang.Exception) when (flags != ActivityFlags.GrantReadUriPermission)
        {
            try { resolver.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission); }
            catch (Java.Lang.Exception) { /* o provedor não oferece permissão duradoura: vale só enquanto o app está aberto */ }
        }
        catch (Java.Lang.Exception) { }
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

    private static async Task<string> CopiarAsync(Stream origem, string nomeOriginal, string? substituir)
    {
        string destino = substituir ?? NovoDestino(nomeOriginal);
        string temp = destino + ".novo";
        try
        {
            await using (var saida = File.Create(temp))
                await origem.CopyToAsync(saida);
            File.Move(temp, destino, overwrite: true);
        }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { }
            if (substituir is null) ApagarPasta(Path.GetDirectoryName(destino));
            throw;
        }
        return destino;
    }

    private static string NovoDestino(string nomeOriginal)
    {
        string pasta = Path.Combine(PastaAbertos, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        return Path.Combine(pasta, NomeSeguro(nomeOriginal));
    }

    private static void ApagarPasta(string? pasta)
    {
        try { if (pasta is not null && Directory.Exists(pasta)) Directory.Delete(pasta, recursive: true); }
        catch (IOException) { }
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

    /// <summary>Ao iniciar: apaga cópias da biblioteca que não estão nos recentes e têm mais de 7 dias, e as cópias legíveis
    /// temporárias com mais de 7 dias (e a pasta antiga no cache, de versões anteriores).</summary>
    public static void LimparAntigos()
    {
        Acervo.LimparAntigos();
        ApagarPasta(Path.Combine(FileSystem.CacheDirectory, "abertos"));
        try
        {
            string raiz = DocumentPreparer.PastaCopias;
            if (!Directory.Exists(raiz)) return;
            foreach (string entrada in Directory.EnumerateFileSystemEntries(raiz))
            {
                if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(entrada) < TimeSpan.FromDays(7)) continue;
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
