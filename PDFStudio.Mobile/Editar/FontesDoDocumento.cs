using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Editar;

internal enum ResultadoBaixa { Baixada, NaoExiste, SemRede, Falhou }

/// <summary>Baixar fontes do Google Fontes (como a tela de Fontes da Configurações) e a folha "Fontes do documento" (item 9).</summary>
internal static class FontesDoDocumento
{
    // Fontes que o Google Fontes já disse que não tem (nesta abertura do app): não pergunta de novo.
    private static readonly HashSet<string> NaoExistem = new(StringComparer.OrdinalIgnoreCase);

    public static bool SabidamenteNaoExiste(string familia) => NaoExistem.Contains(familia);

    public static async Task<ResultadoBaixa> BaixarAsync(string familia)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
            var arquivos = await GoogleFonts.DownloadAsync(familia, http);
            if (arquivos.Count == 0) { NaoExistem.Add(familia); return ResultadoBaixa.NaoExiste; }
            // DownloadAsync já chama FontLibrary.Refresh (que faz PdfFonts.Forget): as fontes novas valem já.
            return ResultadoBaixa.Baixada;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return Connectivity.Current.NetworkAccess != NetworkAccess.Internet ? ResultadoBaixa.SemRede : ResultadoBaixa.Falhou;
        }
    }

    public static string Mensagem(string familia, ResultadoBaixa r) => r switch
    {
        ResultadoBaixa.Baixada => $"Fonte \"{familia}\" baixada.",
        ResultadoBaixa.NaoExiste => $"O Google Fontes não tem \"{familia}\". Se você tem o arquivo da fonte (.ttf ou .otf), use Configurações > Fontes > Adicionar fonte.",
        ResultadoBaixa.SemRede => "O aparelho está sem internet. Conecte-se e tente de novo.",
        _ => "Não foi possível baixar a fonte agora. Confira a conexão e tente de novo.",
    };

    // ---------------------------------------------------------------- folha "Fontes do documento"

    public static void Mostrar(IViewerHost host, Action? aoFechar = null) => _ = MostrarAsync(host, aoFechar);

    private static async Task MostrarAsync(IViewerHost host, Action? aoFechar)
    {
        var pilha = new VerticalStackLayout { Spacing = 8 };
        void Cabecalho()
        {
            pilha.Add(Pecas.Puxador());
            pilha.Add(Pecas.Titulo("Fontes do documento"));
            pilha.Add(Pecas.Legenda("Para o texto editado ficar idêntico ao original, o app precisa ter as mesmas fontes do PDF. Fonte que falta pode ser baixada do Google Fontes (gratuita)."));
        }
        pilha.Clear();
        Cabecalho();
        pilha.Add(Pecas.Corpo("Lendo as fontes…", "TextoSuave"));
        host.ShowSheet(pilha, aoFechar);

        string arquivo = host.CurrentFile;
        List<DocumentFont> fontes;
        try { fontes = await Task.Run(() => PdfDocumentFonts.List(arquivo)); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            pilha.Clear(); Cabecalho();
            pilha.Add(Pecas.Corpo("Não foi possível ler as fontes deste PDF.", "Perigo"));
            pilha.Add(Pecas.BotaoSecundario("Fechar", () => host.ShowSheet(null)));
            return;
        }

        string? aviso = null;
        bool ocupado = false;

        void Desenhar()
        {
            pilha.Clear();
            Cabecalho();
            if (aviso is not null) pilha.Add(Pecas.Corpo(aviso, "Alerta"));
            if (fontes.Count == 0) pilha.Add(Pecas.Corpo("Este documento não tem texto (talvez seja só imagem).", "TextoSuave"));
            foreach (var f in fontes) pilha.Add(Linha(f));
            var faltam = fontes.Where(f => f.Choice.CanTryDownload && !NaoExistem.Contains(f.Choice.Original)).Select(f => f.Choice.Original).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (faltam.Count > 1 && !ocupado)
                pilha.Add(Pecas.BotaoPrimario($"Baixar todas as que faltam ({faltam.Count})", () => _ = BaixarVarias(faltam)));
            pilha.Add(Pecas.BotaoSecundario("Fechar", () => host.ShowSheet(null)));
        }

        View Linha(DocumentFont f)
        {
            var estilo = new List<string>();
            if (f.Bold) estilo.Add("negrito");
            if (f.Italic) estilo.Add("itálico");
            string titulo = f.Family + (estilo.Count > 0 ? $" ({string.Join(", ", estilo)})" : "");
            string detalhes = $"Nome no PDF: {f.PdfName} · {Pecas.Plural(f.Letters, "letra", "letras")} · " + (f.Embedded ? "embutida no PDF" : "não embutida no PDF");
            string original = f.Choice.Original;
            bool exata = f.IsExact;
            string status = f.Choice.Source switch
            {
                PDFStudio.Core.FontSource.Original => "O app tem esta fonte: o texto editado sai igual.",
                PDFStudio.Core.FontSource.Twin => $"O app não tem esta fonte. Por enquanto usa {f.Choice.Use} (mesmas medidas, desenho um pouco diferente).",
                _ => $"O app não tem esta fonte. Por enquanto usa {f.Choice.Use} (parecida).",
            };
            bool naoExiste = !exata && NaoExistem.Contains(original);
            if (naoExiste) status += " O Google Fontes não tem esta fonte: se você tiver o arquivo (.ttf ou .otf), use Configurações > Fontes > Adicionar fonte.";
            var caixa = new VerticalStackLayout { Spacing = 2, Padding = new Thickness(0, 6) };
            var t = new Label { Text = titulo, FontSize = 16, FontAttributes = FontAttributes.Bold };
            Recursos.TemaCor.Aplicar(t, Label.TextColorProperty, "Texto");
            caixa.Add(t);
            caixa.Add(Pecas.Legenda(detalhes));
            var s = new Label { Text = (exata ? "✓ " : "! ") + status, FontSize = 13 };
            Recursos.TemaCor.Aplicar(s, Label.TextColorProperty, exata ? "Sucesso" : "Alerta");
            caixa.Add(s);
            SemanticProperties.SetDescription(caixa, $"{titulo}: {status}");
            if (f.Choice.CanTryDownload && !naoExiste)
                caixa.Add(Pecas.BotaoSecundario($"Baixar \"{original}\"", () => _ = BaixarUma(original)));
            return caixa;
        }

        async Task BaixarUma(string familia)
        {
            if (ocupado) return;
            ocupado = true; aviso = $"Procurando \"{familia}\" no Google Fontes…"; Desenhar();
            var r = await BaixarAsync(familia);
            ocupado = false; aviso = Mensagem(familia, r);
            await Recarregar();
        }

        async Task BaixarVarias(List<string> familias)
        {
            if (ocupado) return;
            ocupado = true;
            int ok = 0, nao = 0; ResultadoBaixa? ultimo = null;
            foreach (var fam in familias)
            {
                aviso = $"Baixando \"{fam}\" ({ok + nao + 1} de {familias.Count})…"; Desenhar();
                var r = await BaixarAsync(fam);
                if (r == ResultadoBaixa.Baixada) ok++; else { nao++; ultimo = r; }
                if (r is ResultadoBaixa.SemRede) break;
            }
            ocupado = false;
            aviso = ok > 0 ? $"{Pecas.Plural(ok, "fonte baixada", "fontes baixadas")}." + (nao > 0 ? $" {Pecas.Plural(nao, "não foi baixada", "não foram baixadas")} (veja abaixo)." : "") : Mensagem("", ultimo ?? ResultadoBaixa.Falhou).Replace("Fonte \"\" baixada.", "");
            await Recarregar();
        }

        async Task Recarregar()
        {
            try { fontes = await Task.Run(() => PdfDocumentFonts.List(arquivo)); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            Desenhar();
        }

        Desenhar();
    }
}
