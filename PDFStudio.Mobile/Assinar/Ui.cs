using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>Peças das folhas inferiores do modo Assinar, montadas em código no visual de telas.html (mesmo jeito do modo Comentar).</summary>
internal static class Ui
{
    public static View Puxador()
    {
        var p = new BoxView { WidthRequest = 36, HeightRequest = 4, CornerRadius = 2, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 4) };
        TemaCor.Aplicar(p, BoxView.ColorProperty, "Borda");
        return p;
    }

    public static Label Titulo(string texto)
    {
        var t = new Label { Text = texto, FontSize = 18, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
        SemanticProperties.SetHeadingLevel(t, SemanticHeadingLevel.Level2);
        return t;
    }

    public static Label Legenda(string texto)
    {
        var t = new Label { Text = texto, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(t, Label.TextColorProperty, "TextoSuave");
        return t;
    }

    public static Label Corpo(string texto)
    {
        var t = new Label { Text = texto, FontSize = 15, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
        return t;
    }

    public static Label Rotulo(string texto)
    {
        var t = new Label { Text = texto, FontSize = 13, FontAttributes = FontAttributes.Bold, Margin = new Thickness(0, 8, 0, 0) };
        TemaCor.Aplicar(t, Label.TextColorProperty, "TextoSuave");
        return t;
    }

    public static Label Erro(string texto = "")
    {
        var t = new Label { Text = texto, FontSize = 14, IsVisible = texto.Length > 0, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Perigo");
        return t;
    }

    /// <summary>Caixa de aviso (amarela) com um ícone e uma frase.</summary>
    public static View Aviso(string texto, string icone = "alerta")
    {
        var ic = new Icone { Nome = icone, VerticalOptions = LayoutOptions.Start };
        TemaCor.Aplicar(ic, Icone.CorProperty, "Texto");
        var t = new Label { Text = texto, FontSize = 14, LineBreakMode = LineBreakMode.WordWrap, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
        var grade = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 12 };
        grade.Add(ic);
        grade.Add(t, 1);
        var caixa = new Border { Padding = new Thickness(12, 10), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, Content = grade };
        TemaCor.Aplicar(caixa, Border.BackgroundColorProperty, "AcaoSuave");
        SemanticProperties.SetDescription(caixa, texto);
        return caixa;
    }

    public static Button BotaoPrimario(string texto, EventHandler aoClicar, bool perigo = false)
    {
        var b = new Button { Text = texto, HeightRequest = 48, CornerRadius = 24, FontSize = 15, FontAttributes = FontAttributes.Bold };
        if (perigo)
        {
            b.BackgroundColor = Color.FromArgb("#B3261E");
            b.TextColor = Colors.White;
        }
        else
        {
            TemaCor.Aplicar(b, Button.BackgroundColorProperty, "Acao");
            TemaCor.Aplicar(b, Button.TextColorProperty, "SobreAcao");
        }
        b.Clicked += aoClicar;
        return b;
    }

    public static Button BotaoSecundario(string texto, EventHandler aoClicar)
    {
        var b = new Button { Text = texto, HeightRequest = 48, CornerRadius = 24, FontSize = 15, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(b, Button.BackgroundColorProperty, "SuperficieElevada");
        TemaCor.Aplicar(b, Button.TextColorProperty, "Texto");
        b.Clicked += aoClicar;
        return b;
    }

    /// <summary>Dois botões lado a lado (Cancelar / ação).</summary>
    public static View Botoes(View esquerda, View direita)
    {
        var g = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        g.Add(esquerda);
        g.Add(direita, 1);
        return g;
    }

    public static Entry Campo(string descricao, string dica, string texto = "", bool senha = false, Keyboard? teclado = null)
    {
        var e = new Entry { Text = texto, Placeholder = dica, HeightRequest = 48, IsPassword = senha, ReturnType = ReturnType.Next, FontSize = 16 };
        if (teclado is not null) e.Keyboard = teclado;
        if (senha) e.IsTextPredictionEnabled = false;
        TemaCor.Aplicar(e, Entry.TextColorProperty, "Texto");
        TemaCor.Aplicar(e, Entry.PlaceholderColorProperty, "TextoSuave");
        TemaCor.Aplicar(e, Entry.BackgroundColorProperty, "SuperficieElevada");
        if (senha) e.Placeholder = descricao; // Campo de senha: sem SemanticProperties.Description, que no Android junta o texto digitado à descrição e faria o leitor de tela falar a senha. A dica (Placeholder) já diz o que é o campo.
        else SemanticProperties.SetDescription(e, descricao);
        return e;
    }

    /// <summary>Linha "interruptor": texto à esquerda e a chave à direita.</summary>
    public static (View Linha, Switch Chave) Interruptor(string texto, bool ligado, string? legenda = null)
    {
        var chave = new Switch { IsToggled = ligado, VerticalOptions = LayoutOptions.Center };
        SemanticProperties.SetDescription(chave, texto);
        var rotulo = new Label { Text = texto, FontSize = 16, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Texto");
        View esquerda = rotulo;
        if (legenda is not null)
            esquerda = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center, Children = { rotulo, Legenda(legenda) } };
        var g = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], MinimumHeightRequest = 48 };
        g.Add(esquerda);
        g.Add(chave, 1);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => chave.IsToggled = !chave.IsToggled;
        rotulo.GestureRecognizers.Add(toque);
        return (g, chave);
    }

    /// <summary>Linha de toque com ícone, título, legenda opcional e (se <paramref name="seta"/>) a seta à direita.</summary>
    public static View Linha(string icone, string titulo, string? legenda, Func<Task> aoTocar, bool perigo = false, bool seta = true)
    {
        var ic = new Icone { Nome = icone, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(ic, Icone.CorProperty, perigo ? "Perigo" : "Texto");
        var t = new Label { Text = titulo, FontSize = 16, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(t, Label.TextColorProperty, perigo ? "Perigo" : "Texto");
        var textos = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center, Children = { t } };
        if (!string.IsNullOrEmpty(legenda)) textos.Add(Legenda(legenda));
        var grade = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 16, MinimumHeightRequest = 56, Padding = new Thickness(0, 6), BackgroundColor = Colors.Transparent,
        };
        grade.Add(ic);
        grade.Add(textos, 1);
        if (seta)
        {
            var s = new Icone { Nome = "seta_dir", VerticalOptions = LayoutOptions.Center };
            TemaCor.Aplicar(s, Icone.CorProperty, "TextoSuave");
            grade.Add(s, 2);
        }
        SemanticProperties.SetDescription(grade, string.IsNullOrEmpty(legenda) ? titulo : $"{titulo}. {legenda}");
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await aoTocar();
        grade.GestureRecognizers.Add(toque);
        return grade;
    }

    /// <summary>Botão de opção marcável (círculo + texto), para escolhas de uma entre várias.</summary>
    public static View Opcao(string texto, string? legenda, bool escolhida, Action aoTocar)
    {
        var marca = new Border { WidthRequest = 22, HeightRequest = 22, StrokeShape = new RoundRectangle { CornerRadius = 11 }, StrokeThickness = 2, BackgroundColor = Colors.Transparent, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(marca, Border.StrokeProperty, escolhida ? "Acao" : "TextoSuave");
        if (escolhida)
        {
            var miolo = new Border { WidthRequest = 10, HeightRequest = 10, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 5 }, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
            TemaCor.Aplicar(miolo, Border.BackgroundColorProperty, "Acao");
            marca.Content = miolo;
        }
        var t = new Label { Text = texto, FontSize = 16, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
        var textos = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center, Children = { t } };
        if (!string.IsNullOrEmpty(legenda)) textos.Add(Legenda(legenda));
        var g = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 14, MinimumHeightRequest = 48, Padding = new Thickness(0, 4), BackgroundColor = Colors.Transparent };
        g.Add(marca);
        g.Add(textos, 1);
        SemanticProperties.SetDescription(g, escolhida ? $"{texto}, escolhida" : texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => aoTocar();
        g.GestureRecognizers.Add(toque);
        return g;
    }

    /// <summary>Mostra a folha com o conteúdo, ou fecha (null).</summary>
    public static void Folha(IViewerHost host, View? conteudo, Action? aoFechar = null) => host.ShowSheet(conteudo, aoFechar);

    /// <summary>Folha simples com um texto e um botão "Entendi".</summary>
    public static void Mensagem(IViewerHost host, string titulo, string texto, string? icone = null)
    {
        var pilha = new VerticalStackLayout { Spacing = 10 };
        pilha.Add(Puxador());
        pilha.Add(Titulo(titulo));
        pilha.Add(icone is null ? Corpo(texto) : Aviso(texto, icone));
        pilha.Add(BotaoPrimario("Entendi", (_, _) => host.ShowSheet(null)));
        host.ShowSheet(pilha);
    }

    /// <summary>Pergunta de sim/não numa folha. Devolve true se tocou no botão principal.</summary>
    public static Task<bool> Confirmar(IViewerHost host, string titulo, string texto, string botao, bool perigo = false, string cancelar = "Cancelar")
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pilha = new VerticalStackLayout { Spacing = 10 };
        pilha.Add(Puxador());
        pilha.Add(Titulo(titulo));
        pilha.Add(Corpo(texto));
        pilha.Add(Botoes(
            BotaoSecundario(cancelar, (_, _) => { tcs.TrySetResult(false); host.ShowSheet(null); }),
            BotaoPrimario(botao, (_, _) => { tcs.TrySetResult(true); host.ShowSheet(null); }, perigo)));
        host.ShowSheet(pilha, () => tcs.TrySetResult(false));
        return tcs.Task;
    }

    /// <summary>Guarda o arquivo novo na biblioteca do app e o abre no visualizador (tirando antes a barra do modo Assinar, que é do documento que sai da tela).</summary>
    public static async Task AbrirNovoAsync(IViewerHost host, string arquivo, string nome)
    {
        try
        {
            string caminho = await Resultados.GuardarNaBibliotecaAsync(arquivo, nome);
            host.ShowSheet(null);
            host.ShowToolbar(null);
            await Navegacao.AbrirVisualizadorAsync(caminho);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            host.ShowMessage("Não foi possível abrir o arquivo.");
        }
    }

    /// <summary>"1 área", "3 áreas".</summary>
    public static string Plural(int n, string um, string varios) => $"{n} {(n == 1 ? um : varios)}";
}
