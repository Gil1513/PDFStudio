using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>A folha inferior da tela Organizar: título, campos, mensagem de erro e botões Cancelar / confirmar.</summary>
public sealed partial class OrganizarPage
{
    private Grid _folhaVeu = null!;
    private Border _folha = null!;
    private Label _folhaTitulo = null!, _folhaErro = null!;
    private ContentView _folhaCorpo = null!;
    private Button _folhaOk = null!, _folhaCancelar = null!;
    private TaskCompletionSource<bool>? _folhaTcs;
    private Func<string?>? _folhaValidar;
    private bool _folhaAberta;

    private void ConstruirFolha(Grid raiz)
    {
        _folhaVeu = new Grid { IsVisible = false, BackgroundColor = (Color)Application.Current!.Resources["Veu"] };
        Grid.SetRowSpan(_folhaVeu, 6);

        var fora = new BoxView { Color = Colors.Transparent };
        var tocarFora = new TapGestureRecognizer();
        tocarFora.Tapped += (_, _) => FecharFolha(false);
        fora.GestureRecognizers.Add(tocarFora);
        _folhaVeu.Add(fora);

        _folhaTitulo = new Label { FontSize = 18, FontAttributes = FontAttributes.Bold };
        TemaCor_Texto(_folhaTitulo, "Texto");
        SemanticProperties.SetHeadingLevel(_folhaTitulo, SemanticHeadingLevel.Level2);
        _folhaCorpo = new ContentView();
        _folhaErro = new Label { FontSize = 14, IsVisible = false };
        TemaCor_Texto(_folhaErro, "Perigo");
        _folhaCancelar = Campos.Botao("Cancelar", false);
        _folhaCancelar.Clicked += (_, _) => FecharFolha(false);
        _folhaOk = Campos.Botao("OK", true);
        _folhaOk.Clicked += (_, _) =>
        {
            string? erro = _folhaValidar?.Invoke();
            if (erro is not null)
            {
                _folhaErro.Text = erro;
                _folhaErro.IsVisible = true;
                SemanticProperties.SetDescription(_folhaErro, erro);
                return;
            }
            FecharFolha(true);
        };
        var botoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 12, Margin = new Thickness(0, 12, 0, 0) };
        botoes.Add(_folhaCancelar, 0);
        botoes.Add(_folhaOk, 1);

        var rolagem = new ScrollView { Content = _folhaCorpo };
        _folhaRolagem = rolagem;
        var conteudo = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(20, 20, 20, 16), Children = { _folhaTitulo, rolagem, _folhaErro, botoes } };
        _folha = new Border
        {
            StrokeThickness = 0,
            VerticalOptions = LayoutOptions.End,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(20, 20, 0, 0) },
            Content = conteudo,
        };
        TemaCor.Aplicar(_folha, BackgroundColorProperty, "Superficie");
        _folha.GestureRecognizers.Add(new TapGestureRecognizer()); // toque na folha não fecha
        _folhaVeu.Add(_folha);
        raiz.Add(_folhaVeu);
        raiz.SizeChanged += (_, _) => AjustarAlturaFolha();
    }

    private ScrollView _folhaRolagem = null!;

    private static void TemaCor_Texto(Label label, string chave) => TemaCor.Aplicar(label, Label.TextColorProperty, chave);

    private void AjustarAlturaFolha()
    {
        double teclado = KeyboardInsets.Height;
        double disponivel = Math.Max(200, Height - teclado - 24);
        _folhaRolagem.MaximumHeightRequest = Math.Max(120, disponivel - 280);
    }

    private void AoMudarTeclado(double altura)
    {
        _folhaVeu.Padding = new Thickness(0, 0, 0, altura);
        AjustarAlturaFolha();
    }

    /// <summary>
    /// Mostra a folha e espera. <paramref name="textoOk"/> nulo = só "Fechar" (o conteúdo traz os próprios botões).
    /// <paramref name="validar"/> devolve o texto do erro (a folha continua aberta) ou null se pode confirmar.
    /// </summary>
    private Task<bool> FolhaAsync(string titulo, View conteudo, string? textoOk, Func<string?>? validar = null)
    {
        _folhaTcs?.TrySetResult(false);
        _folhaTitulo.Text = titulo;
        _folhaCorpo.Content = conteudo;
        _folhaErro.IsVisible = false;
        _folhaValidar = validar;
        _folhaOk.IsVisible = textoOk is not null;
        _folhaOk.Text = textoOk ?? "";
        _folhaCancelar.Text = textoOk is null ? "Fechar" : "Cancelar";
        Grid.SetColumnSpan(_folhaCancelar, textoOk is null ? 2 : 1);
        _folhaTcs = new TaskCompletionSource<bool>();
        _folhaAberta = true;
        _folhaVeu.IsVisible = true;
        AjustarAlturaFolha();
        return _folhaTcs.Task;
    }

    private void FecharFolha(bool confirmou)
    {
        if (!_folhaAberta) return;
        _folhaAberta = false;
        _folhaVeu.IsVisible = false;
        _folhaCorpo.Content = null;
        var tcs = _folhaTcs;
        _folhaTcs = null;
        tcs?.TrySetResult(confirmou);
    }
}
