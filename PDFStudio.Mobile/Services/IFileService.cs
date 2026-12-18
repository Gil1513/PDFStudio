namespace PDFStudio.Mobile.Services;

/// <summary>Escolher e importar arquivos. Tudo vira uma cópia local legível, com o nome original.</summary>
/// <remarks>Interface parcial: cada frente acrescenta os seus membros em IFileService.&lt;Parte&gt;.cs e os implementa em
/// AndroidFileService.&lt;Parte&gt;.cs, sem editar este arquivo.</remarks>
public partial interface IFileService
{
    /// <summary>Mostra o seletor do Android (só PDF). Devolve o caminho da cópia, ou null se o usuário cancelou.</summary>
    Task<string?> PickPdfAsync();

    /// <summary>Copia o conteúdo de um content:// (ex.: "Abrir com" vindo de outro app) e devolve o caminho da cópia.</summary>
    Task<string> ImportAsync(Android.Net.Uri uri);

    /// <summary>De onde veio a cópia local (o content:// do "Abrir com" ou do seletor), ou null se não se sabe.
    /// Só vale enquanto o app está aberto; quem guardar entre aberturas guarda por conta própria.</summary>
    Android.Net.Uri? OriginOf(string localPath);
}
