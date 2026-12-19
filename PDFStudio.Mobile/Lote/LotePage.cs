using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Organizar;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Lote;

/// <summary>
/// Lote (aba Ferramentas): a pessoa escolhe vários PDFs (ou fotos), tira o que não quer, muda a ordem, escolhe a ação e segue para as
/// opções e o andamento. PDF com senha pede a senha ao entrar na lista e passa a valer uma cópia sem senha.
/// </summary>
internal sealed class LotePage : ContentPage
{
    private readonly List<Entrada> _lista = [];
    private readonly string _pasta = Entradas.NovaPasta();
    private readonly VerticalStackLayout _itens = new() { Spacing = 0 };
    private readonly Border _cartao;
    private readonly Label _vazio;
    private readonly Label _nota;
    private readonly GrupoEscolha _acoes;
    private readonly Button _continuar;
    private readonly Grid _ocupado = new();
    private bool _trabalhando;

    private LotePage()
    {
        Shell.SetNavBarIsVisible(this, false);
        var barra = new BarraTitulo { Titulo = "Lote" };
        barra.Voltar += async (_, _) => await FecharAsync();

        _vazio = Montagem.Legenda("Toque em \"Adicionar PDFs\" para escolher os arquivos. Dá para escolher vários de uma vez.");
        _vazio.Margin = new Thickness(16);
        _cartao = new Border
        {
            StrokeThickness = 1,
            Padding = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = _itens,
        };
        Montagem.Tema(_cartao, Border.BackgroundColorProperty, "Superficie");
        Montagem.Tema(_cartao, Border.StrokeProperty, "Borda");

        var adicionarPdfs = Montagem.Botao("Adicionar PDFs", false);
        adicionarPdfs.Clicked += async (_, _) => await AdicionarAsync(imagens: false);
        var adicionarFotos = Montagem.Botao("Adicionar fotos", false);
        adicionarFotos.Clicked += async (_, _) => await AdicionarAsync(imagens: true);
        var botoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8 };
        botoes.Add(adicionarPdfs, 0);
        botoes.Add(adicionarFotos, 1);

        _nota = Montagem.Legenda("", "Alerta");
        _acoes = new GrupoEscolha([.. Acoes.Todas.Select(a => (a.Titulo, (string?)a.Detalhe))], 0);
        _acoes.Mudou += (_, _) => Montar();

        var corpo = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(16, 0, 16, 24) };
        corpo.Add(Montagem.Rotulo("Arquivos"));
        corpo.Add(_cartao);
        corpo.Add(botoes);
        corpo.Add(_nota);
        corpo.Add(Montagem.Rotulo("O que fazer com todos"));
        corpo.Add(_acoes);

        _continuar = Montagem.Botao("Continuar", true);
        _continuar.Clicked += async (_, _) => await ContinuarAsync();
        var rodape = new VerticalStackLayout { Padding = new Thickness(16, 8, 16, 16), Children = { _continuar } };
        Montagem.Tema(rodape, BackgroundColorProperty, "Superficie");

        _ocupado.IsVisible = false;
        _ocupado.BackgroundColor = (Color)Application.Current!.Resources["Veu"];
        var giro = new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        Montagem.Tema(giro, ActivityIndicator.ColorProperty, "Acao");
        _ocupado.Add(giro);
        _ocupado.GestureRecognizers.Add(new TapGestureRecognizer());

        var raiz = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)] };
        raiz.Add(barra, 0, 0);
        raiz.Add(new ScrollView { Content = corpo }, 0, 1);
        raiz.Add(rodape, 0, 2);
        Grid.SetRowSpan(_ocupado, 3);
        raiz.Add(_ocupado);
        Content = raiz;
        Montar();
    }

    public static Task AbrirAsync(Page origem) => origem.Navigation.PushModalAsync(new LotePage());

    private async Task FecharAsync()
    {
        if (_trabalhando) return;
        Entradas.Apagar(_pasta);
        try { await Navigation.PopModalAsync(); } catch (InvalidOperationException) { }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = FecharAsync();
        return true;
    }

    // ------------------------------------------------------------------ lista

    private async Task AdicionarAsync(bool imagens)
    {
        if (_trabalhando) return;
        _trabalhando = true;
        var falhas = new List<string>();
        try
        {
            var escolhidos = await Entradas.EscolherAsync(imagens, _pasta);
            if (escolhidos.Count == 0) return;
            foreach (var (caminho, nome) in escolhidos)
            {
                try
                {
                    if (imagens)
                    {
                        _lista.Add(new Entrada(caminho, nome, true, new FileInfo(caminho).Length, 0));
                        continue;
                    }
                    // PDF com senha: pede a senha e entra na lista uma cópia sem senha.
                    string? legivel = await ArquivoComSenha.PrepararAsync(this, caminho, nome);
                    if (legivel is null) continue;
                    _ocupado.IsVisible = true;
                    int paginas = await Task.Run(() => PdfOperations.GetPageCount(legivel));
                    _lista.Add(new Entrada(legivel, nome, false, new FileInfo(legivel).Length, paginas));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    falhas.Add(nome);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Lote", Falhas.Mensagem(ex, "ler os arquivos"), "OK");
        }
        finally
        {
            _ocupado.IsVisible = false;
            _trabalhando = false;
            Montar();
        }
        if (falhas.Count > 0)
            await DisplayAlertAsync("Não foi possível usar", "Estes arquivos estão danificados ou não são " + (imagens ? "fotos" : "PDFs") + ": " + string.Join(", ", falhas) + ".", "OK");
    }

    private void Montar()
    {
        _itens.Clear();
        if (_lista.Count == 0) _itens.Add(_vazio);
        for (int i = 0; i < _lista.Count; i++)
        {
            if (i > 0)
            {
                var divisoria = new BoxView { HeightRequest = 1, Margin = new Thickness(16, 0, 0, 0) };
                Montagem.Tema(divisoria, BoxView.ColorProperty, "Borda");
                _itens.Add(divisoria);
            }
            _itens.Add(Linha(i));
        }

        var acao = Acoes.Todas[_acoes.Selecionado];
        int fora = _lista.Count(e => e.Imagem != acao.Imagens);
        _nota.IsVisible = fora > 0;
        _nota.Text = fora == 0 ? "" : acao.Imagens
            ? $"{fora} {(fora == 1 ? "PDF da lista não entra" : "PDFs da lista não entram")} nesta ação: ela usa só fotos."
            : $"{fora} {(fora == 1 ? "foto da lista não entra" : "fotos da lista não entram")} nesta ação: ela usa só PDFs.";
        int servem = _lista.Count - fora;
        _continuar.Text = servem == 0 ? "Continuar" : $"Continuar ({servem} {(servem == 1 ? "arquivo" : "arquivos")})";
    }

    private View Linha(int indice)
    {
        var item = _lista[indice];
        var nome = Montagem.Legenda(item.Nome);
        nome.FontSize = 15;
        Montagem.Tema(nome, Label.TextColorProperty, "Texto");
        nome.LineBreakMode = LineBreakMode.MiddleTruncation;
        nome.MaxLines = 1;
        string detalhe = item.Imagem ? $"Foto · {Formatacao.Tamanho(item.Bytes)}" : $"{item.Paginas} {(item.Paginas == 1 ? "página" : "páginas")} · {Formatacao.Tamanho(item.Bytes)}";
        var textos = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2, Children = { nome, Montagem.Legenda(detalhe) } };

        var grade = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(48), new ColumnDefinition(48), new ColumnDefinition(48)],
            MinimumHeightRequest = 56,
            Padding = new Thickness(16, 4, 4, 4),
        };
        grade.Add(textos, 0);
        grade.Add(Botao(new Seta(true), "Subir", indice > 0, () => Mover(indice, -1)), 1);
        grade.Add(Botao(new Seta(false), "Descer", indice < _lista.Count - 1, () => Mover(indice, 1)), 2);
        var fechar = new Icone { Nome = "fechar" };
        Montagem.Tema(fechar, Icone.CorProperty, "Texto");
        grade.Add(Botao(fechar, $"Tirar {item.Nome} da lista", true, () => { _lista.RemoveAt(indice); Montar(); }), 3);
        return grade;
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

    // ------------------------------------------------------------------ continuar

    private async Task ContinuarAsync()
    {
        if (_trabalhando) return;
        var acao = Acoes.Todas[_acoes.Selecionado];
        var servem = _lista.Where(e => e.Imagem == acao.Imagens).ToList();
        if (servem.Count < acao.Minimo)
        {
            string quem = acao.Imagens ? "foto" : "PDF";
            string texto = acao.Minimo == 1
                ? $"Adicione ao menos {(acao.Imagens ? "uma foto" : "um PDF")} à lista."
                : $"Adicione ao menos {acao.Minimo} {quem}s à lista para \"{acao.Titulo}\".";
            await DisplayAlertAsync(acao.Titulo, texto, "OK");
            return;
        }
        _trabalhando = true;
        try { await LoteExecucao.AbrirAsync(this, acao, servem); }
        finally { _trabalhando = false; }
    }
}
