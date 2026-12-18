using PDFStudio.Mobile.Controls;

namespace PDFStudio.Mobile.Converter;

/// <summary>Pequenas peças de tela montadas em código para as folhas de conversão, no visual de telas.html (cores só por chave do tema).</summary>
internal static class Montagem
{
    private static Color Cor(string chave)
    {
        Application.Current!.Resources.TryGetValue(chave, out var valor);
        return (Color)(valor ?? throw new KeyNotFoundException($"Cor de tema '{chave}' não existe."));
    }

    /// <summary>Liga a cor da propriedade à chave do tema (Texto, Superficie...): troca sozinha entre claro e escuro.</summary>
    public static void Tema(BindableObject alvo, BindableProperty propriedade, string chave) =>
        alvo.SetAppThemeColor(propriedade, Cor(chave + "Claro"), Cor(chave + "Escuro"));

    public static Style Estilo(string chave)
    {
        Application.Current!.Resources.TryGetValue(chave, out var valor);
        return (Style)valor!;
    }

    public static Label Rotulo(string texto)
    {
        var rotulo = new Label { Text = texto, FontSize = 13, FontAttributes = FontAttributes.Bold, Margin = new Thickness(4, 12, 0, 0) };
        Tema(rotulo, Label.TextColorProperty, "TextoSuave");
        SemanticProperties.SetHeadingLevel(rotulo, SemanticHeadingLevel.Level2);
        return rotulo;
    }

    public static Label Legenda(string texto, string cor = "TextoSuave")
    {
        var legenda = new Label { Text = texto, Style = Estilo("Legenda"), LineBreakMode = LineBreakMode.WordWrap };
        Tema(legenda, Label.TextColorProperty, cor);
        return legenda;
    }

    public static Button Botao(string texto, bool primario)
    {
        var botao = new Button { Text = texto, Style = Estilo(primario ? "BotaoPrimario" : "BotaoSecundario") };
        SemanticProperties.SetDescription(botao, texto);
        return botao;
    }

    /// <summary>Cartão com as linhas dentro, separadas por uma divisória fina.</summary>
    public static Border Cartao(IEnumerable<View> linhas)
    {
        var pilha = new VerticalStackLayout { Spacing = 0 };
        bool primeira = true;
        foreach (var linha in linhas)
        {
            if (!primeira)
            {
                var divisoria = new BoxView { HeightRequest = 1, Margin = new Thickness(16, 0, 0, 0) };
                Tema(divisoria, BoxView.ColorProperty, "Borda");
                pilha.Add(divisoria);
            }
            pilha.Add(linha);
            primeira = false;
        }
        var cartao = new Border
        {
            StrokeThickness = 1,
            Padding = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = pilha,
        };
        Tema(cartao, Border.BackgroundColorProperty, "Superficie");
        Tema(cartao, Border.StrokeProperty, "Borda");
        return cartao;
    }

    /// <summary>Seta de "subir"/"descer" (chevron de traço), na cor de texto do tema.</summary>
    public static View Chevron(bool paraCima)
    {
        var linha = new Microsoft.Maui.Controls.Shapes.Polyline
        {
            Points = paraCima ? [new Point(0, 9), new Point(9, 0), new Point(18, 9)] : [new Point(0, 0), new Point(9, 9), new Point(18, 0)],
            StrokeThickness = 2.4,
            StrokeLineCap = Microsoft.Maui.Controls.Shapes.PenLineCap.Round,
            StrokeLineJoin = Microsoft.Maui.Controls.Shapes.PenLineJoin.Round,
            WidthRequest = 18,
            HeightRequest = 9,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true,
        };
        linha.SetAppTheme(Microsoft.Maui.Controls.Shapes.Shape.StrokeProperty,
            new SolidColorBrush(Cor("TextoClaro")), new SolidColorBrush(Cor("TextoEscuro")));
        return linha;
    }

    public static Icone Ico(string nome, string cor, double tamanho = 24)
    {
        var icone = new Icone { Nome = nome, WidthRequest = tamanho, HeightRequest = tamanho };
        Tema(icone, Icone.CorProperty, cor);
        return icone;
    }
}

/// <summary>Uma lista de escolhas em que só uma vale (como botões de opção), em cartão: o item marcado fica destacado e com "✓".</summary>
internal sealed class GrupoEscolha : ContentView
{
    private readonly List<(Grid Linha, Icone Marca)> _linhas = [];

    public int Selecionado { get; private set; }

    public event EventHandler? Mudou;

    /// <param name="extra">Um campo opcional por linha (ex.: o intervalo de páginas), mostrado debaixo do texto.</param>
    public GrupoEscolha(IReadOnlyList<(string Titulo, string? Detalhe)> itens, int inicial, Func<int, View?>? extra = null)
    {
        var linhas = new List<View>();
        for (int i = 0; i < itens.Count; i++)
        {
            int indice = i;
            var textos = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
            var titulo = new Label { Text = itens[i].Titulo, Style = Montagem.Estilo("Corpo") };
            Montagem.Tema(titulo, Label.TextColorProperty, "Texto");
            textos.Add(titulo);
            if (itens[i].Detalhe is { Length: > 0 } detalhe) textos.Add(Montagem.Legenda(detalhe));
            if (extra?.Invoke(i) is { } campo) textos.Add(campo);

            var marca = Montagem.Ico("check", "Acao");
            var linha = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], MinimumHeightRequest = 56, Padding = new Thickness(16, 8) };
            linha.Add(textos);
            linha.Add(marca, 1);
            var toque = new TapGestureRecognizer();
            toque.Tapped += (_, _) => Escolher(indice);
            linha.GestureRecognizers.Add(toque);
            _linhas.Add((linha, marca));
            linhas.Add(linha);
        }
        Content = Montagem.Cartao(linhas);
        Selecionado = Math.Clamp(inicial, 0, Math.Max(0, itens.Count - 1));
        Atualizar(itens);
        _itens = itens;
    }

    private readonly IReadOnlyList<(string Titulo, string? Detalhe)> _itens;

    public void Escolher(int indice)
    {
        if (indice == Selecionado) return;
        Selecionado = indice;
        Atualizar(_itens);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    private void Atualizar(IReadOnlyList<(string Titulo, string? Detalhe)> itens)
    {
        for (int i = 0; i < _linhas.Count; i++)
        {
            var (linha, marca) = _linhas[i];
            bool ligada = i == Selecionado;
            marca.IsVisible = ligada;
            if (ligada)
            {
                Montagem.Tema(linha, VisualElement.BackgroundColorProperty, "AcaoSuave");
            }
            else
            {
                linha.SetAppThemeColor(VisualElement.BackgroundColorProperty, Colors.Transparent, Colors.Transparent);
            }
            string detalhe = string.IsNullOrEmpty(itens[i].Detalhe) ? "" : ". " + itens[i].Detalhe;
            SemanticProperties.SetDescription(linha, $"{itens[i].Titulo}{detalhe}");
            SemanticProperties.SetHint(linha, ligada ? "Selecionado" : "Toque para escolher");
        }
    }
}
