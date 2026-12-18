using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Pages;

public partial class InicioPage : ContentPage
{
    private readonly IFileService _arquivos;
    private bool _abrindo;

    public InicioPage(IFileService arquivos)
    {
        _arquivos = arquivos;
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Navegacao.ProcessarPendenteAsync(); // "Abrir com" que chegou antes de a tela existir
    }

    private async void OnAbrirPdf(object? sender, TappedEventArgs e)
    {
        if (_abrindo) return;
        _abrindo = true;
        try
        {
            string? caminho = await _arquivos.PickPdfAsync();
            if (caminho is not null) await Navegacao.AbrirVisualizadorAsync(caminho);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível abrir",
                "O arquivo não pôde ser lido. Confira se ele ainda existe e tente de novo.", "OK");
        }
        finally
        {
            _abrindo = false;
        }
    }

    private async void OnConfiguracoes(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("configuracoes");
}
