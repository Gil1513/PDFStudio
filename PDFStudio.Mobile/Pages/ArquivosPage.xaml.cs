using System.Collections.ObjectModel;
using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Pages;

/// <summary>Biblioteca: todos os documentos que o app guarda, com busca pelo nome, ordem e "Abrir do aparelho".</summary>
public partial class ArquivosPage : ContentPage
{
    private enum Ordem { Nome, Data, Tamanho }

    private readonly Acervo _acervo;
    private readonly Miniaturas _miniaturas;
    private readonly AcoesDocumento _acoes;
    private readonly Dictionary<Ordem, (Border Chip, Label Texto)> _chips = [];
    private List<ItemDocumento> _todos = [];
    private Ordem _ordem = Ordem.Data;
    private CancellationTokenSource? _carga;

    public ArquivosPage(IFileService arquivos, Acervo acervo, Miniaturas miniaturas)
    {
        _acervo = acervo;
        _miniaturas = miniaturas;
        _acoes = new AcoesDocumento(acervo, arquivos);
        InitializeComponent();
        Lista.ItemTemplate = new DataTemplate(() => new LinhaDocumento(Abrir, Menu, Estrela));
        CriarChip(Ordem.Nome, "Nome");
        CriarChip(Ordem.Data, "Data");
        CriarChip(Ordem.Tamanho, "Tamanho");
        MarcarChips();
    }

    private void CriarChip(Ordem ordem, string texto)
    {
        var rotulo = new Label { Text = texto, FontSize = 14, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
        var chip = new Border
        {
            HeightRequest = 40, Padding = new Thickness(14, 0), StrokeThickness = 1, Content = rotulo,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 20 },
        };
        SemanticProperties.SetDescription(chip, $"Ordenar por {texto.ToLowerInvariant()}");
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => { _ordem = ordem; MarcarChips(); Mostrar(); };
        chip.GestureRecognizers.Add(toque);
        _chips[ordem] = (chip, rotulo);
        Ordens.Children.Add(chip);
    }

    private void MarcarChips()
    {
        foreach (var (ordem, (chip, texto)) in _chips)
        {
            bool ativa = ordem == _ordem;
            TemaCodigo.Cor(chip, BackgroundColorProperty, ativa ? "AcaoSuave" : "Superficie");
            TemaCodigo.Traco(chip, ativa ? "Acao" : "Borda");
            TemaCodigo.Cor(texto, Label.TextColorProperty, ativa ? "Acao" : "Texto");
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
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
        (List<string> sumidos, List<ItemDocumento> itens) = await Task.Run(() => (_acervo.RemoverAusentes(), _acervo.ListarBiblioteca()));
        if (carga.IsCancellationRequested) return;
        _todos = itens;
        if (sumidos.Count > 0) Aviso.Mostrar(sumidos.Count == 1
            ? $"{sumidos[0]} não está mais no aparelho e saiu da lista."
            : $"{sumidos.Count} arquivos não estão mais no aparelho e saíram da lista.");
        Mostrar();
        await _miniaturas.CarregarAsync(_todos, carga.Token);
    }

    /// <summary>Filtra pelo nome e ordena: nome de A a Z; data e tamanho do maior para o menor.</summary>
    private void Mostrar()
    {
        string busca = (Busca.Text ?? "").Trim();
        IEnumerable<ItemDocumento> itens = _todos;
        if (busca.Length > 0)
            itens = itens.Where(i => i.Nome.Contains(busca, StringComparison.CurrentCultureIgnoreCase));
        itens = _ordem switch
        {
            Ordem.Nome => itens.OrderBy(i => i.Nome, StringComparer.CurrentCultureIgnoreCase),
            Ordem.Tamanho => itens.OrderByDescending(i => i.Tamanho),
            _ => itens.OrderByDescending(i => i.Data),
        };
        var lista = itens.ToList();
        Lista.ItemsSource = new ObservableCollection<ItemDocumento>(lista);
        Lista.IsVisible = lista.Count > 0;
        Vazio.IsVisible = lista.Count == 0;
        if (_todos.Count == 0)
        {
            VazioTitulo.Text = "Nenhum documento guardado";
            VazioTexto.Text = "Os PDFs que você abrir ficam aqui. Toque em \"Abrir do aparelho\" para começar.";
        }
        else
        {
            VazioTitulo.Text = "Nada encontrado";
            VazioTexto.Text = $"Nenhum documento tem \"{busca}\" no nome.";
        }
    }

    private void OnBuscaMudou(object? sender, TextChangedEventArgs e)
    {
        LimparBusca.IsVisible = !string.IsNullOrEmpty(e.NewTextValue);
        Mostrar();
    }

    private void OnLimparBusca(object? sender, TappedEventArgs e) => Busca.Text = "";

    private async void Abrir(ItemDocumento item)
    {
        if (!await _acoes.AbrirAsync(item, Aviso.Mostrar)) await RecarregarAsync();
    }

    private async void Menu(ItemDocumento item)
    {
        if (await _acoes.MenuAsync(this, item, Aviso.Mostrar)) await RecarregarAsync();
    }

    private void Estrela(ItemDocumento item)
    {
        _acoes.AlternarFavorito(item);
        Aviso.Mostrar(item.Favorito ? $"{item.Nome} nos favoritos." : $"{item.Nome} fora dos favoritos.");
    }

    private async void OnAbrirDoAparelho(object? sender, EventArgs e) => await _acoes.AbrirDoAparelhoAsync(this);
}
