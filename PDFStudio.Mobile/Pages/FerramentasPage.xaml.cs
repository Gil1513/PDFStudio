using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Frentes;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Pages;

/// <summary>
/// Aba Ferramentas: a lista de ferramentas por verbo, como em telas.html. Comprimir, as três conversões e Fotos em PDF funcionam
/// (o PDF é escolhido aqui e o resultado vira arquivo novo, sem tocar no original). As que ainda não existem mostram o aviso
/// "Chega numa próxima versão.".
/// </summary>
public partial class FerramentasPage : ContentPage
{
    private bool _ocupada;

    public FerramentasPage() => InitializeComponent();

    private async void OnFerramenta(object? sender, EventArgs e)
    {
        if (_ocupada) return;
        string nome = (sender as LinhaAcao)?.Texto ?? "Ferramenta";
        _ocupada = true;
        try
        {
            switch (nome)
            {
                case "PDF em imagens": await ComPdfAsync(FrenteConverter.ConverterEmImagensAsync); break;
                case "PDF em Word": await ComPdfAsync(FrenteConverter.ConverterEmWordAsync); break;
                case "Comprimir": await ComPdfAsync(FrenteConverter.ComprimirArquivoAsync); break;
                case "Fotos em PDF": await ImagensParaPdf.CriarDeImagensAsync(this, camera: false); break;
                case "Juntar PDFs": await Organizar.FerramentasOrganizar.JuntarArquivosAsync(this); break;
                case "Dividir PDF": await Organizar.FerramentasOrganizar.DividirArquivoAsync(this); break;
                case "Lote": await Lote.LotePage.AbrirAsync(this); break;
                default: await DisplayAlertAsync(nome, "Chega numa próxima versão.", "OK"); break;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync(nome, "Não foi possível abrir esta ferramenta. Tente de novo.", "OK");
        }
        finally
        {
            _ocupada = false;
        }
    }

    /// <summary>Pede o PDF ao aparelho (uma cópia local legível) e entrega à ferramenta.</summary>
    private async Task ComPdfAsync(Func<Page, string, Task> ferramenta)
    {
        string? caminho = await IPlatformApplication.Current!.Services.GetRequiredService<IFileService>().PickPdfAsync();
        if (caminho is null) return;
        // PDF com senha: pede a senha e segue com uma cópia sem senha (o resultado sai sem senha).
        string? legivel = await ArquivoComSenha.PrepararAsync(this, caminho);
        if (legivel is null) return;
        await ferramenta(this, legivel);
    }
}
