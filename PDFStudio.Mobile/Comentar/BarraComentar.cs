using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Comentar;

/// <summary>
/// A barra de ferramentas do modo Comentar (tela "Comentar" de telas.html): no lugar da barra de modos. À esquerda a
/// bolinha da cor (abre a folha de cor e espessura), no meio as ferramentas (rolam de lado) e à direita "Concluído".
/// </summary>
public sealed class BarraComentar : Grid
{
    // Cursor de seta: a única peça que não está em Controls/IconData.
    private const string CaminhoCursor = "M5 3 L19 10 L12.5 12.5 L10 19 Z";

    private static readonly Ferramenta[] Ferramentas =
    [
        Ferramenta.Selecionar, Ferramenta.Realcar, Ferramenta.Sublinhar, Ferramenta.Riscar, Ferramenta.Caneta,
        Ferramenta.Forma, Ferramenta.Texto, Ferramenta.Nota, Ferramenta.Carimbo,
    ];

    private readonly SessaoComentario _sessao;
    private readonly Dictionary<Ferramenta, (Border Fundo, View Icone, Label Rotulo)> _botoes = [];
    private readonly Border _bolinha;
    private readonly Grid _bolinhaGrade;
    private readonly ScrollView _rolagem;

    public BarraComentar(SessaoComentario sessao)
    {
        _sessao = sessao;
        HeightRequest = 73;
        RowDefinitions = [new RowDefinition(1), new RowDefinition(72)];
        TemaCor.Aplicar(this, BackgroundColorProperty, "Superficie");
        var linha = new BoxView { HeightRequest = 1 };
        TemaCor.Aplicar(linha, BoxView.ColorProperty, "Borda");
        Add(linha);

        var corpo = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)] };
        Grid.SetRow((BindableObject)corpo, 1);
        Add(corpo);

        // bolinha da cor
        _bolinha = new Border { WidthRequest = 28, HeightRequest = 28, StrokeShape = new RoundRectangle { CornerRadius = 14 }, StrokeThickness = 1, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(_bolinha, Border.StrokeProperty, "Borda");
        _bolinhaGrade = new Grid { WidthRequest = 56, HeightRequest = 64, Children = { _bolinha } };
        SemanticProperties.SetDescription(_bolinhaGrade, "Cor e espessura");
        var tocarCor = new TapGestureRecognizer();
        tocarCor.Tapped += (_, _) => _sessao.AbrirFolhaEstilo();
        _bolinhaGrade.GestureRecognizers.Add(tocarCor);
        corpo.Add(_bolinhaGrade);

        // ferramentas
        var pilha = new HorizontalStackLayout { Spacing = 2, Padding = new Thickness(4, 4) };
        foreach (var f in Ferramentas) pilha.Add(Botao(f));
        _rolagem = new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = pilha };
        Grid.SetColumn((BindableObject)_rolagem, 1);
        corpo.Add(_rolagem);

        // concluído
        var concluido = new Button { Text = "Concluído", HeightRequest = 44, CornerRadius = 22, FontSize = 14, FontAttributes = FontAttributes.Bold, Padding = new Thickness(16, 0), Margin = new Thickness(4, 0, 12, 0), VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(concluido, Button.BackgroundColorProperty, "Acao");
        TemaCor.Aplicar(concluido, Button.TextColorProperty, "SobreAcao");
        SemanticProperties.SetDescription(concluido, "Concluído, voltar a ler o documento");
        concluido.Clicked += async (_, _) => await _sessao.SairAsync();
        Grid.SetColumn((BindableObject)concluido, 2);
        corpo.Add(concluido);

        _sessao.EstadoMudou += Atualizar;
        Unloaded += (_, _) => _sessao.EstadoMudou -= Atualizar;
        Atualizar();
    }

    private View Botao(Ferramenta f)
    {
        View icone = f == Ferramenta.Selecionar ? new IconeCaminho(CaminhoCursor) : new Icone { Nome = f.Icone() };
        var rotulo = new Label { Text = f.Nome(), FontSize = 11, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.NoWrap };
        var fundo = new Border
        {
            WidthRequest = 60, HeightRequest = 60, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { icone, rotulo } },
        };
        SemanticProperties.SetDescription(fundo, f.Nome());
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await _sessao.EscolherAsync(f);
        fundo.GestureRecognizers.Add(toque);
        _botoes[f] = (fundo, icone, rotulo);
        return fundo;
    }

    private void Atualizar()
    {
        foreach (var (f, (fundo, icone, rotulo)) in _botoes)
        {
            bool ativa = f == _sessao.Ferramenta;
            TemaCor.Aplicar(fundo, Border.BackgroundColorProperty, ativa ? "AcaoSuave" : "Superficie");
            string cor = ativa ? "Acao" : "Texto";
            TemaCor.Aplicar(rotulo, Label.TextColorProperty, cor);
            if (icone is Icone i) TemaCor.Aplicar(i, Icone.CorProperty, cor);
            else if (icone is IconeCaminho c) TemaCor.Aplicar(c, IconeCaminho.CorProperty, cor);
            SemanticProperties.SetDescription(fundo, ativa ? $"{f.Nome()}, ativa" : f.Nome());
        }
        if (_botoes.TryGetValue(_sessao.Ferramenta, out var ativo))
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(80), () => { try { _ = _rolagem.ScrollToAsync(ativo.Fundo, ScrollToPosition.MakeVisible, true); } catch (Exception) { } });
        bool comCor = _sessao.Ferramenta is not (Ferramenta.Selecionar or Ferramenta.Ler);
        _bolinhaGrade.IsVisible = comCor;
        if (comCor)
        {
            try { _bolinha.BackgroundColor = Color.FromArgb(_sessao.CorHex); } catch { }
        }
    }
}
