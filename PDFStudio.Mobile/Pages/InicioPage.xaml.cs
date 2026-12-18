using System.Collections.ObjectModel;
using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Pages;

public partial class InicioPage : ContentPage
{
    private readonly Acervo _acervo;
    private readonly Miniaturas _miniaturas;
    private readonly AcoesDocumento _acoes;
    private CancellationTokenSource? _carga;

    public InicioPage(IFileService arquivos, Acervo acervo, Miniaturas miniaturas)
    {
        _acervo = acervo;
        _miniaturas = miniaturas;
        _acoes = new AcoesDocumento(acervo, arquivos);
        InitializeComponent();
        Lista.ItemTemplate = new DataTemplate(() => new LinhaDocumento(Abrir, Menu, Estrela));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Navegacao.ProcessarPendenteAsync(); // "Abrir com" que chegou antes de a tela existir
        await RecarregarAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _carga?.Cancel();
    }

    private async Task RecarregarAsync()
    {
        _carga?.Cancel();
        var carga = _carga = new CancellationTokenSource();

        // Disco fora da tela principal: tira da lista o que sumiu e monta as linhas.
        (List<string> sumidos, List<ItemDocumento> itens) = await Task.Run(() => (_acervo.RemoverAusentes(), _acervo.ListarRecentes()));
        if (carga.IsCancellationRequested) return;

        Lista.ItemsSource = new ObservableCollection<ItemDocumento>(itens);
        Lista.IsVisible = itens.Count > 0;
        Vazio.IsVisible = itens.Count == 0;
        if (sumidos.Count == 1) Aviso.Mostrar($"{sumidos[0]} não está mais no aparelho e saiu da lista.");
        else if (sumidos.Count > 1) Aviso.Mostrar($"{sumidos.Count} arquivos não estão mais no aparelho e saíram da lista.");

        await _miniaturas.CarregarAsync(itens, carga.Token);
    }

    private async void Abrir(ItemDocumento item)
    {
        if (!await _acoes.AbrirAsync(item, Aviso.Mostrar)) await RecarregarAsync();
    }

    private async void Menu(ItemDocumento item)
    {
        if (await _acoes.MenuAsync(this, item, Aviso.Mostrar)) await RecarregarAsync();
    }

    private async void Estrela(ItemDocumento item)
    {
        _acoes.AlternarFavorito(item);
        await RecarregarAsync(); // favoritos vão para o topo
    }

    private async void OnAbrirPdf(object? sender, TappedEventArgs e) => await _acoes.AbrirDoAparelhoAsync(this);

    private async void OnEscanear(object? sender, TappedEventArgs e)
    {
        try
        {
            await Converter.ImagensParaPdf.CriarDeImagensAsync(this, camera: true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Escanear com a câmera", "Não foi possível abrir a câmera. Tente de novo.", "OK");
        }
    }

    private async void OnConfiguracoes(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("configuracoes");
}
