using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>
/// A barra de ferramentas do modo Assinar (no lugar da barra de modos): Assinar, Campo de assinatura, Tarja, Achatar, Senha e
/// "Concluído". Cada botão abre uma folha ou pede um lugar na página; nenhum fica "ligado".
/// </summary>
internal sealed class BarraAssinar : Grid
{
    public BarraAssinar(IViewerHost host, Func<Task> concluir)
    {
        HeightRequest = 73;
        RowDefinitions = [new RowDefinition(1), new RowDefinition(72)];
        TemaCor.Aplicar(this, BackgroundColorProperty, "Superficie");
        var linha = new BoxView { HeightRequest = 1 };
        TemaCor.Aplicar(linha, BoxView.ColorProperty, "Borda");
        Add(linha);

        var corpo = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)] };
        Grid.SetRow((BindableObject)corpo, 1);
        Add(corpo);

        var pilha = new HorizontalStackLayout { Spacing = 0, Padding = new Thickness(2, 4) };
        pilha.Add(Botao("assinar", "Assinar", () => FluxoAssinar.AbrirAsync(host)));
        pilha.Add(Botao("campo", "Campo", () => CamposDeAssinatura.AbrirAsync(host)));
        pilha.Add(Botao("tarja", "Tarja", () => Tarja.AbrirAsync(host)));
        pilha.Add(Botao("camadas", "Achatar", () => Achatar.AbrirAsync(host)));
        pilha.Add(Botao("cadeado", "Senha", () => Senhas.AbrirMenuAsync(host)));
        var rolagem = new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = pilha };
        corpo.Add(rolagem);

        var concluido = new Button { Text = "Concluído", HeightRequest = 44, CornerRadius = 22, FontSize = 14, FontAttributes = FontAttributes.Bold, Padding = new Thickness(14, 0), Margin = new Thickness(0, 0, 10, 0), VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(concluido, Button.BackgroundColorProperty, "Acao");
        TemaCor.Aplicar(concluido, Button.TextColorProperty, "SobreAcao");
        SemanticProperties.SetDescription(concluido, "Concluído, voltar a ler o documento");
        concluido.Clicked += async (_, _) => await concluir();
        Grid.SetColumn((BindableObject)concluido, 1);
        corpo.Add(concluido);
    }

    private static View Botao(string icone, string texto, Func<Task> aoTocar)
    {
        var ic = new Icone { Nome = icone };
        TemaCor.Aplicar(ic, Icone.CorProperty, "Texto");
        var rotulo = new Label { Text = texto, FontSize = 11, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.NoWrap };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Texto");
        var fundo = new Border
        {
            WidthRequest = 56, HeightRequest = 60, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { ic, rotulo } },
        };
        TemaCor.Aplicar(fundo, Border.BackgroundColorProperty, "Superficie");
        SemanticProperties.SetDescription(fundo, texto == "Campo" ? "Campo de assinatura" : texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) =>
        {
            try { await aoTocar(); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (Application.Current?.Windows.FirstOrDefault()?.Page is { } p)
                    await p.DisplayAlertAsync("Não foi possível continuar", "Algo deu errado. O documento não foi alterado.", "OK");
            }
        };
        fundo.GestureRecognizers.Add(toque);
        return fundo;
    }
}
