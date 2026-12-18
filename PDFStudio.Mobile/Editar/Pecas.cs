using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Editar;

/// <summary>Peças de tela do modo Editar (folhas inferiores montadas em código), no mesmo visual das folhas do modo Comentar.</summary>
internal static class Pecas
{
    public static Label Titulo(string texto)
    {
        var t = new Label { Text = texto, FontSize = 16, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
        SemanticProperties.SetHeadingLevel(t, SemanticHeadingLevel.Level2);
        return t;
    }

    public static Label Legenda(string texto)
    {
        var t = new Label { Text = texto, FontSize = 13 };
        TemaCor.Aplicar(t, Label.TextColorProperty, "TextoSuave");
        return t;
    }

    public static Label Corpo(string texto, string cor = "Texto")
    {
        var t = new Label { Text = texto, FontSize = 14 };
        TemaCor.Aplicar(t, Label.TextColorProperty, cor);
        return t;
    }

    public static View Puxador()
    {
        var p = new BoxView { WidthRequest = 36, HeightRequest = 4, CornerRadius = 2, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 4) };
        TemaCor.Aplicar(p, BoxView.ColorProperty, "Borda");
        return p;
    }

    public static View Bolinha(string nome, string hex, bool escolhida, Action aoTocar)
    {
        var interna = new Border { WidthRequest = 32, HeightRequest = 32, StrokeShape = new RoundRectangle { CornerRadius = 16 }, StrokeThickness = 1, BackgroundColor = Color.FromArgb(hex), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        interna.Stroke = Colors.Black.WithAlpha(0.15f);
        var anel = new Border { WidthRequest = 48, HeightRequest = 48, StrokeShape = new RoundRectangle { CornerRadius = 24 }, StrokeThickness = escolhida ? 2 : 0, BackgroundColor = Colors.Transparent, Content = interna };
        if (escolhida) TemaCor.Aplicar(anel, Border.StrokeProperty, "Acao");
        SemanticProperties.SetDescription(anel, escolhida ? $"{nome}, escolhida" : nome);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => aoTocar();
        anel.GestureRecognizers.Add(toque);
        return anel;
    }

    public static View Opcao(string texto, string descricao, bool escolhida, Action aoTocar, string? icone = null)
    {
        var conteudo = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        string cor = escolhida ? "Acao" : "Texto";
        if (icone is not null)
        {
            var ic = new Icone { Nome = icone };
            TemaCor.Aplicar(ic, Icone.CorProperty, cor);
            conteudo.Add(ic);
        }
        if (texto.Length > 0)
        {
            var rotulo = new Label { Text = texto, FontSize = 14, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
            TemaCor.Aplicar(rotulo, Label.TextColorProperty, cor);
            conteudo.Add(rotulo);
        }
        var caixa = new Border { HeightRequest = 48, MinimumWidthRequest = 48, Padding = new Thickness(14, 0), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, Content = conteudo };
        TemaCor.Aplicar(caixa, Border.BackgroundColorProperty, escolhida ? "AcaoSuave" : "SuperficieElevada");
        SemanticProperties.SetDescription(caixa, escolhida ? $"{descricao}, escolhida" : descricao);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => aoTocar();
        caixa.GestureRecognizers.Add(toque);
        return caixa;
    }

    /// <summary>Várias opções lado a lado que quebram de linha.</summary>
    public static FlexLayout Quebra(IEnumerable<View> itens)
    {
        var f = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var v in itens) { v.Margin = new Thickness(0, 0, 8, 8); f.Add(v); }
        return f;
    }

    public static View LinhaDeCores(IEnumerable<(string Nome, string Hex)> cores, string atualHex, Action<string> aoEscolher)
    {
        var f = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var (nome, hex) in cores)
        {
            var b = Bolinha(nome, hex, string.Equals(hex, atualHex, StringComparison.OrdinalIgnoreCase), () => aoEscolher(hex));
            b.Margin = new Thickness(0, 0, 8, 4);
            f.Add(b);
        }
        return f;
    }

    public static View Linha(string icone, string texto, Func<Task> aoTocar, bool perigo = false, string? detalhe = null)
    {
        var ic = new Icone { Nome = icone, Margin = new Thickness(0, 0, 16, 0) };
        TemaCor.Aplicar(ic, Icone.CorProperty, perigo ? "Perigo" : "Texto");
        var t = new Label { Text = texto, FontSize = 16, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(t, Label.TextColorProperty, perigo ? "Perigo" : "Texto");
        View meio = t;
        if (detalhe is not null)
        {
            var d = Legenda(detalhe);
            meio = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { t, d } };
        }
        var grade = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], MinimumHeightRequest = 56, BackgroundColor = Colors.Transparent };
        grade.Add(ic);
        grade.Add(meio, 1);
        SemanticProperties.SetDescription(grade, texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await aoTocar();
        grade.GestureRecognizers.Add(toque);
        return grade;
    }

    public static Button BotaoPrimario(string texto, Action aoClicar)
    {
        var b = new Button { Text = texto, HeightRequest = 48, CornerRadius = 24, FontSize = 15, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(b, Button.BackgroundColorProperty, "Acao");
        TemaCor.Aplicar(b, Button.TextColorProperty, "SobreAcao");
        b.Clicked += (_, _) => aoClicar();
        return b;
    }

    public static Button BotaoSecundario(string texto, Action aoClicar, bool perigo = false)
    {
        var b = new Button { Text = texto, HeightRequest = 48, CornerRadius = 24, FontSize = 15, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(b, Button.BackgroundColorProperty, "SuperficieElevada");
        TemaCor.Aplicar(b, Button.TextColorProperty, perigo ? "Perigo" : "Texto");
        b.Clicked += (_, _) => aoClicar();
        return b;
    }

    public static Grid DoisBotoes(View a, View b)
    {
        var g = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        g.Add(a);
        g.Add(b, 1);
        return g;
    }

    public static Entry Campo(string inicial, string dica, string descricao, Keyboard? teclado = null)
    {
        var e = new Entry { Text = inicial, Placeholder = dica, HeightRequest = 48, ReturnType = ReturnType.Done, Keyboard = teclado ?? Keyboard.Default };
        TemaCor.Aplicar(e, Entry.TextColorProperty, "Texto");
        TemaCor.Aplicar(e, Entry.PlaceholderColorProperty, "TextoSuave");
        TemaCor.Aplicar(e, Entry.BackgroundColorProperty, "SuperficieElevada");
        SemanticProperties.SetDescription(e, descricao);
        return e;
    }

    public static Editor CampoLongo(string inicial, string dica, string descricao, double altura = 110)
    {
        var e = new Editor { Placeholder = dica, HeightRequest = altura, AutoSize = EditorAutoSizeOption.Disabled, FontSize = 16 };
        e.Text = inicial;
        TemaCor.Aplicar(e, Editor.TextColorProperty, "Texto");
        TemaCor.Aplicar(e, Editor.PlaceholderColorProperty, "TextoSuave");
        TemaCor.Aplicar(e, Editor.BackgroundColorProperty, "SuperficieElevada");
        SemanticProperties.SetDescription(e, descricao);
        return e;
    }

    public static Label Erro(string texto = "")
    {
        var t = new Label { Text = texto, FontSize = 14, IsVisible = texto.Length > 0 };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Perigo");
        return t;
    }

    /// <summary>Uma linha "texto à esquerda, chave à direita".</summary>
    public static (Grid Linha, Switch Chave) LinhaChave(string texto, bool ligada)
    {
        var chave = new Switch { IsToggled = ligada };
        var rotulo = new Label { Text = texto, FontSize = 16, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Texto");
        var g = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], MinimumHeightRequest = 48 };
        g.Add(rotulo);
        g.Add(chave, 1);
        SemanticProperties.SetDescription(chave, texto);
        return (g, chave);
    }

    public static Picker Escolha(string descricao, IEnumerable<string> itens, string atual)
    {
        var p = new Picker { Title = descricao, HeightRequest = 48 };
        foreach (var i in itens) p.Items.Add(i);
        int ix = p.Items.IndexOf(atual);
        p.SelectedIndex = ix >= 0 ? ix : (p.Items.Count > 0 ? 0 : -1);
        TemaCor.Aplicar(p, Picker.TextColorProperty, "Texto");
        TemaCor.Aplicar(p, Picker.TitleColorProperty, "TextoSuave");
        TemaCor.Aplicar(p, Picker.BackgroundColorProperty, "SuperficieElevada");
        SemanticProperties.SetDescription(p, descricao);
        return p;
    }

    /// <summary>"3 páginas" / "1 página".</summary>
    public static string Plural(int n, string um, string varios) => n == 1 ? $"1 {um}" : $"{n} {varios}";
}

internal static class PecasSeletor
{
    /// <summary>Botão que liga e desliga (negrito, itálico).</summary>
    public static View Alternar(string rotulo, bool inicial, Action<bool> aoMudar)
    {
        var dono = new ContentView();
        bool atual = inicial;
        void Montar() => dono.Content = Pecas.Opcao(rotulo, atual ? $"{rotulo}, ligado" : $"{rotulo}, desligado", atual, () => { atual = !atual; aoMudar(atual); Montar(); });
        Montar();
        return dono;
    }

    /// <summary>Opções em fila: tocar numa troca a escolhida e chama <paramref name="aoMudar"/>; a fila se redesenha sozinha.</summary>
    public static View Seletor<T>(IReadOnlyList<(string Rotulo, T Valor)> itens, T inicial, Action<T> aoMudar)
    {
        var dono = new ContentView();
        T atual = inicial;
        void Montar() => dono.Content = Pecas.Quebra(itens.Select(i =>
            Pecas.Opcao(i.Rotulo, i.Rotulo, EqualityComparer<T>.Default.Equals(i.Valor, atual), () => { atual = i.Valor; aoMudar(atual); Montar(); })));
        Montar();
        return dono;
    }

    public static View SeletorDeCor(IEnumerable<(string Nome, string Hex)> cores, string inicial, Action<string> aoMudar)
    {
        var dono = new ContentView();
        string atual = inicial;
        void Montar() => dono.Content = Pecas.LinhaDeCores(cores, atual, hex => { atual = hex; aoMudar(hex); Montar(); });
        Montar();
        return dono;
    }
}
