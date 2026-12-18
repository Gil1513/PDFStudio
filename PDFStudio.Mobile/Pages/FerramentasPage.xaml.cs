using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Pages;

/// <summary>
/// Aba Ferramentas: a lista de ferramentas por verbo, como em telas.html. Nenhuma funciona ainda neste app, então cada uma
/// mostra o aviso "Chega numa próxima versão." (sem pedir o PDF antes: não adianta escolher um arquivo para nada).
/// Quando uma ferramenta passar a existir, ela troca o aviso pela escolha do PDF (IFileService.PickPdfAsync) e a ação.
/// </summary>
public partial class FerramentasPage : ContentPage
{
    public FerramentasPage() => InitializeComponent();

    private async void OnFerramenta(object? sender, EventArgs e)
    {
        string nome = (sender as LinhaAcao)?.Texto ?? "Ferramenta";
        await DisplayAlertAsync(nome, "Chega numa próxima versão.", "OK");
    }
}
