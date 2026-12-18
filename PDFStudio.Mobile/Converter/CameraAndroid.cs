using Android.App;
using Android.Content;
using Android.Provider;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Converter;

/// <summary>
/// Tirar uma foto com o app de câmera do aparelho. O app de câmera grava num arquivo nosso (FileProvider que o MAUI já declara), então
/// o PDF Studio não precisa da permissão CAMERA: quem usa a câmera é o app dela.
/// </summary>
internal static class CameraAndroid
{
    /// <summary>Há algum app de câmera para chamar?</summary>
    public static bool Disponivel()
    {
        var pacotes = Android.App.Application.Context.PackageManager;
        return pacotes is not null && new Intent(MediaStore.ActionImageCapture).ResolveActivity(pacotes) is not null;
    }

    /// <summary>Abre a câmera e devolve o caminho do JPG, ou null se a pessoa cancelou.</summary>
    public static async Task<string?> TirarFotoAsync()
    {
        var contexto = Android.App.Application.Context;
        string pasta = Path.Combine(FileSystem.CacheDirectory, "camera");
        Directory.CreateDirectory(pasta);
        foreach (string velha in Directory.EnumerateFiles(pasta))
            if (DateTime.UtcNow - File.GetCreationTimeUtc(velha) > TimeSpan.FromHours(1)) File.Delete(velha);
        string arquivo = Path.Combine(pasta, $"foto-{Guid.NewGuid():N}.jpg");
        await File.WriteAllBytesAsync(arquivo, []);

        var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(contexto, contexto.PackageName + ".fileProvider", new Java.IO.File(arquivo))
                  ?? throw new IOException("Não foi possível preparar o arquivo da foto.");
        var intent = new Intent(MediaStore.ActionImageCapture);
        intent.PutExtra(MediaStore.ExtraOutput, uri);
        intent.AddFlags(ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantReadUriPermission);
        intent.ClipData = ClipData.NewRawUri("foto", uri);

        var (codigo, _) = await ActivityResults.StartAsync(intent);
        if (codigo != Result.Ok || new FileInfo(arquivo).Length == 0)
        {
            File.Delete(arquivo);
            return null;
        }
        return arquivo;
    }
}
