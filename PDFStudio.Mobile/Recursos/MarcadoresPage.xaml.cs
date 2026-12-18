using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Recursos;

/// <summary>Sumário do PDF (marcadores) em árvore, com recuo por nível. Tocar num marcador leva à página dele.</summary>
public partial class MarcadoresPage : ContentPage
{
    private readonly IViewerHost _host;
    private readonly List<Bookmark> _marcadores;
    private readonly int _paginaAntes;
    private bool _foiParaMarcador;

    public MarcadoresPage(IViewerHost host, List<Bookmark> marcadores)
    {
        InitializeComponent();
        _host = host;
        _marcadores = marcadores;
        _paginaAntes = host.CurrentPage;
        Disappearing += async (_, _) =>
        {
            if (_foiParaMarcador) return;
            await Task.Delay(250);
            await _host.GoToPageAsync(_paginaAntes);
        };
        Carregando.IsRunning = false;
        Carregando.IsVisible = false;
        Montar();
    }

    private void Montar()
    {
        var linhas = new List<View>();
        void Percorrer(IEnumerable<Bookmark> lista, int nivel)
        {
            foreach (var m in lista)
            {
                linhas.Add(Linha(m, nivel));
                Percorrer(m.Children, nivel + 1);
            }
        }
        Percorrer(_marcadores, 0);
        Conteudo.Add(Construtor.Grupo(linhas));
    }

    private View Linha(Bookmark marcador, int nivel)
    {
        string titulo = string.IsNullOrWhiteSpace(marcador.Title) ? "Sem título" : marcador.Title.Trim();
        var texto = new Label
        {
            Text = titulo,
            FontSize = 16,
            FontAttributes = nivel == 0 ? FontAttributes.Bold : FontAttributes.None,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TemaCor.Aplicar(texto, Label.TextColorProperty, marcador.Page is null ? "TextoSuave" : "Texto");
        var pagina = new Label { Text = marcador.Page is { } p ? (p + 1).ToString() : "", FontSize = 13, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(12, 0, 0, 0) };
        TemaCor.Aplicar(pagina, Label.TextColorProperty, "TextoSuave");
        var linha = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            MinimumHeightRequest = 52,
            Padding = new Thickness(16 + 20 * Math.Min(nivel, 6), 8, 16, 8),
            BackgroundColor = Colors.Transparent,
        };
        linha.Add(texto);
        linha.Add(pagina, 1);
        SemanticProperties.SetDescription(linha, marcador.Page is { } n ? $"{titulo}, página {n + 1}" : $"{titulo}, sem página");
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await IrAsync(marcador);
        linha.GestureRecognizers.Add(toque);
        return linha;
    }

    private async Task IrAsync(Bookmark marcador)
    {
        if (marcador.Page is not { } pagina)
        {
            _host.ShowMessage("Este marcador não leva a uma página do documento.");
            return;
        }
        _foiParaMarcador = true;
        await Navigation.PopModalAsync();
        await Task.Delay(250);
        await _host.GoToPageAsync(Math.Clamp(pagina, 0, Math.Max(0, _host.PageCount - 1)));
    }

    private async void OnVoltar(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}
