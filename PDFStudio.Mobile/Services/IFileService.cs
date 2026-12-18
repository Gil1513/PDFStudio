namespace PDFStudio.Mobile.Services;

/// <summary>Escolher e importar arquivos. Tudo vira uma cópia local legível, com o nome original.</summary>
public interface IFileService
{
    /// <summary>Mostra o seletor do Android (só PDF). Devolve o caminho da cópia, ou null se o usuário cancelou.</summary>
    Task<string?> PickPdfAsync();

    /// <summary>Copia o conteúdo de um content:// (ex.: "Abrir com" vindo de outro app) e devolve o caminho da cópia.</summary>
    Task<string> ImportAsync(Android.Net.Uri uri);
}
