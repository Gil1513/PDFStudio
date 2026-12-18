namespace PDFStudio.Mobile.Recursos;

/// <summary>Pequenas peças de tela montadas em código (listas de valores, grupos com divisórias), no visual de telas.html.</summary>
internal static class Construtor
{
    /// <summary>Título de um grupo ("Aparência", "Arquivo"…).</summary>
    public static Label Rotulo(string texto)
    {
        var rotulo = new Label { Text = texto, FontSize = 13, FontAttributes = FontAttributes.Bold, Margin = new Thickness(4, 12, 0, 0) };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "TextoSuave");
        SemanticProperties.SetHeadingLevel(rotulo, SemanticHeadingLevel.Level2);
        return rotulo;
    }

    /// <summary>Cartão com as linhas dentro, separadas por uma divisória fina.</summary>
    public static Border Grupo(IEnumerable<View> linhas)
    {
        var pilha = new VerticalStackLayout { Spacing = 0 };
        bool primeira = true;
        foreach (var linha in linhas)
        {
            if (!primeira)
            {
                var divisoria = new BoxView { HeightRequest = 1, Margin = new Thickness(16, 0, 0, 0) };
                TemaCor.Aplicar(divisoria, BoxView.ColorProperty, "Borda");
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
        TemaCor.Aplicar(cartao, Border.BackgroundColorProperty, "Superficie");
        TemaCor.Aplicar(cartao, Border.StrokeProperty, "Borda");
        return cartao;
    }

    /// <summary>Linha "rótulo pequeno em cima, valor embaixo". Valor vazio mostra "Não informado".</summary>
    public static View LinhaValor(string rotulo, string? valor, string? corValor = null)
    {
        bool vazio = string.IsNullOrWhiteSpace(valor);
        var legenda = new Label { Text = rotulo, FontSize = 13 };
        TemaCor.Aplicar(legenda, Label.TextColorProperty, "TextoSuave");
        var texto = new Label { Text = vazio ? "Não informado" : valor, FontSize = 16, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(texto, Label.TextColorProperty, vazio ? "TextoSuave" : corValor ?? "Texto");
        var linha = new VerticalStackLayout { Padding = new Thickness(16, 10), Spacing = 2, Children = { legenda, texto } };
        SemanticProperties.SetDescription(linha, $"{rotulo}: {(vazio ? "não informado" : valor)}");
        return linha;
    }

    /// <summary>Uma frase solta (estado vazio, aviso).</summary>
    public static Label Frase(string texto)
    {
        var frase = new Label { Text = texto, FontSize = 16, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(24, 48) };
        TemaCor.Aplicar(frase, Label.TextColorProperty, "TextoSuave");
        return frase;
    }
}
