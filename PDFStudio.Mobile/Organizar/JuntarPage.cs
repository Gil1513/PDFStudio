using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>
/// Tela "Juntar": a pessoa vai adicionando PDFs, muda a ordem com as setas, tira o que não quer e confirma.
/// Sem <c>executar</c>, devolve os caminhos na ordem; com <c>executar</c>, a tela fica aberta (com o aviso de espera)
/// enquanto o trabalho roda e só fecha se ele der certo.
/// </summary>
internal sealed class JuntarPage : ContentPage
{
    private sealed record Arq(string Caminho, string Nome, int Paginas);

    private readonly List<Arq> _lista = [];
    private readonly string? _fixo;
    private readonly int _minimo;
    private readonly string _textoBotao;
    private readonly Func<List<string>, Task<bool>>? _executar;
    private readonly TaskCompletionSource<List<string>?> _resultado = new();
    private readonly VerticalStackLayout _itens = new() { Spacing = 8, Padding = new Thickness(16, 12, 16, 24) };
    private readonly Button _confirmar;
    private readonly Grid _ocupado = new();
    private bool _trabalhando;

    private JuntarPage(string titulo, string textoBotao, int minimo, string? fixo, Func<List<string>, Task<bool>>? executar)
    {
        _textoBotao = textoBotao;
        _minimo = minimo;
        _fixo = fixo;
        _executar = executar;
        Shell.SetNavBarIsVisible(this, false);

        var barra = new BarraTitulo { Titulo = titulo };
        barra.Voltar += async (_, _) => await FecharAsync(null);

        var adicionar = Campos.Botao("Adicionar PDF", false);
        adicionar.Clicked += async (_, _) => await AdicionarAsync();
        _confirmar = Campos.Botao(textoBotao, true);
        _confirmar.Clicked += async (_, _) => await ConfirmarAsync();
        var rodape = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(16, 12, 16, 16), Children = { adicionar, _confirmar } };
        TemaCor.Aplicar(rodape, BackgroundColorProperty, "Superficie");

        _ocupado.IsVisible = false;
        _ocupado.BackgroundColor = (Color)Application.Current!.Resources["Veu"];
        var giro = new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(giro, ActivityIndicator.ColorProperty, "Acao");
        _ocupado.Add(giro);
        _ocupado.GestureRecognizers.Add(new TapGestureRecognizer());

        var raiz = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)] };
        raiz.Add(barra, 0, 0);
        raiz.Add(new ScrollView { Content = _itens }, 0, 1);
        raiz.Add(rodape, 0, 2);
        Grid.SetRowSpan(_ocupado, 3);
        raiz.Add(_ocupado);
        Content = raiz;
        Montar();
    }

    /// <summary>Abre a tela por cima de <paramref name="origem"/>. Devolve os caminhos escolhidos (null se cancelou).</summary>
    public static async Task<List<string>?> AbrirAsync(Page origem, string titulo, string textoBotao, int minimo, string? fixo,
        Func<List<string>, Task<bool>>? executar = null)
    {
        var pagina = new JuntarPage(titulo, textoBotao, minimo, fixo, executar);
        await origem.Navigation.PushModalAsync(pagina);
        return await pagina._resultado.Task;
    }

    private async Task FecharAsync(List<string>? resultado)
    {
        if (_trabalhando) return;
        _resultado.TrySetResult(resultado);
        try { await Navigation.PopModalAsync(); } catch (InvalidOperationException) { }
    }

    protected override bool OnBackButtonPressed()
    {
        if (!_trabalhando) _ = FecharAsync(null);
        return true;
    }

    private async Task AdicionarAsync()
    {
        if (_trabalhando) return;
        var arquivos = IPlatformApplication.Current!.Services.GetRequiredService<IFileService>();
        string? caminho = await arquivos.PickPdfAsync();
        if (caminho is null) return;
        _trabalhando = true;
        _ocupado.IsVisible = true;
        try
        {
            // PDF com senha: pede a senha e entra na lista uma cópia sem senha (o PDF juntado sai sem senha).
            _ocupado.IsVisible = false;
            string? legivel = await ArquivoComSenha.PrepararAsync(this, caminho);
            _ocupado.IsVisible = true;
            if (legivel is null) return;
            caminho = legivel;
            int paginas = await Task.Run(() => PdfOperations.GetPageCount(caminho));
            _lista.Add(new Arq(caminho, Path.GetFileName(caminho), paginas));
            Montar();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível usar este PDF", "O arquivo está danificado ou não é um PDF.", "OK");
        }
        finally
        {
            _trabalhando = false;
            _ocupado.IsVisible = false;
        }
    }

    private async Task ConfirmarAsync()
    {
        if (_trabalhando) return;
        if (_lista.Count < _minimo)
        {
            await DisplayAlertAsync("Faltam PDFs", _minimo == 1 ? "Adicione ao menos um PDF." : $"Adicione ao menos {_minimo} PDFs para juntar.", "OK");
            return;
        }
        var caminhos = _lista.Select(a => a.Caminho).ToList();
        if (_executar is null) { await FecharAsync(caminhos); return; }

        _trabalhando = true;
        _ocupado.IsVisible = true;
        bool ok;
        try { ok = await _executar(caminhos); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            ok = false;
            await DisplayAlertAsync("Não foi possível juntar", "Os PDFs não puderam ser juntados. Confira se algum está danificado e tente de novo.", "OK");
        }
        finally
        {
            _trabalhando = false;
            _ocupado.IsVisible = false;
        }
        if (ok) await FecharAsync(caminhos);
    }

    private void Montar()
    {
        _itens.Clear();
        int ordem = 1;
        if (_fixo is not null)
        {
            _itens.Add(Linha($"{ordem++}. {_fixo}", "Fica no começo", null));
        }
        for (int i = 0; i < _lista.Count; i++)
        {
            int k = i;
            var a = _lista[i];
            _itens.Add(Linha($"{ordem++}. {a.Nome}", $"{a.Paginas} {(a.Paginas == 1 ? "página" : "páginas")}", k));
        }
        if (_lista.Count == 0)
            _itens.Add(Campos.Texto(_fixo is null ? "Toque em \"Adicionar PDF\" para escolher os arquivos que vão ser juntados." : "Toque em \"Adicionar PDF\" para escolher o que vai no fim deste documento.", 15, "TextoSuave"));
        else
            _itens.Add(Campos.Texto("Use as setas para mudar a ordem.", 13, "TextoSuave"));
        _confirmar.IsEnabled = _lista.Count >= _minimo;
        _confirmar.Opacity = _confirmar.IsEnabled ? 1 : 0.5;
        int total = _lista.Sum(a => a.Paginas);
        _confirmar.Text = _lista.Count == 0 ? _textoBotao : $"{_textoBotao} ({total} {(total == 1 ? "página" : "páginas")})";
    }

    private View Linha(string titulo, string detalhe, int? indice)
    {
        var textos = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2 };
        var nome = Campos.Texto(titulo, 15);
        nome.LineBreakMode = LineBreakMode.MiddleTruncation;
        nome.MaxLines = 1;
        textos.Add(nome);
        textos.Add(Campos.Texto(detalhe, 13, "TextoSuave"));
        var grade = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(48), new ColumnDefinition(48), new ColumnDefinition(48)],
            MinimumHeightRequest = 56,
            Padding = new Thickness(12, 4, 4, 4),
        };
        grade.Add(textos, 0);
        if (indice is { } k)
        {
            grade.Add(Botao(new Seta(true), "Subir", k > 0, () => Mover(k, -1)), 1);
            grade.Add(Botao(new Seta(false), "Descer", k < _lista.Count - 1, () => Mover(k, 1)), 2);
            grade.Add(Botao(Fechar(), "Tirar da lista", true, () => { _lista.RemoveAt(k); Montar(); }), 3);
        }
        var cartao = new Border
        {
            StrokeThickness = 1,
            Padding = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = grade,
        };
        TemaCor.Aplicar(cartao, Border.BackgroundColorProperty, "Superficie");
        TemaCor.Aplicar(cartao, Border.StrokeProperty, "Borda");
        return cartao;
    }

    private static View Fechar()
    {
        var desenho = new Icone { Nome = "fechar" };
        TemaCor.Aplicar(desenho, Icone.CorProperty, "Texto");
        return desenho;
    }

    private static View Botao(View desenho, string descricao, bool ativo, Action acao)
    {
        var botao = new Grid { WidthRequest = 48, HeightRequest = 48, BackgroundColor = Colors.Transparent, Opacity = ativo ? 1 : 0.3, Children = { desenho } };
        SemanticProperties.SetDescription(botao, descricao);
        if (ativo)
        {
            var toque = new TapGestureRecognizer();
            toque.Tapped += (_, _) => acao();
            botao.GestureRecognizers.Add(toque);
        }
        return botao;
    }

    private void Mover(int indice, int passo)
    {
        int novo = indice + passo;
        if (novo < 0 || novo >= _lista.Count) return;
        (_lista[indice], _lista[novo]) = (_lista[novo], _lista[indice]);
        Montar();
    }
}
