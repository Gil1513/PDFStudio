using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Comentar;

/// <summary>Item "Comentários" do menu ⋮: todos os comentários do documento, por página. Tocar leva à página e seleciona o comentário.</summary>
internal sealed class ListaDeComentarios : ContentPage
{
    private readonly IViewerHost _host;

    public static async Task MostrarAsync(IViewerHost host)
    {
        await host.Comentarios.ConfirmarPendenteAsync();
        var lista = await host.Comentarios.ListarAsync();
        await host.Page.Navigation.PushModalAsync(new ListaDeComentarios(host, lista.Where(c => !c.Hidden).ToList()));
    }

    private ListaDeComentarios(IViewerHost host, List<AnnotationInfo> comentarios)
    {
        _host = host;
        Shell.SetNavBarIsVisible(this, false);
        TemaCor.Aplicar(this, BackgroundColorProperty, "Fundo");

        var barra = new BarraTitulo { Titulo = "Comentários" };
        barra.Voltar += async (_, _) => await Navigation.PopModalAsync();

        var conteudo = new VerticalStackLayout { Padding = new Thickness(16, 12, 16, 32), Spacing = 8 };
        if (comentarios.Count == 0)
        {
            conteudo.Add(Construtor.Frase("Este documento ainda não tem comentários. Toque em Comentar para realçar, desenhar, escrever notas e carimbar."));
        }
        else
        {
            foreach (var pagina in comentarios.GroupBy(c => c.PageIndex).OrderBy(g => g.Key))
            {
                conteudo.Add(Construtor.Rotulo($"Página {pagina.Key + 1}"));
                conteudo.Add(Construtor.Grupo(pagina.Select(Linha)));
            }
        }

        var grade = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)] };
        grade.Add(barra);
        var rolagem = new ScrollView { Content = conteudo };
        grade.Add(rolagem, 0, 1);
        Content = grade;
    }

    private static string IconeDo(AnnotationKind k) => k switch
    {
        AnnotationKind.Highlight => "realce",
        AnnotationKind.Underline => "sublinhar",
        AnnotationKind.StrikeOut => "riscar",
        AnnotationKind.Ink => "caneta",
        AnnotationKind.Rectangle or AnnotationKind.Oval or AnnotationKind.Line => "formas",
        AnnotationKind.TextBox => "texto",
        AnnotationKind.Note => "nota",
        AnnotationKind.Stamp => "carimbo",
        _ => "comentar",
    };

    private View Linha(AnnotationInfo c)
    {
        var icone = new Icone { Nome = IconeDo(c.Kind), Margin = new Thickness(0, 0, 16, 0), VerticalOptions = LayoutOptions.Start };
        TemaCor.Aplicar(icone, Icone.CorProperty, "Texto");

        var titulo = new Label { Text = SessaoComentario.NomeDoTipo(c.Kind), FontSize = 16, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(titulo, Label.TextColorProperty, "Texto");
        var pilha = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { titulo } };

        string quem = string.Join(" · ", new[] { c.Author, c.Modified?.ToString("dd/MM/yyyy HH:mm") ?? "" }.Where(x => !string.IsNullOrEmpty(x)));
        if (quem.Length > 0)
        {
            var legenda = new Label { Text = quem, FontSize = 13 };
            TemaCor.Aplicar(legenda, Label.TextColorProperty, "TextoSuave");
            pilha.Add(legenda);
        }
        if (!string.IsNullOrWhiteSpace(c.Contents))
        {
            var texto = new Label { Text = c.Contents.Trim(), FontSize = 14, MaxLines = 3, LineBreakMode = LineBreakMode.TailTruncation };
            TemaCor.Aplicar(texto, Label.TextColorProperty, "Texto");
            pilha.Add(texto);
        }

        View cor = new BoxView { WidthRequest = 14, HeightRequest = 14, CornerRadius = 7, VerticalOptions = LayoutOptions.Center, Color = c.Color is { } cc ? Color.FromArgb(cc.ToHex()) : Colors.Transparent };
        var linha = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            MinimumHeightRequest = 56, Padding = new Thickness(16, 10), BackgroundColor = Colors.Transparent,
        };
        linha.Add(icone);
        linha.Add(pilha, 1);
        linha.Add(cor, 2);
        SemanticProperties.SetDescription(linha, $"{SessaoComentario.NomeDoTipo(c.Kind)}, página {c.PageIndex + 1}. {c.Contents}");
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) =>
        {
            await Navigation.PopModalAsync();
            await Task.Delay(250);
            await _host.Comentarios.IrParaComentarioAsync(c);
        };
        linha.GestureRecognizers.Add(toque);
        return linha;
    }
}
