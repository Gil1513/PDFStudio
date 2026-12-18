using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Comentar;

/// <summary>As folhas inferiores e a barra flutuante do modo Comentar, montadas em código no visual de telas.html.</summary>
internal static class Interface
{
    // ------------------------------------------------------------------ barra flutuante (menu colado à seleção)

    /// <summary>Barra escura e arredondada ("menu-sel" de telas.html). Item sem texto mostra só o ícone; <paramref name="descricoes"/> é o que o leitor de tela diz.</summary>
    public static View BarraFlutuante(IReadOnlyList<(string Icone, string Texto, Func<Task> Acao)> itens, IReadOnlyList<string> descricoes)
    {
        var linha = new HorizontalStackLayout { Spacing = 2 };
        for (int i = 0; i < itens.Count; i++)
        {
            var (icone, texto, acao) = itens[i];
            var conteudo = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
            var ic = new Icone { Nome = icone };
            TemaCor.Aplicar(ic, Icone.CorProperty, "Fundo");
            conteudo.Add(ic);
            if (texto.Length > 0)
            {
                var rotulo = new Label { Text = texto, FontSize = 13, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
                TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Fundo");
                conteudo.Add(rotulo);
            }
            var botao = new Grid { HeightRequest = 48, MinimumWidthRequest = 48, Padding = new Thickness(10, 0), BackgroundColor = Colors.Transparent, Children = { conteudo } };
            SemanticProperties.SetDescription(botao, i < descricoes.Count ? descricoes[i] : texto);
            var toque = new TapGestureRecognizer();
            toque.Tapped += async (_, _) => await acao();
            botao.GestureRecognizers.Add(toque);
            linha.Add(botao);
        }
        var fundo = new Border { Padding = new Thickness(4), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 14 }, Content = linha };
        TemaCor.Aplicar(fundo, Border.BackgroundColorProperty, "Texto");
        fundo.Shadow = new Shadow { Brush = Brush.Black, Offset = new Point(0, 4), Radius = 10, Opacity = 0.3f };
        return fundo;
    }

    // ------------------------------------------------------------------ peças

    private static Label Titulo(string texto)
    {
        var t = new Label { Text = texto, FontSize = 16, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
        SemanticProperties.SetHeadingLevel(t, SemanticHeadingLevel.Level2);
        return t;
    }

    private static Label Legenda(string texto)
    {
        var t = new Label { Text = texto, FontSize = 13 };
        TemaCor.Aplicar(t, Label.TextColorProperty, "TextoSuave");
        return t;
    }

    private static View Puxador()
    {
        var p = new BoxView { WidthRequest = 36, HeightRequest = 4, CornerRadius = 2, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 4) };
        TemaCor.Aplicar(p, BoxView.ColorProperty, "Borda");
        return p;
    }

    /// <summary>Círculo de cor de 48 dp; o escolhido ganha o anel de ação.</summary>
    private static View Bolinha(string nome, string hex, bool escolhida, Func<Task> aoTocar)
    {
        var interna = new Border { WidthRequest = 32, HeightRequest = 32, StrokeShape = new RoundRectangle { CornerRadius = 16 }, StrokeThickness = 1, BackgroundColor = Color.FromArgb(hex), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        interna.Stroke = Colors.Black.WithAlpha(0.15f);
        var anel = new Border { WidthRequest = 48, HeightRequest = 48, StrokeShape = new RoundRectangle { CornerRadius = 24 }, StrokeThickness = escolhida ? 2 : 0, BackgroundColor = Colors.Transparent, Content = interna };
        if (escolhida) TemaCor.Aplicar(anel, Border.StrokeProperty, "Acao");
        SemanticProperties.SetDescription(anel, escolhida ? $"{nome}, escolhida" : nome);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await aoTocar();
        anel.GestureRecognizers.Add(toque);
        return anel;
    }

    /// <summary>Botão de opção (espessura, tamanho da letra, forma): texto num campo arredondado; o escolhido fica em azul suave.</summary>
    private static View Opcao(string texto, string descricao, bool escolhida, Func<Task> aoTocar, string? icone = null)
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
        toque.Tapped += async (_, _) => await aoTocar();
        caixa.GestureRecognizers.Add(toque);
        return caixa;
    }

    private static View LinhaDeCores(IEnumerable<(string Nome, string Hex)> cores, string atualHex, Func<string, Task> aoEscolher)
    {
        var linha = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Start };
        foreach (var (nome, hex) in cores)
        {
            var b = Bolinha(nome, hex, string.Equals(hex, atualHex, StringComparison.OrdinalIgnoreCase), () => aoEscolher(hex));
            ((View)b).Margin = new Thickness(0, 0, 8, 4);
            linha.Add(b);
        }
        return linha;
    }

    private static View Linha(string icone, string texto, Func<Task> aoTocar, bool perigo = false)
    {
        var ic = new Icone { Nome = icone, Margin = new Thickness(0, 0, 16, 0) };
        TemaCor.Aplicar(ic, Icone.CorProperty, perigo ? "Perigo" : "Texto");
        var t = new Label { Text = texto, FontSize = 16, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(t, Label.TextColorProperty, perigo ? "Perigo" : "Texto");
        var grade = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], MinimumHeightRequest = 56, BackgroundColor = Colors.Transparent };
        grade.Add(ic);
        grade.Add(t, 1);
        SemanticProperties.SetDescription(grade, texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await aoTocar();
        grade.GestureRecognizers.Add(toque);
        return grade;
    }

    private static Button BotaoPrimario(string texto, EventHandler aoClicar)
    {
        var b = new Button { Text = texto, HeightRequest = 48, CornerRadius = 24, FontSize = 15, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(b, Button.BackgroundColorProperty, "Acao");
        TemaCor.Aplicar(b, Button.TextColorProperty, "SobreAcao");
        b.Clicked += aoClicar;
        return b;
    }

    private static Button BotaoSecundario(string texto, EventHandler aoClicar)
    {
        var b = new Button { Text = texto, HeightRequest = 48, CornerRadius = 24, FontSize = 15, FontAttributes = FontAttributes.Bold };
        TemaCor.Aplicar(b, Button.BackgroundColorProperty, "SuperficieElevada");
        TemaCor.Aplicar(b, Button.TextColorProperty, "Texto");
        b.Clicked += aoClicar;
        return b;
    }

    // ------------------------------------------------------------------ cor e espessura

    public static void MostrarFolhaEstilo(IViewerHost host, SessaoComentario s) => host.ShowSheet(MontarEstilo(host, s), null);

    private static View MontarEstilo(IViewerHost host, SessaoComentario s)
    {
        var f = s.Ferramenta;
        void Refazer() => host.ShowSheet(MontarEstilo(host, s), null);
        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Puxador());
        pilha.Add(Titulo(f == Ferramenta.Carimbo ? "Carimbo" : f.Nome()));

        if (f == Ferramenta.Forma)
        {
            pilha.Add(Legenda("Forma"));
            var formas = new HorizontalStackLayout { Spacing = 8 };
            (TipoForma T, string Nome)[] lista = [(TipoForma.Retangulo, "Retângulo"), (TipoForma.Oval, "Elipse"), (TipoForma.Linha, "Linha"), (TipoForma.Seta, "Seta")];
            var wrap = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
            foreach (var (t, nome) in lista)
            {
                var o = Opcao(nome, nome, s.Forma == t, () => { s.DefinirForma(t); Refazer(); return Task.CompletedTask; });
                o.Margin = new Thickness(0, 0, 8, 8);
                wrap.Add(o);
            }
            pilha.Add(wrap);
        }

        if (f != Ferramenta.Carimbo || s.CarimboLivre)
        {
            pilha.Add(Legenda("Cor"));
            pilha.Add(LinhaDeCores(f == Ferramenta.Realcar ? SessaoComentario.PaletaRealce : SessaoComentario.Paleta, s.CorHex,
                hex => { s.DefinirCor(hex); Refazer(); return Task.CompletedTask; }));
        }

        if (f is Ferramenta.Caneta or Ferramenta.Forma)
        {
            pilha.Add(Legenda("Espessura do traço"));
            var linha = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
            foreach (double e in SessaoComentario.Espessuras)
            {
                var o = Opcao($"{e:0} pt", $"{e:0} pontos", s.Espessura == e, () => { s.DefinirEspessura(e); Refazer(); return Task.CompletedTask; });
                o.Margin = new Thickness(0, 0, 8, 8);
                linha.Add(o);
            }
            pilha.Add(linha);
        }

        if (f == Ferramenta.Texto)
        {
            pilha.Add(Legenda("Tamanho da letra"));
            pilha.Add(LinhaDeTamanhos(s, Refazer));
        }

        if (f == Ferramenta.Carimbo)
        {
            var mudar = BotaoSecundario("Escolher outro modelo", (_, _) => s.AbrirFolhaCarimbo());
            pilha.Add(mudar);
        }
        return pilha;
    }

    private static View LinhaDeTamanhos(SessaoComentario s, Action refazer)
    {
        var linha = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (double t in SessaoComentario.TamanhosLetra)
        {
            var o = Opcao($"{t:0}", $"Letra de {t:0} pontos", s.TamanhoLetra == t, () => { s.DefinirTamanhoLetra(t); refazer(); return Task.CompletedTask; });
            o.Margin = new Thickness(0, 0, 8, 8);
            linha.Add(o);
        }
        return linha;
    }

    // ------------------------------------------------------------------ texto da caixa e da nota

    /// <summary>Folha com um campo de texto. <paramref name="sessao"/> (se houver) mostra o tamanho da letra, para a caixa de texto.</summary>
    public static void MostrarFolhaTexto(IViewerHost host, string titulo, string inicial, string rotuloBotao, SessaoComentario? sessao, Func<string, Task> aoConfirmar)
    {
        var campo = new Editor
        {
            Text = inicial, Placeholder = "Digite aqui", HeightRequest = 120, AutoSize = EditorAutoSizeOption.Disabled, FontSize = 16,
        };
        SemanticProperties.SetDescription(campo, titulo);
        TemaCor.Aplicar(campo, Editor.TextColorProperty, "Texto");
        TemaCor.Aplicar(campo, Editor.PlaceholderColorProperty, "TextoSuave");
        TemaCor.Aplicar(campo, Editor.BackgroundColorProperty, "SuperficieElevada");
        var erro = new Label { Text = "Digite o texto.", FontSize = 14, IsVisible = false };
        TemaCor.Aplicar(erro, Label.TextColorProperty, "Perigo");

        var pilha = new VerticalStackLayout { Spacing = 12 };
        pilha.Add(Puxador());
        pilha.Add(Titulo(titulo));
        pilha.Add(campo);
        pilha.Add(erro);
        if (sessao is not null)
        {
            pilha.Add(Legenda("Tamanho da letra"));
            Action? refazer = null;
            var linha = new ContentView();
            refazer = () => linha.Content = LinhaDeTamanhos(sessao, refazer!);
            refazer();
            pilha.Add(linha);
        }
        var botoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8 };
        botoes.Add(BotaoSecundario("Cancelar", (_, _) => host.ShowSheet(null)));
        var confirmar = BotaoPrimario(rotuloBotao, async (_, _) =>
        {
            string texto = (campo.Text ?? "").Trim();
            if (texto.Length == 0) { erro.IsVisible = true; return; }
            host.ShowSheet(null);
            await aoConfirmar(texto);
        });
        botoes.Add(confirmar, 1);
        pilha.Add(botoes);
        host.ShowSheet(pilha, null);
        campo.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () => campo.Focus());
    }

    // ------------------------------------------------------------------ carimbo

    public static void MostrarFolhaCarimbo(IViewerHost host, SessaoComentario s)
    {
        int modelo = s.ModeloCarimbo;
        var campoTexto = new Entry { Text = s.TextoCarimboLivre, Placeholder = "Texto do carimbo", HeightRequest = 48, ReturnType = ReturnType.Done };
        TemaCor.Aplicar(campoTexto, Entry.TextColorProperty, "Texto");
        TemaCor.Aplicar(campoTexto, Entry.PlaceholderColorProperty, "TextoSuave");
        TemaCor.Aplicar(campoTexto, Entry.BackgroundColorProperty, "SuperficieElevada");
        SemanticProperties.SetDescription(campoTexto, "Texto do carimbo");
        var detalhe = new Switch { IsToggled = s.CarimboComDetalhe };
        var linhaDetalhe = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], MinimumHeightRequest = 48 };
        var rotuloDetalhe = new Label { Text = "Incluir autor e data", FontSize = 16, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(rotuloDetalhe, Label.TextColorProperty, "Texto");
        linhaDetalhe.Add(rotuloDetalhe);
        linhaDetalhe.Add(detalhe, 1);
        SemanticProperties.SetDescription(detalhe, "Incluir autor e data");

        var lista = new VerticalStackLayout { Spacing = 0 };
        void Montar()
        {
            lista.Clear();
            for (int i = 0; i < SessaoComentario.ModelosCarimbo.Length; i++)
            {
                int indice = i;
                var m = SessaoComentario.ModelosCarimbo[i];
                var marca = new Border { WidthRequest = 20, HeightRequest = 20, StrokeShape = new RoundRectangle { CornerRadius = 10 }, StrokeThickness = 2, BackgroundColor = Colors.Transparent, VerticalOptions = LayoutOptions.Center };
                TemaCor.Aplicar(marca, Border.StrokeProperty, indice == modelo ? "Acao" : "TextoSuave");
                if (indice == modelo) marca.Content = new Border { WidthRequest = 10, HeightRequest = 10, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 5 }, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, BackgroundColor = Color.FromArgb("#2F6FEB") };
                var rotulo = new Label { Text = m.Rotulo, FontSize = 16, VerticalOptions = LayoutOptions.Center };
                TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Texto");
                var amostra = new BoxView { WidthRequest = 12, HeightRequest = 12, CornerRadius = 2, VerticalOptions = LayoutOptions.Center, Color = m.Hex.Length > 0 ? Color.FromArgb(m.Hex) : Colors.Transparent };
                var grade = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], ColumnSpacing = 12, MinimumHeightRequest = 48, BackgroundColor = Colors.Transparent };
                grade.Add(marca);
                grade.Add(rotulo, 1);
                grade.Add(amostra, 2);
                SemanticProperties.SetDescription(grade, indice == modelo ? $"{m.Rotulo}, escolhido" : m.Rotulo);
                var toque = new TapGestureRecognizer();
                toque.Tapped += (_, _) => { modelo = indice; Montar(); Atualizar(); };
                grade.GestureRecognizers.Add(toque);
                lista.Add(grade);
            }
        }
        void Atualizar()
        {
            campoTexto.IsVisible = modelo == SessaoComentario.ModelosCarimbo.Length - 1;
            linhaDetalhe.IsVisible = !SessaoComentario.ModelosCarimbo[modelo].SempreDetalhe;
        }
        Montar();
        Atualizar();

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Puxador());
        pilha.Add(Titulo("Carimbo"));
        pilha.Add(lista);
        pilha.Add(campoTexto);
        pilha.Add(linhaDetalhe);
        var botoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        botoes.Add(BotaoSecundario("Cancelar", (_, _) => host.ShowSheet(null)));
        botoes.Add(BotaoPrimario("Usar este carimbo", (_, _) =>
        {
            bool livre = modelo == SessaoComentario.ModelosCarimbo.Length - 1;
            if (livre && string.IsNullOrWhiteSpace(campoTexto.Text)) { campoTexto.Focus(); host.ShowMessage("Digite o texto do carimbo."); return; }
            s.DefinirCarimbo(modelo, campoTexto.Text ?? "", detalhe.IsToggled);
            host.ShowSheet(null);
            host.ShowMessage("Toque na página onde o carimbo deve ficar.");
        }), 1);
        pilha.Add(botoes);
        host.ShowSheet(pilha, null);
    }

    // ------------------------------------------------------------------ comentário selecionado

    public static void MostrarFolhaComentario(IViewerHost host, SessaoComentario s, AnnotationInfo c)
    {
        var pilha = new VerticalStackLayout { Spacing = 4 };
        pilha.Add(Puxador());
        pilha.Add(Titulo(SessaoComentario.NomeDoTipo(c.Kind)));
        if (c.Author.Length > 0 || c.Modified is not null)
        {
            string autor = c.Author.Length > 0 ? c.Author : "";
            string data = c.Modified is { } d ? d.ToString("dd/MM/yyyy HH:mm") : "";
            pilha.Add(Legenda(string.Join(" · ", new[] { autor, data }.Where(x => x.Length > 0))));
        }

        bool temCor = c.Kind is not (AnnotationKind.Stamp or AnnotationKind.Other);
        if (temCor)
        {
            pilha.Add(Legenda(c.Kind == AnnotationKind.Highlight ? "Toque numa cor para trocar" : "Cor"));
            var paleta = c.Kind == AnnotationKind.Highlight ? SessaoComentario.PaletaRealce : SessaoComentario.Paleta;
            string atual = c.Color?.ToHex() ?? "";
            var linha = LinhaDeCores(paleta, atual, async hex => { host.ShowSheet(null); await s.TrocarCorAsync(c, hex); });
            ((View)linha).Margin = new Thickness(0, 8, 0, 8);
            pilha.Add(linha);
        }

        bool texto = c.Kind is AnnotationKind.TextBox or AnnotationKind.Note;
        if (c.Kind != AnnotationKind.Stamp)
        {
            string rotulo = texto ? "Editar o texto" : "Escrever um comentário";
            pilha.Add(Linha("comentar", rotulo, () =>
            {
                MostrarFolhaTexto(host, texto ? "Editar o texto" : "Comentário", c.Kind is AnnotationKind.Highlight or AnnotationKind.Underline or AnnotationKind.StrikeOut ? "" : c.Contents,
                    "Salvar", null, t => s.TrocarTextoAsync(c, t));
                return Task.CompletedTask;
            }));
        }
        if (c.Kind is AnnotationKind.Highlight or AnnotationKind.Underline or AnnotationKind.StrikeOut && c.Contents.Length > 0)
            pilha.Add(Linha("copiar", "Copiar texto marcado", async () => { host.ShowSheet(null); await s.CopiarTextoDoComentarioAsync(c); }));
        string excluir = c.Kind switch { AnnotationKind.Highlight => "Remover realce", AnnotationKind.Underline => "Remover sublinhado", AnnotationKind.StrikeOut => "Remover riscado", _ => "Excluir" };
        pilha.Add(Linha("lixo", excluir, () => s.ExcluirAsync(c), perigo: true));
        host.ShowSheet(pilha, null);
    }
}
