using Android.App;
using Android.Content;

namespace PDFStudio.Mobile.Services;

public sealed partial class AndroidFileService
{
    public async Task<bool> GravarNaOrigemAsync(string copiaLocal, string arquivo)
    {
        var uri = OriginOf(copiaLocal);
        if (uri is null) return false;
        var resolver = Android.App.Application.Context.ContentResolver;
        if (resolver is null) return false;

        Stream? saida;
        try
        {
            // "wt" apaga o conteúdo antigo ao abrir: só chega aqui se o Android aceitou escrita neste endereço.
            saida = resolver.OpenOutputStream(uri, "wt");
        }
        catch (Exception ex) when (ex is Java.Lang.SecurityException or Java.IO.FileNotFoundException
                                       or Java.Lang.UnsupportedOperationException or Java.Lang.IllegalArgumentException
                                       or UnauthorizedAccessException or FileNotFoundException)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: sem escrita na origem: {ex.Message}");
            return false;
        }
        if (saida is null) return false;

        await using (saida)
        await using (var entrada = File.OpenRead(arquivo))
            await entrada.CopyToAsync(saida);
        return true;
    }

    public async Task<string?> GravarCopiaAsync(string copiaLocal, string nomeSugerido, string arquivo)
    {
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/pdf");
        intent.PutExtra(Intent.ExtraTitle, nomeSugerido);

        var (codigo, dados) = await ActivityResults.StartAsync(intent);
        var uri = dados?.Data;
        if (codigo != Result.Ok || uri is null) return null;

        var resolver = Android.App.Application.Context.ContentResolver ?? throw new IOException("Sem acesso ao arquivo.");
        await using (var saida = resolver.OpenOutputStream(uri, "wt") ?? throw new IOException("Não foi possível gravar neste lugar."))
        await using (var entrada = File.OpenRead(arquivo))
            await entrada.CopyToAsync(saida);
        RegistrarOrigem(copiaLocal, uri);
        return NomeDe(resolver, uri);
    }
}
