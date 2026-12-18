using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Frentes;

/// <summary>
/// Frente F (onda 2): converter (imagem→PDF, PDF→imagem, PDF→Word) e comprimir. As ferramentas do menu "⋮" do visualizador
/// (Comprimir 50, Converter em imagens 51, Converter em Word 52) trabalham sobre o documento aberto; as mesmas ferramentas na aba
/// Ferramentas pedem um PDF e criam arquivos novos. Só esta frente edita este arquivo.
/// </summary>
public static class FrenteConverter
{
    public static void Registrar(IServiceCollection services)
    {
        ViewerActions.Add(new("Comprimir", 50, host => Comprimir.AbrirAsync(host.Page, DoVisualizador(host))));
        ViewerActions.Add(new("Converter em imagens", 51, host => PdfParaImagens.AbrirAsync(host.Page, DoVisualizador(host))));
        ViewerActions.Add(new("Converter em Word", 52, host => PdfParaWord.AbrirAsync(host.Page, DoVisualizador(host))));
    }

    private static Fonte DoVisualizador(IViewerHost host) => new(host.CurrentFile, host.DisplayName, host, host.CurrentPage);

    // ---- usados pela aba Ferramentas (Pages/FerramentasPage), que escolhe o PDF antes ----

    internal static Task ComprimirArquivoAsync(Page origem, string caminho) => Comprimir.AbrirAsync(origem, DoArquivo(caminho));

    internal static Task ConverterEmImagensAsync(Page origem, string caminho) => PdfParaImagens.AbrirAsync(origem, DoArquivo(caminho));

    internal static Task ConverterEmWordAsync(Page origem, string caminho) => PdfParaWord.AbrirAsync(origem, DoArquivo(caminho));

    private static Fonte DoArquivo(string caminho) => new(caminho, Path.GetFileName(caminho), null, 0);
}
