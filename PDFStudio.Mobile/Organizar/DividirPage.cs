using PDFStudio.Core;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Organizar;

/// <summary>
/// Tela "Dividir": a cada página, por intervalos ("1-3, 4-6") ou só as páginas selecionadas. Os arquivos nascem numa pasta de
/// trabalho e depois a pessoa escolhe "Salvar numa pasta" ou "Guardar no app". Os nomes são os do programa do PC
/// (contrato_pagina_01.pdf, contrato_paginas_1-3.pdf).
/// </summary>
internal sealed class DividirPage : ContentPage
{
    private readonly string _arquivo, _nome;
    private readonly int[] _selecionadas;
    private readonly int _paginas;
    private readonly VerticalStackLayout _corpo = new() { Spacing = 8, Padding = new Thickness(16, 8, 16, 24) };
    private readonly Grid _ocupado = new();
    private readonly TaskCompletionSource _fim = new();
    private List<string> _gerados = [];
    private bool _trabalhando;

    private DividirPage(string arquivo, string nome, int paginas, int[] selecionadas)
    {
        _arquivo = arquivo;
        _nome = nome;
        _paginas = paginas;
        _selecionadas = selecionadas;
        Shell.SetNavBarIsVisible(this, false);

        var barra = new BarraTitulo { Titulo = "Dividir em arquivos" };
        barra.Voltar += async (_, _) => await FecharAsync();

        _ocupado.IsVisible = false;
        _ocupado.BackgroundColor = (Color)Application.Current!.Resources["Veu"];
        var giro = new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(giro, ActivityIndicator.ColorProperty, "Acao");
        _ocupado.Add(giro);
        _ocupado.GestureRecognizers.Add(new TapGestureRecognizer());

        var raiz = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)] };
        raiz.Add(barra, 0, 0);
        raiz.Add(new ScrollView { Content = _corpo }, 0, 1);
        Grid.SetRowSpan(_ocupado, 2);
        raiz.Add(_ocupado);
        Content = raiz;
        MostrarOpcoes();
    }

    /// <summary>Abre a tela de dividir sobre <paramref name="origem"/> e espera ela fechar.</summary>
    public static async Task AbrirAsync(Page origem, string arquivo, string nome, int[] selecionadas)
    {
        int paginas;
        try
        {
            if (await Task.Run(() => Campos.TemSenha(arquivo)))
            {
                await origem.DisplayAlertAsync("Não foi possível dividir", Campos.AvisoSenha, "OK");
                return;
            }
            paginas = await Task.Run(() => PdfOperations.GetPageCount(arquivo));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await origem.DisplayAlertAsync("Não foi possível dividir", "O arquivo está danificado ou não é um PDF.", "OK");
            return;
        }
        var pagina = new DividirPage(arquivo, nome, paginas, selecionadas);
        await origem.Navigation.PushModalAsync(pagina);
        await pagina._fim.Task;
    }

    private async Task FecharAsync()
    {
        if (_trabalhando) return;
        _fim.TrySetResult();
        try { await Navigation.PopModalAsync(); } catch (InvalidOperationException) { }
    }

    protected override bool OnBackButtonPressed()
    {
        if (!_trabalhando) _ = FecharAsync();
        return true;
    }

    // ------------------------------------------------------------------ opções

    private void MostrarOpcoes()
    {
        _corpo.Clear();
        _corpo.Add(Campos.Texto($"{_nome} · {_paginas} {(_paginas == 1 ? "página" : "páginas")}", 15, "TextoSuave"));
        _corpo.Add(Campos.Rotulo("Como dividir"));
        var opcoes = new List<string> { "Uma página em cada arquivo", "Por intervalos de páginas" };
        if (_selecionadas.Length > 0)
            opcoes.Add(_selecionadas.Length == 1 ? "Só a página selecionada, num arquivo" : $"Só as {_selecionadas.Length} páginas selecionadas, num arquivo");
        var modo = new Escolha(opcoes, _selecionadas.Length > 0 ? 2 : 0);
        _corpo.Add(modo);

        var intervalos = new VerticalStackLayout { Spacing = 4, IsVisible = modo.Selecionado == 1 };
        intervalos.Add(Campos.Rotulo("Intervalos (um arquivo para cada)"));
        var (caixa, faixa) = Campos.Entrada("", "Ex.: 1-3, 4-6, 7", Keyboard.Text);
        intervalos.Add(caixa);
        intervalos.Add(Campos.Texto("Cada intervalo separado por vírgula vira um arquivo. \"8-\" vai até o fim.", 13, "TextoSuave"));
        _corpo.Add(intervalos);
        modo.Mudou += i => intervalos.IsVisible = i == 1;

        var erro = Campos.Texto("", 14, "Perigo");
        erro.IsVisible = false;
        _corpo.Add(erro);
        var dividir = Campos.Botao("Dividir", true);
        dividir.Margin = new Thickness(0, 16, 0, 0);
        dividir.Clicked += async (_, _) =>
        {
            if (_trabalhando) return;
            erro.IsVisible = false;
            if (modo.Selecionado == 1)
            {
                try { PageRanges.Parse(faixa.Text ?? "", _paginas); }
                catch (FormatException ex) { erro.Text = ex.Message; erro.IsVisible = true; return; }
            }
            await DividirAsync(modo.Selecionado, (faixa.Text ?? "").Trim());
        };
        _corpo.Add(dividir);
    }

    private async Task DividirAsync(int modo, string intervalos)
    {
        _trabalhando = true;
        _ocupado.IsVisible = true;
        try
        {
            string pasta = Resultados.NovaPastaDeTrabalho();
            string copia = Path.Combine(pasta, Resultados.NomeSeguro(_nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? _nome : _nome + ".pdf"));
            string saida = Path.Combine(pasta, "partes");
            var selecionadas = _selecionadas;
            var gerados = await Task.Run(() =>
            {
                File.Copy(_arquivo, copia, overwrite: true); // o nome dos arquivos novos nasce do nome do original
                return modo switch
                {
                    0 => PdfOperations.SplitEveryPage(copia, saida),
                    1 => PdfOperations.SplitByRanges(copia, intervalos, saida),
                    _ => ExtrairSelecao(copia, saida, selecionadas),
                };
            });
            _gerados = gerados;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível dividir", "O PDF não pôde ser dividido. O arquivo original não foi alterado.", "OK");
            return;
        }
        finally
        {
            _trabalhando = false;
            _ocupado.IsVisible = false;
        }
        MostrarResultado();
    }

    private static List<string> ExtrairSelecao(string copia, string saida, int[] selecionadas)
    {
        Directory.CreateDirectory(saida);
        string faixas = Campos.Faixas(selecionadas);
        string destino = Path.Combine(saida, $"{Path.GetFileNameWithoutExtension(copia)} (páginas {faixas}).pdf");
        PdfOperations.ExtractPages(copia, faixas, destino);
        return [destino];
    }

    // ------------------------------------------------------------------ resultado

    private void MostrarResultado()
    {
        _corpo.Clear();
        int n = _gerados.Count;
        _corpo.Add(Campos.Texto(n == 1 ? "Ficou pronto 1 arquivo." : $"Ficaram prontos {n} arquivos.", 18));
        _corpo.Add(Campos.Rotulo("Arquivos"));
        var linhas = new List<View>();
        foreach (string g in _gerados.Take(200))
        {
            var info = new FileInfo(g);
            var pilha = new VerticalStackLayout { Padding = new Thickness(16, 8), Spacing = 2 };
            var nome = Campos.Texto(info.Name, 15);
            nome.LineBreakMode = LineBreakMode.MiddleTruncation;
            nome.MaxLines = 1;
            pilha.Add(nome);
            pilha.Add(Campos.Texto(Formatar(info.Length), 13, "TextoSuave"));
            linhas.Add(pilha);
        }
        _corpo.Add(Construtor.Grupo(linhas));
        if (n > 200) _corpo.Add(Campos.Texto($"E mais {n - 200} arquivos.", 13, "TextoSuave"));

        var estado = Campos.Texto("", 14, "Sucesso");
        estado.IsVisible = false;
        var pasta = Campos.Botao("Salvar numa pasta", true);
        pasta.Margin = new Thickness(0, 16, 0, 0);
        var app = Campos.Botao("Guardar no app", false);
        var fechar = Campos.Botao("Concluir", false);
        pasta.Clicked += async (_, _) => await SalvarNaPastaAsync(estado);
        app.Clicked += async (_, _) => await GuardarNoAppAsync(estado);
        fechar.Clicked += async (_, _) => await FecharAsync();
        _corpo.Add(pasta);
        _corpo.Add(app);
        _corpo.Add(fechar);
        _corpo.Add(estado);
    }

    private async Task SalvarNaPastaAsync(Label estado)
    {
        if (_trabalhando) return;
        _trabalhando = true;
        try
        {
            int? gravados = await Resultados.SalvarNaPastaAsync(_gerados, "application/pdf");
            if (gravados is null) return;
            estado.Text = gravados == 1 ? "1 arquivo salvo na pasta escolhida." : $"{gravados} arquivos salvos na pasta escolhida.";
            estado.IsVisible = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível salvar", "Os arquivos não foram gravados nessa pasta. Escolha outra pasta e tente de novo.", "OK");
        }
        finally { _trabalhando = false; }
    }

    private async Task GuardarNoAppAsync(Label estado)
    {
        if (_trabalhando) return;
        _trabalhando = true;
        _ocupado.IsVisible = true;
        try
        {
            foreach (string g in _gerados) await Resultados.GuardarNaBibliotecaAsync(g, Path.GetFileName(g));
            estado.Text = _gerados.Count == 1 ? "1 arquivo guardado. Ele aparece em Arquivos." : $"{_gerados.Count} arquivos guardados. Eles aparecem em Arquivos.";
            estado.IsVisible = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Não foi possível guardar", "Os arquivos não foram guardados no app. Confira se há espaço no aparelho.", "OK");
        }
        finally
        {
            _trabalhando = false;
            _ocupado.IsVisible = false;
        }
    }

    private static string Formatar(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => string.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), $"{bytes / 1024.0:0.#} KB"),
        _ => string.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), $"{bytes / 1024.0 / 1024.0:0.#} MB"),
    };
}
