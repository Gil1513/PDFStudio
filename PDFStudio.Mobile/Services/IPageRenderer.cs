namespace PDFStudio.Mobile.Services;

/// <summary>Desenha as páginas de um PDF. Hoje o PdfRenderer do Android; a interface permite trocar por PDFium.</summary>
public interface IPageRenderer : IAsyncDisposable
{
    /// <summary>Abre um arquivo local legível (sem senha para abrir).</summary>
    Task OpenAsync(string path, CancellationToken ct = default);

    int PageCount { get; }

    /// <summary>Tamanho da página em pontos PDF (1/72"), já com a rotação da página.</summary>
    SizeF PageSize(int index);

    /// <summary>Desenha a página com a largura pedida (em pixels), sobre fundo branco.</summary>
    Task<ImageSource> RenderAsync(int index, int widthPx, CancellationToken ct = default);
}
