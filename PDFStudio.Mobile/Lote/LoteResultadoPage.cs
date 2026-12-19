using PDFStudio.Core;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Lote;

/// <summary>
/// O que cada arquivo do Lote virou (pronto, pulado ou com erro claro) e o que fazer com o que foi criado: salvar numa pasta (ou como um
/// arquivo), guardar no app ou compartilhar.
/// </summary>
internal sealed class LoteResultadoPage : ContentPage
{
    private readonly AcaoLote _acao;
    private readonly List<string> _arquivos;
    private readonly Label _aviso;
    private readonly TaskCompletionSource _fim = new();
    private bool _ocupada;

    private LoteResultadoPage(AcaoLote acao, ResultadoLote resultado, string pasta, int total, bool parou)
    {
        _acao = acao;
        Shell.SetNavBarIsVisible(this, false);

        // O que foi criado: tudo o que está na pasta de trabalho (dividir cria várias partes por arquivo), menos os temporários do Core.
        _arquivos = [.. Directory.EnumerateFiles(pasta).Where(f => !Path.GetFileName(f).StartsWith(".pdfstudio", StringComparison.Ordinal))
            .Order(StringComparer.OrdinalIgnoreCase)];

        var barra = new BarraTitulo { Titulo = acao.Titulo };
        barra.Voltar += async (_, _) => await FecharAsync();

        int erros = resultado.Itens.Count(i => !i.Ok);
        int pulados = resultado.Itens.Count(i => i.Ok && i.Output is null);
        int prontos = resultado.Itens.Count - erros - pulados;
        var corpo = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(16, 12, 16, 24) };
        corpo.Add(Texto(Titulo(prontos, pulados, erros, total, parou), 18, "Texto", FontAttributes.Bold));
        string criados = _arquivos.Count == 0 ? "Nenhum arquivo foi criado." : _arquivos.Count == 1 ? "1 arquivo criado." : $"{_arquivos.Count} arquivos criados.";
        corpo.Add(Texto(criados + (resultado.Resumo is null ? "" : " " + resultado.Resumo), 14, "TextoSuave"));
        if (parou) corpo.Add(Texto("Você parou o lote: os arquivos que faltavam não foram tocados.", 14, "Alerta"));
        foreach (var item in resultado.Itens) corpo.Add(Linha(item));

        _aviso = Texto("", 14, "Sucesso");
        _aviso.IsVisible = false;
        _aviso.HorizontalTextAlignment = TextAlignment.Center;

        var rodape = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(16, 8, 16, 16) };
        TemaCor.Aplicar(rodape, BackgroundColorProperty, "Superficie");
        rodape.Add(_aviso);
        if (_arquivos.Count > 0)
        {
            var salvar = Montagem.Botao(_arquivos.Count == 1 ? "Salvar como…" : "Salvar numa pasta…", true);
            salvar.Clicked += async (_, _) => await ComBotaoAsync(salvar, SalvarAsync);
            rodape.Add(salvar);

            var outros = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8 };
            int coluna = 0;
            if (acao.Extensao == ".pdf")
            {
                var guardar = Montagem.Botao("Guardar no app", false);
                guardar.Clicked += async (_, _) => await ComBotaoAsync(guardar, GuardarAsync);
                outros.Add(guardar, coluna++);
            }
            var compartilhar = Montagem.Botao("Compartilhar", false);
            compartilhar.Clicked += async (_, _) => await ComBotaoAsync(compartilhar, CompartilharAsync);
            outros.Add(compartilhar, coluna);
            if (coluna == 0) Grid.SetColumnSpan(compartilhar, 2);
            rodape.Add(outros);
        }
        var concluido = Montagem.Botao("Concluído", _arquivos.Count == 0);
        concluido.Clicked += async (_, _) => await FecharAsync();
        rodape.Add(concluido);

        var raiz = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)] };
        raiz.Add(barra, 0, 0);
        raiz.Add(new ScrollView { Content = corpo }, 0, 1);
        raiz.Add(rodape, 0, 2);
        Content = raiz;
    }

    public static async Task AbrirAsync(Page origem, AcaoLote acao, ResultadoLote resultado, string pasta, int total, bool parou)
    {
        var pagina = new LoteResultadoPage(acao, resultado, pasta, total, parou);
        await origem.Navigation.PushModalAsync(pagina);
        await pagina._fim.Task;
    }

    private static string Titulo(int prontos, int pulados, int erros, int total, bool parou)
    {
        if (parou) return $"Parado: {prontos + pulados + erros} de {total}";
        if (pulados == 0 && erros == 0) return prontos == 1 ? "Pronto" : $"Pronto: {prontos} arquivos";
        var partes = new List<string>();
        if (prontos > 0) partes.Add(prontos == 1 ? "1 pronto" : $"{prontos} prontos");
        if (pulados > 0) partes.Add(pulados == 1 ? "1 sem mudança" : $"{pulados} sem mudança");
        if (erros > 0) partes.Add(erros == 1 ? "1 com problema" : $"{erros} com problema");
        return partes.Count == 0 ? "Nada a fazer" : char.ToUpperInvariant(partes[0][0]) + string.Join(", ", partes)[1..];
    }

    private static View Linha(BatchItemResult item)
    {
        bool erro = !item.Ok;
        bool feito = item.Ok && item.Output is not null;
        string nome = Path.GetFileName(item.Input);
        var icone = Montagem.Ico(feito ? "check" : "alerta", erro ? "Perigo" : feito ? "Sucesso" : "Alerta", 22);
        icone.VerticalOptions = LayoutOptions.Start;
        icone.Margin = new Thickness(0, 2, 0, 0);

        var textos = new VerticalStackLayout { Spacing = 2 };
        var titulo = Texto(nome, 15, "Texto");
        titulo.LineBreakMode = LineBreakMode.MiddleTruncation;
        titulo.MaxLines = 1;
        textos.Add(titulo);
        string detalhe = erro ? item.Error! : feito
            ? item.Detail is { Length: > 0 } d && d.StartsWith('→') ? "Cópia " + d
              : (item.Detail is null ? "" : char.ToUpperInvariant(item.Detail[0]) + item.Detail[1..] + ". ") + "Gerou " + Path.GetFileName(item.Output!)
            : item.Detail is null ? "Pulado." : char.ToUpperInvariant(item.Detail[0]) + item.Detail[1..] + ". Nada foi criado para este arquivo.";
        textos.Add(Texto(detalhe, 13, erro ? "Perigo" : "TextoSuave"));

        var grade = new Grid { ColumnDefinitions = [new ColumnDefinition(32), new ColumnDefinition(GridLength.Star)], Padding = new Thickness(12, 10) };
        grade.Add(icone, 0);
        grade.Add(textos, 1);
        SemanticProperties.SetDescription(grade, $"{nome}. {(erro ? "Erro: " : "")}{detalhe}");
        return Montagem.Cartao([grade]);
    }

    private async Task ComBotaoAsync(Button botao, Func<Task> acao)
    {
        if (_ocupada) return;
        _ocupada = true;
        botao.IsEnabled = false;
        try { await acao(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Não foi possível concluir", Falhas.Mensagem(ex, "concluir"), "OK");
        }
        finally
        {
            botao.IsEnabled = true;
            _ocupada = false;
        }
    }

    private void Avisar(string texto)
    {
        _aviso.Text = texto;
        _aviso.IsVisible = true;
    }

    private async Task SalvarAsync()
    {
        if (_arquivos.Count == 1)
        {
            string? nome = await Resultados.SalvarComoAsync(_arquivos[0], Path.GetFileName(_arquivos[0]), _acao.Mime);
            if (nome is not null) Avisar($"Salvo em {nome}");
        }
        else if (await Resultados.SalvarNaPastaAsync(_arquivos, _acao.Mime) is { } gravados)
        {
            Avisar($"{gravados} arquivos salvos na pasta");
        }
    }

    private async Task GuardarAsync()
    {
        foreach (string arquivo in _arquivos) await Resultados.GuardarNaBibliotecaAsync(arquivo, Path.GetFileName(arquivo));
        Avisar(_arquivos.Count == 1 ? "Guardado: veja em Arquivos" : $"{_arquivos.Count} arquivos guardados: veja em Arquivos");
    }

    private Task CompartilharAsync() => Share.Default.RequestAsync(new ShareMultipleFilesRequest
    {
        Title = _acao.Titulo,
        Files = [.. _arquivos.Select(a => new ShareFile(a, _acao.Mime))],
    });

    private async Task FecharAsync()
    {
        _fim.TrySetResult();
        try { await Navigation.PopModalAsync(); } catch (InvalidOperationException) { }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = FecharAsync();
        return true;
    }

    private static Label Texto(string texto, double tamanho, string cor, FontAttributes atributos = FontAttributes.None)
    {
        var label = new Label { Text = texto, FontSize = tamanho, FontAttributes = atributos, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(label, Label.TextColorProperty, cor);
        return label;
    }
}
