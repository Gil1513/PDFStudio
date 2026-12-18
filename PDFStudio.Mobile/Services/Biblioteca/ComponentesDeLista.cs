using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using PDFStudio.Mobile.Controls;

namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>Cores do tema para telas montadas em código (a mesma chave de Colors.xaml usada em {t:Tema ...}).</summary>
internal static class TemaCodigo
{
    public static (Color Claro, Color Escuro) Par(string chave)
    {
        var r = Application.Current!.Resources;
        if (!r.TryGetValue(chave + "Claro", out var claro) || !r.TryGetValue(chave + "Escuro", out var escuro))
            throw new KeyNotFoundException($"Cor de tema '{chave}' não existe em Colors.xaml.");
        return ((Color)claro, (Color)escuro);
    }

    public static void Cor(BindableObject alvo, BindableProperty propriedade, string chave)
    {
        var (claro, escuro) = Par(chave);
        alvo.SetAppThemeColor(propriedade, claro, escuro);
    }

    public static void Traco(Border alvo, string chave)
    {
        var (claro, escuro) = Par(chave);
        alvo.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(claro), new SolidColorBrush(escuro));
    }
}

/// <summary>Uma área que avisa toque e toque longo (o MAUI não tem toque longo pronto): usa os eventos do Android.</summary>
public sealed class AreaDeToque : Grid
{
    public event EventHandler? Toque;
    public event EventHandler? ToqueLongo;

    protected override void OnHandlerChanging(HandlerChangingEventArgs args)
    {
        if (args.OldHandler?.PlatformView is Android.Views.View antigo)
        {
            antigo.Click -= AoClicar;
            antigo.LongClick -= AoClicarLongo;
        }
        base.OnHandlerChanging(args);
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler?.PlatformView is Android.Views.View v)
        {
            v.Clickable = true;
            v.LongClickable = true;
            v.Click += AoClicar;
            v.LongClick += AoClicarLongo;
        }
    }

    private void AoClicar(object? sender, EventArgs e) => Toque?.Invoke(this, EventArgs.Empty);

    private void AoClicarLongo(object? sender, Android.Views.View.LongClickEventArgs e)
    {
        e.Handled = true;
        (sender as Android.Views.View)?.PerformHapticFeedback(Android.Views.FeedbackConstants.LongPress);
        ToqueLongo?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Estrela de favorito: cheia na cor de estrela quando marcada, só o contorno quando não.</summary>
public sealed class EstrelaView : GraphicsView
{
    public static readonly BindableProperty AtivaProperty =
        BindableProperty.Create(nameof(Ativa), typeof(bool), typeof(EstrelaView), false, propertyChanged: (b, _, _) => ((EstrelaView)b).Invalidate());

    public bool Ativa { get => (bool)GetValue(AtivaProperty); set => SetValue(AtivaProperty, value); }

    private static readonly PathF Caminho = PathBuilder.Build(IconData.Paths["estrela"]);

    public EstrelaView()
    {
        WidthRequest = 24;
        HeightRequest = 24;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        InputTransparent = true;
        Drawable = new Desenho(this);
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= AoMudarTema;
            if (Handler is not null) app.RequestedThemeChanged += AoMudarTema;
        }
    }

    private void AoMudarTema(object? sender, AppThemeChangedEventArgs e) => Invalidate();

    private sealed class Desenho(EstrelaView dono) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirty)
        {
            bool escuro = Application.Current?.RequestedTheme == AppTheme.Dark;
            var (claro, esc) = TemaCodigo.Par(dono.Ativa ? "Estrela" : "TextoSuave");
            var cor = escuro ? esc : claro;
            canvas.SaveState();
            canvas.Scale(dirty.Width / 24f, dirty.Height / 24f);
            canvas.StrokeColor = cor;
            canvas.StrokeSize = 2;
            canvas.StrokeLineJoin = LineJoin.Round;
            if (dono.Ativa) { canvas.FillColor = cor; canvas.FillPath(Caminho); }
            canvas.DrawPath(Caminho);
            canvas.RestoreState();
        }
    }
}

/// <summary>A linha de um documento: miniatura, nome, detalhe, estrela e menu ⋮. Toque abre; toque longo abre o menu.</summary>
public sealed class LinhaDocumento : ContentView
{
    public LinhaDocumento(Action<ItemDocumento> abrir, Action<ItemDocumento> menu, Action<ItemDocumento> estrela)
    {
        var imagem = new Image { Aspect = Aspect.AspectFill };
        imagem.SetBinding(Image.SourceProperty, nameof(ItemDocumento.Miniatura));
        var moldura = new Border
        {
            WidthRequest = 40, HeightRequest = 52, Padding = 0, StrokeThickness = 1, VerticalOptions = LayoutOptions.Center,
            StrokeShape = new RoundRectangle { CornerRadius = 4 }, Content = imagem,
        };
        TemaCodigo.Cor(moldura, BackgroundColorProperty, "SuperficieElevada");
        TemaCodigo.Traco(moldura, "Borda");

        var nome = new Label { FontSize = 16, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation };
        TemaCodigo.Cor(nome, Label.TextColorProperty, "Texto");
        nome.SetBinding(Label.TextProperty, nameof(ItemDocumento.Nome));
        var detalhe = new Label { FontSize = 13, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation };
        TemaCodigo.Cor(detalhe, Label.TextColorProperty, "TextoSuave");
        detalhe.SetBinding(Label.TextProperty, nameof(ItemDocumento.Detalhe));

        var principal = new AreaDeToque { ColumnSpacing = 12, VerticalOptions = LayoutOptions.Fill };
        principal.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
        principal.Add(moldura, 0);
        principal.Add(new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2, Children = { nome, detalhe } }, 1);
        principal.Toque += (_, _) => { if (BindingContext is ItemDocumento i) abrir(i); };
        principal.ToqueLongo += (_, _) => { if (BindingContext is ItemDocumento i) menu(i); };

        var estrelaView = new EstrelaView();
        estrelaView.SetBinding(EstrelaView.AtivaProperty, nameof(ItemDocumento.Favorito));
        var botaoEstrela = Botao(estrelaView, "Favoritar ou desfavoritar", () => { if (BindingContext is ItemDocumento i) estrela(i); });
        var botaoMais = Botao(new Icone { Nome = "mais" }, "Mais opções do documento", () => { if (BindingContext is ItemDocumento i) menu(i); });
        TemaCodigo.Cor((Icone)botaoMais.Children[0], Icone.CorProperty, "TextoSuave");

        var linha = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.End, Margin = new Thickness(0, 0, 12, 0) };
        TemaCodigo.Cor(linha, BoxView.ColorProperty, "Borda");

        var raiz = new Grid { MinimumHeightRequest = 68, Padding = new Thickness(16, 8, 4, 8) };
        raiz.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(48), new ColumnDefinition(48)];
        raiz.Add(principal, 0);
        raiz.Add(botaoEstrela, 1);
        raiz.Add(botaoMais, 2);
        var conteudo = new Grid { Children = { raiz, linha } };
        Content = conteudo;
    }

    private static Grid Botao(View filho, string descricao, Action aoTocar)
    {
        var g = new Grid { WidthRequest = 48, HeightRequest = 48, VerticalOptions = LayoutOptions.Center, Children = { filho } };
        SemanticProperties.SetDescription(g, descricao);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => aoTocar();
        g.GestureRecognizers.Add(toque);
        return g;
    }
}

/// <summary>Aviso curto no rodapé (some sozinho depois de uns segundos).</summary>
public sealed class AvisoRapido : Border
{
    private readonly Label _texto = new() { FontSize = 14, MaxLines = 3 };
    private IDispatcherTimer? _timer;

    public AvisoRapido()
    {
        IsVisible = false;
        InputTransparent = true;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.End;
        Margin = new Thickness(16, 0, 16, 88);
        Padding = new Thickness(16, 10);
        StrokeThickness = 0;
        StrokeShape = new RoundRectangle { CornerRadius = 12 };
        TemaCodigo.Cor(this, BackgroundColorProperty, "Texto");
        TemaCodigo.Cor(_texto, Label.TextColorProperty, "Fundo");
        Content = _texto;
    }

    public void Mostrar(string texto)
    {
        _texto.Text = texto;
        IsVisible = true;
        _timer ??= Dispatcher.CreateTimer();
        _timer.Stop();
        _timer.Interval = TimeSpan.FromSeconds(4);
        _timer.IsRepeating = false;
        _timer.Tick -= Esconder;
        _timer.Tick += Esconder;
        _timer.Start();
    }

    private void Esconder(object? sender, EventArgs e) => IsVisible = false;
}
