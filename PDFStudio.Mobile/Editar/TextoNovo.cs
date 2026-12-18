using PDFStudio.Core;
using PDFStudio.Mobile.Comentar;

namespace PDFStudio.Mobile.Editar;

// Adicionar texto (PdfPageContent.AddText): escolher o ponto, escrever, fonte, tamanho, cor, negrito e itálico.
internal sealed partial class SessaoEditar
{
    internal static readonly (string Nome, string Hex)[] CoresDeTexto =
    [
        ("Preto", "#000000"), ("Cinza", "#616161"), ("Vermelho", "#E53935"), ("Laranja", "#FB8C00"), ("Verde", "#43A047"),
        ("Azul", "#1E88E5"), ("Roxo", "#8E24AA"), ("Branco", "#FFFFFF"),
    ];

    private static List<string>? _familias;

    internal static async Task<List<string>> FamiliasAsync()
    {
        if (_familias is { Count: > 0 }) return _familias;
        var lista = await Task.Run(() => { var l = SystemFonts.Installed(); FontLibrary.EnsureRegistered(); return l; });
        return _familias = lista.Count > 0 ? lista : ["Liberation Sans"];
    }

    /// <summary>Esquece a lista (depois de baixar ou adicionar uma fonte).</summary>
    internal static void EsquecerFamilias() => _familias = null;

    public async Task AdicionarTextoAsync()
    {
        var e = await EscolherPonto("Toque onde o texto deve ficar.");
        if (e is not { } escolha) return;
        var familias = await FamiliasAsync();
        MostrarFolhaTexto(escolha, familias);
    }

    private void MostrarFolhaTexto(EscolhaNaPagina escolha, List<string> familias)
    {
        var p = Preferences.Default;
        string familia = p.Get("editar_fonte", "Liberation Sans");
        if (!familias.Contains(familia, StringComparer.OrdinalIgnoreCase)) familia = familias.Contains("Liberation Sans") ? "Liberation Sans" : familias[0];
        double tamanho = p.Get("editar_tamanho", 14.0);
        string cor = p.Get("editar_cor", "#000000");
        bool negrito = p.Get("editar_negrito", false), italico = p.Get("editar_italico", false);

        var campo = Pecas.CampoLongo("", "Digite o texto (use a tecla de nova linha para várias linhas)", "Texto a escrever na página", 110);
        var erro = Pecas.Erro();
        var fonte = Pecas.Escolha("Fonte", familias, familia);
        var previa = Pecas.Legenda("");
        var tamanhoEntry = Pecas.Campo(tamanho.ToString("0.#"), "Tamanho", "Tamanho da letra em pontos", Keyboard.Numeric);
        tamanhoEntry.WidthRequest = 90; tamanhoEntry.HorizontalOptions = LayoutOptions.Start;

        PageTextStyle Estilo() => new(fonte.SelectedItem as string ?? familia, Math.Clamp(tamanho, 4, 400), AnnotationColor.FromHex(cor), negrito, italico);

        CancellationTokenSource? cts = null;
        async void Atualizar()
        {
            cts?.Cancel();
            var meu = cts = new CancellationTokenSource();
            try { await Task.Delay(250, meu.Token); } catch (OperationCanceledException) { return; }
            string texto = campo.Text ?? "";
            if (texto.Trim().Length == 0) { previa.Text = $"Tamanho {tamanho:0.#} pt"; return; }
            var estilo = Estilo();
            try
            {
                var (l, a) = await Task.Run(() => PdfPageContent.MeasureText(texto.TrimEnd(), estilo));
                if (meu.IsCancellationRequested) return;
                var pag = _host.PageSize(escolha.Pagina);
                string t = $"O texto ocupa cerca de {l / 72 * 2.54:0.0} × {a / 72 * 2.54:0.0} cm";
                if (escolha.Ponto.X + l > pag.Width + 0.5) t += ". Passa da borda direita da página: toque mais à esquerda ou diminua a letra.";
                else if (escolha.Ponto.Y + a > pag.Height + 0.5) t += ". Passa da borda de baixo da página.";
                previa.Text = t;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { previa.Text = "Esta fonte não pode ser usada no PDF."; }
        }
        campo.TextChanged += (_, _) => Atualizar();
        tamanhoEntry.TextChanged += (_, ev) =>
        {
            if (double.TryParse(ev.NewTextValue?.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) && v is >= 4 and <= 400) { tamanho = v; Atualizar(); }
        };
        fonte.SelectedIndexChanged += async (_, _) =>
        {
            if (fonte.SelectedItem is not string nome) return;
            bool ok = await Task.Run(() => PdfPageContent.CanUseFont(nome));
            if (!ok)
            {
                erro.Text = $"A fonte \"{nome}\" não pode ser gravada no PDF. Escolha outra.";
                erro.IsVisible = true;
                fonte.SelectedItem = familia;
                return;
            }
            erro.IsVisible = false;
            familia = nome;
            Atualizar();
        };

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Adicionar texto"));
        pilha.Add(campo);
        pilha.Add(Pecas.Legenda("Fonte"));
        pilha.Add(fonte);
        pilha.Add(Pecas.Legenda("Tamanho da letra (pontos)"));
        var linhaTam = new HorizontalStackLayout { Spacing = 8 };
        linhaTam.Add(tamanhoEntry);
        foreach (double t in new[] { 10.0, 12, 14, 18, 24, 36 })
            linhaTam.Add(Pecas.Opcao($"{t:0}", $"Letra de {t:0} pontos", false, () => { tamanho = t; tamanhoEntry.Text = t.ToString("0"); }));
        pilha.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = linhaTam, HorizontalScrollBarVisibility = ScrollBarVisibility.Never });
        pilha.Add(Pecas.Legenda("Cor"));
        pilha.Add(PecasSeletor.SeletorDeCor(CoresDeTexto, cor, h => { cor = h; }));
        var estilos = new HorizontalStackLayout { Spacing = 8 };
        estilos.Add(PecasSeletor.Alternar("Negrito", negrito, v => negrito = v));
        estilos.Add(PecasSeletor.Alternar("Itálico", italico, v => italico = v));
        pilha.Add(estilos);
        pilha.Add(previa);
        pilha.Add(erro);
        pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", Fechar), Pecas.BotaoPrimario("Adicionar", async () =>
        {
            string texto = (campo.Text ?? "").TrimEnd();
            if (texto.Trim().Length == 0) { erro.Text = "Digite o texto."; erro.IsVisible = true; return; }
            var estilo = Estilo();
            p.Set("editar_fonte", estilo.FontFamily); p.Set("editar_tamanho", estilo.FontSize); p.Set("editar_cor", cor);
            p.Set("editar_negrito", negrito); p.Set("editar_italico", italico);
            Fechar();
            int pagina = escolha.Pagina; double x = escolha.Ponto.X, y = escolha.Ponto.Y;
            if (await Aplicar((i, o) => PdfPageContent.AddText(i, pagina, x, y, texto, estilo, o), "Adicionar texto"))
                _host.ShowMessage("Texto adicionado. Use Desfazer para voltar.");
        })));
        _host.ShowSheet(pilha, null);
        Atualizar();
        campo.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () => campo.Focus());
    }
}
