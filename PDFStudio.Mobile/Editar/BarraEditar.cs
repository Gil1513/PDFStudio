using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Editar;

/// <summary>A barra de ferramentas do modo Editar (tela "Editar" de telas.html), no lugar da barra de modos.</summary>
internal sealed class BarraEditar : Grid
{
    public BarraEditar(SessaoEditar sessao)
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

        var pilha = new HorizontalStackLayout { Spacing = 0, Padding = new Thickness(4, 4) };
        pilha.Add(Botao("texto", "Texto", "Escrever texto na página", sessao.AdicionarTextoAsync));
        pilha.Add(Botao("imagem", "Imagem", "Pôr uma imagem na página", sessao.AdicionarImagemAsync));
        pilha.Add(Botao("editar_texto", "Editar texto", "Mudar, mover ou apagar o que já está escrito", sessao.EditarBlocosAsync));
        pilha.Add(Botao("link", "Link", "Criar um link na página", sessao.AdicionarLinkAsync));
        pilha.Add(Botao("mais", "Mais", "Marca d'água, cabeçalho e rodapé, fundo, anexos e fontes", sessao.MostrarMais));
        var rolagem = new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = pilha };
        corpo.Add(rolagem);

        var concluido = new Button { Text = "Concluído", HeightRequest = 44, CornerRadius = 22, FontSize = 14, FontAttributes = FontAttributes.Bold, Padding = new Thickness(16, 0), Margin = new Thickness(4, 0, 12, 0), VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(concluido, Button.BackgroundColorProperty, "Acao");
        TemaCor.Aplicar(concluido, Button.TextColorProperty, "SobreAcao");
        SemanticProperties.SetDescription(concluido, "Concluído, voltar a ler o documento");
        concluido.Clicked += async (_, _) => await sessao.SairAsync();
        Grid.SetColumn((BindableObject)concluido, 1);
        corpo.Add(concluido);
    }

    private static View Botao(string icone, string nome, string descricao, Func<Task> acao)
    {
        var ic = new Icone { Nome = icone };
        TemaCor.Aplicar(ic, Icone.CorProperty, "Texto");
        var rotulo = new Label { Text = nome, FontSize = 10.5, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.NoWrap };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Texto");
        var fundo = new Border
        {
            HeightRequest = 60, Padding = new Thickness(8, 0), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { ic, rotulo } },
        };
        TemaCor.Aplicar(fundo, Border.BackgroundColorProperty, "Superficie");
        SemanticProperties.SetDescription(fundo, descricao);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await acao();
        fundo.GestureRecognizers.Add(toque);
        return fundo;
    }
}
