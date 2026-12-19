using PDFStudio.Core;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>
/// Tarja (redação, <see cref="PdfRedaction"/>): marca áreas (uma por vez, em qualquer página), mostra a lista com o texto que cada
/// uma cobre, deixa tirar a última, e aplica tudo de uma vez: o que está embaixo é apagado do arquivo e a tarja cobre.
/// </summary>
internal sealed class Tarja
{
    private static readonly (string Nome, AnnotationColor Cor, string Hex)[] Cores =
    [
        ("Preto", new AnnotationColor(0, 0, 0), "#000000"),
        ("Cinza", new AnnotationColor(85, 85, 85), "#555555"),
        ("Branco", new AnnotationColor(255, 255, 255), "#FFFFFF"),
        ("Vermelho", new AnnotationColor(179, 38, 30), "#B3261E"),
    ];

    private sealed record Marca(RedactionArea Area, string Cobre);

    private readonly IViewerHost _host;
    private readonly List<Marca> _marcas = [];
    private int _cor;

    private Tarja(IViewerHost host) => _host = host;

    public static Task AbrirAsync(IViewerHost host)
    {
        new Tarja(host).Mostrar();
        return Task.CompletedTask;
    }

    private void Mostrar()
    {
        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Tarja"));
        pilha.Add(Ui.Aviso("A tarja apaga de vez o que está embaixo dela: letras, imagens (a parte coberta), desenhos, comentários, links e campos. " +
                           "Até salvar, o botão de desfazer volta atrás; depois de salvar, o que foi apagado não pode ser recuperado."));
        if (_marcas.Count == 0)
        {
            pilha.Add(Ui.Corpo("Marque as áreas que devem ficar cobertas. Dá para marcar várias, em páginas diferentes."));
        }
        else
        {
            pilha.Add(Ui.Rotulo($"{Ui.Plural(_marcas.Count, "área marcada", "áreas marcadas")}"));
            for (int i = 0; i < _marcas.Count; i++)
            {
                int indice = i;
                var m = _marcas[i];
                double cmL = m.Area.Width / 72 * 2.54, cmA = m.Area.Height / 72 * 2.54;
                pilha.Add(Ui.Linha("tarja", $"Página {m.Area.Page + 1} · {cmL:0.#} × {cmA:0.#} cm", m.Cobre, () =>
                {
                    _marcas.RemoveAt(indice);
                    Mostrar();
                    return Task.CompletedTask;
                }, seta: false));
            }
            pilha.Add(Ui.Legenda("Toque numa área da lista para tirá-la."));
        }

        pilha.Add(Ui.Rotulo("Cor da tarja"));
        var cores = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        for (int i = 0; i < Cores.Length; i++)
        {
            int indice = i;
            var (nome, _, hex) = Cores[i];
            bool escolhida = i == _cor;
            var miolo = new Border { WidthRequest = 28, HeightRequest = 28, StrokeThickness = 1, Stroke = Colors.Black.WithAlpha(0.2f), BackgroundColor = Color.FromArgb(hex), StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 }, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
            var anel = new Border { WidthRequest = 48, HeightRequest = 48, StrokeThickness = escolhida ? 2 : 0, BackgroundColor = Colors.Transparent, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 24 }, Content = miolo, Margin = new Thickness(0, 0, 8, 0) };
            if (escolhida) TemaCor.Aplicar(anel, Border.StrokeProperty, "Acao");
            SemanticProperties.SetDescription(anel, escolhida ? $"{nome}, escolhida" : nome);
            var toque = new TapGestureRecognizer();
            toque.Tapped += (_, _) => { _cor = indice; Mostrar(); };
            anel.GestureRecognizers.Add(toque);
            cores.Add(anel);
        }
        pilha.Add(cores);

        pilha.Add(Ui.BotaoSecundario(_marcas.Count == 0 ? "Marcar uma área" : "Marcar outra área", async (_, _) => await MarcarAsync()));
        var aplicar = Ui.BotaoPrimario("Aplicar tarja", async (_, _) => await AplicarAsync(), perigo: true);
        aplicar.IsEnabled = _marcas.Count > 0;
        aplicar.Opacity = _marcas.Count > 0 ? 1 : 0.4;
        var desfazer = Ui.BotaoSecundario("Desfazer a última", (_, _) => { if (_marcas.Count > 0) _marcas.RemoveAt(_marcas.Count - 1); Mostrar(); });
        desfazer.IsEnabled = _marcas.Count > 0;
        desfazer.Opacity = _marcas.Count > 0 ? 1 : 0.4;
        pilha.Add(Ui.Botoes(desfazer, aplicar));
        pilha.Add(Ui.BotaoSecundario("Cancelar", (_, _) => _host.ShowSheet(null)));
        _host.ShowSheet(pilha);
    }

    private async Task MarcarAsync()
    {
        _host.ShowSheet(null);
        var e = await _host.Comentarios.EscolherAreaAsync(_marcas.Count == 0 ? "Arraste para marcar a área que vai ficar coberta." : "Arraste para marcar mais uma área.");
        if (e is { } r)
        {
            var area = new RedactionArea(r.Pagina, r.Area.X, r.Area.Y, r.Area.Width, r.Area.Height);
            string cobre = await Task.Run(() => TextoCoberto(_host.CurrentFile, area));
            _marcas.Add(new Marca(area, cobre));
        }
        Mostrar();
    }

    /// <summary>Uma amostra do texto que a área cobre, para a pessoa conferir antes de apagar.</summary>
    private static string TextoCoberto(string arquivo, RedactionArea area)
    {
        try
        {
            var palavras = PdfTextLayout.Words(arquivo, area.Page)
                .Where(w => area.Contains(w.X + w.Width / 2, w.Y + w.Height / 2)).Select(w => w.Text).ToList();
            if (palavras.Count == 0) return "Sem texto aqui (pode ter imagem ou desenho).";
            string amostra = string.Join(' ', palavras.Take(8));
            return palavras.Count > 8 ? $"Cobre: {amostra}…" : $"Cobre: {amostra}";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return "";
        }
    }

    private async Task AplicarAsync()
    {
        if (_marcas.Count == 0) return;
        int paginas = _marcas.Select(m => m.Area.Page).Distinct().Count();
        bool sim = await Ui.Confirmar(_host, "Aplicar a tarja?",
            $"{Ui.Plural(_marcas.Count, "área vai ficar coberta", "áreas vão ficar cobertas")} ({Ui.Plural(paginas, "página", "páginas")}), e o que estiver embaixo será apagado do arquivo. " +
            "Se alguma coisa não puder ser apagada com segurança (por exemplo, uma imagem num formato especial), o app avisa e não altera nada. " +
            "Até salvar, o botão de desfazer volta atrás.", "Aplicar tarja", perigo: true);
        if (!sim) { Mostrar(); return; }

        var areas = _marcas.Select(m => m.Area).ToList();
        var cor = Cores[_cor].Cor;
        // A redação roda antes, num arquivo à parte: se o Core recusar (conteúdo que não dá para apagar com segurança) a pessoa lê o motivo
        // e o documento nem é tocado. Só depois entra pelo ApplyAsync (um passo de desfazer).
        string temp = Path.Combine(Resultados.NovaPastaDeTrabalho(), "tarja.pdf");
        RedactionResult resultado;
        try
        {
            resultado = await Task.Run(() => PdfRedaction.Apply(_host.CurrentFile, areas, temp, cor, JpegAndroid.DecodificarPixels));
        }
        catch (RedactionException ex)
        {
            Ui.Mensagem(_host, "A tarja não foi aplicada", $"{ex.Message} Nada foi alterado no documento.", "alerta");
            return;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Ui.Mensagem(_host, "A tarja não foi aplicada", "Não foi possível apagar o que está embaixo das áreas. Nada foi alterado no documento.", "alerta");
            return;
        }
        await _host.ApplyAsync((entrada, saida) => File.Copy(temp, saida, overwrite: true), "Aplicar tarja");
        var partes = new List<string>();
        if (resultado.Letters > 0) partes.Add(Ui.Plural(resultado.Letters, "letra apagada", "letras apagadas"));
        if (resultado.Images > 0) partes.Add(Ui.Plural(resultado.Images, "imagem apagada", "imagens apagadas") + " (inteira ou só a parte embaixo da tarja)");
        if (resultado.Drawings > 0) partes.Add(Ui.Plural(resultado.Drawings, "desenho apagado", "desenhos apagados"));
        if (resultado.Annotations > 0) partes.Add(Ui.Plural(resultado.Annotations, "comentário, link ou campo apagado", "comentários, links ou campos apagados"));
        string resumo = partes.Count > 0 ? string.Join(", ", partes) + "." : "Não havia nada para apagar embaixo das áreas; ficaram só as tarjas.";
        if (resultado.CoveredOnly > 0)
            Ui.Mensagem(_host, "Tarja aplicada, com ressalva",
                $"{resumo} {Ui.Plural(resultado.CoveredOnly, "item ficou", "itens ficaram")} só coberto(s) pela tarja (texto com fonte desenhada, que não dá para apagar letra por letra). Salve para gravar; dá para desfazer.", "alerta");
        else
            Ui.Mensagem(_host, "Tarja aplicada", $"{resumo} Salve para gravar no arquivo; até lá dá para desfazer.", "info");
    }

}
