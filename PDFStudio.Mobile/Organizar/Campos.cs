using System.Globalization;
using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Organizar;

/// <summary>Peças de tela montadas em código para as telas e folhas de Organizar, Juntar e Dividir (cores só pelo tema).</summary>
internal static class Campos
{
    public static Label Rotulo(string texto)
    {
        var rotulo = new Label { Text = texto, FontSize = 13, FontAttributes = FontAttributes.Bold, Margin = new Thickness(0, 12, 0, 4) };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "TextoSuave");
        return rotulo;
    }

    public static Label Texto(string texto, double tamanho = 15, string cor = "Texto")
    {
        var label = new Label { Text = texto, FontSize = tamanho, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(label, Label.TextColorProperty, cor);
        return label;
    }

    /// <summary>Caixa de texto de uma linha com borda do tema.</summary>
    public static (Border Caixa, Entry Entrada) Entrada(string? valor, string? dica, Keyboard? teclado = null)
    {
        var entrada = new Entry
        {
            Text = valor,
            Placeholder = dica,
            Keyboard = teclado ?? Keyboard.Default,
            FontSize = 16,
            BackgroundColor = Colors.Transparent,
            VerticalOptions = LayoutOptions.Center,
        };
        entrada.Focused += (_, _) => entrada.Dispatcher.Dispatch(() => { entrada.CursorPosition = 0; entrada.SelectionLength = entrada.Text?.Length ?? 0; });
        TemaCor.Aplicar(entrada, Entry.TextColorProperty, "Texto");
        TemaCor.Aplicar(entrada, Entry.PlaceholderColorProperty, "TextoSuave");
        var caixa = new Border
        {
            StrokeThickness = 1,
            Padding = new Thickness(12, 0),
            HeightRequest = 48,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) },
            Content = entrada,
        };
        TemaCor.Aplicar(caixa, Border.StrokeProperty, "Borda");
        return (caixa, entrada);
    }

    public static Button Botao(string texto, bool primario)
    {
        var botao = new Button { Text = texto };
        botao.Style = (Style)Application.Current!.Resources[primario ? "BotaoPrimario" : "BotaoSecundario"];
        return botao;
    }

    /// <summary>Número com vírgula ou ponto ("2,5" ou "2.5"). Vazio vale <paramref name="padrao"/>.</summary>
    public static bool LerNumero(string? texto, out double valor, double? padrao = null)
    {
        valor = 0;
        string t = (texto ?? "").Trim().Replace(',', '.');
        if (t.Length == 0 && padrao is { } p) { valor = p; return true; }
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out valor) && double.IsFinite(valor);
    }

    public static bool LerInteiro(string? texto, out int valor) =>
        int.TryParse((texto ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out valor);

    /// <summary>Páginas (índices de 0) como intervalos: "2-4, 7".</summary>
    public static string Faixas(IEnumerable<int> indices)
    {
        var ordenados = indices.Distinct().OrderBy(i => i).ToList();
        var grupos = new List<int[]>();
        int inicio = 0;
        for (int k = 1; k <= ordenados.Count; k++)
        {
            if (k == ordenados.Count || ordenados[k] != ordenados[k - 1] + 1)
            {
                grupos.Add(ordenados.GetRange(inicio, k - inicio).ToArray());
                inicio = k;
            }
        }
        return PageRanges.Format(grupos);
    }

    /// <summary>Texto seguro para nome de arquivo (sem vírgulas e barras).</summary>
    public static string NomeBase(string? nome)
    {
        string b = Path.GetFileNameWithoutExtension(Services.Resultados.NomeSeguro(nome));
        return string.IsNullOrWhiteSpace(b) ? "documento" : b;
    }

    public static bool TemSenha(string arquivo)
    {
        try { return PdfPasswords.Inspect(arquivo) == PasswordState.OpenPassword; }
        catch (Exception) { return false; }
    }

    public const string AvisoSenha = "Este PDF tem senha. Abra-o no PDF Studio primeiro.";
}

/// <summary>Lista de opções em que só uma fica marcada (rádio): cada linha tem 48 dp de altura.</summary>
internal sealed class Escolha : VerticalStackLayout
{
    private readonly List<(Grid Linha, Icone Marca)> _linhas = [];

    public int Selecionado { get; private set; }

    public event Action<int>? Mudou;

    public Escolha(IReadOnlyList<string> opcoes, int inicial = 0)
    {
        Spacing = 0;
        Selecionado = inicial;
        for (int i = 0; i < opcoes.Count; i++)
        {
            int indice = i;
            var marca = new Icone { Nome = "check", HorizontalOptions = LayoutOptions.End };
            TemaCor.Aplicar(marca, Icone.CorProperty, "Acao");
            var linha = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(24)], MinimumHeightRequest = 48, BackgroundColor = Colors.Transparent };
            var texto = Campos.Texto(opcoes[i], 15);
            texto.VerticalOptions = LayoutOptions.Center;
            linha.Add(texto, 0);
            linha.Add(marca, 1);
            SemanticProperties.SetDescription(linha, opcoes[i]);
            var toque = new TapGestureRecognizer();
            toque.Tapped += (_, _) => Marcar(indice, true);
            linha.GestureRecognizers.Add(toque);
            _linhas.Add((linha, marca));
            Add(linha);
        }
        Marcar(inicial, false);
    }

    public void Marcar(int indice, bool avisar)
    {
        Selecionado = indice;
        for (int i = 0; i < _linhas.Count; i++)
        {
            _linhas[i].Marca.IsVisible = i == indice;
            SemanticProperties.SetHint(_linhas[i].Linha, i == indice ? "Selecionado" : null);
        }
        if (avisar) Mudou?.Invoke(indice);
    }
}
