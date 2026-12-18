using System.Globalization;
using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Recursos;

/// <summary>Propriedades do documento aberto (só leitura): título, autor, datas, páginas, tamanho, proteção e assinaturas.</summary>
public partial class PropriedadesPage : ContentPage
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private readonly IViewerHost _host;
    private readonly int _paginaAntes;

    public PropriedadesPage(IViewerHost host)
    {
        InitializeComponent();
        _host = host;
        _paginaAntes = host.CurrentPage;
        // Ao voltar, o visualizador recomeçava da página 1: devolve a pessoa de onde ela estava.
        Disappearing += async (_, _) => { await Task.Delay(250); await _host.GoToPageAsync(_paginaAntes); };
        Loaded += async (_, _) => await CarregarAsync();
    }

    private async Task CarregarAsync()
    {
        try
        {
            string atual = _host.CurrentFile, original = _host.OriginalPath;
            var (propriedades, protecao, tamanho) = await Task.Run(() =>
            {
                var p = DocumentPropertiesService.Read(atual);
                PasswordState estado;
                try { estado = PdfPasswords.Inspect(original); }
                catch (Exception) { estado = p.IsEncrypted ? PasswordState.Restricted : PasswordState.None; }
                long bytes = File.Exists(original) ? new FileInfo(original).Length : p.FileSize;
                return (p, estado, bytes);
            });
            Montar(propriedades, protecao, tamanho);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Conteudo.Add(Construtor.Frase("Não foi possível ler as propriedades deste PDF."));
        }
        Carregando.IsRunning = false;
        Carregando.IsVisible = false;
    }

    private void Montar(DocumentProperties p, PasswordState protecao, long tamanho)
    {
        var meta = p.Metadata;
        Conteudo.Add(Construtor.Rotulo("Documento"));
        Conteudo.Add(Construtor.Grupo([
            Construtor.LinhaValor("Título", meta.Title),
            Construtor.LinhaValor("Autor", meta.Author),
            Construtor.LinhaValor("Assunto", meta.Subject),
            Construtor.LinhaValor("Palavras-chave", meta.Keywords),
        ]));

        Conteudo.Add(Construtor.Rotulo("Arquivo"));
        Conteudo.Add(Construtor.Grupo([
            Construtor.LinhaValor("Nome do arquivo", _host.DisplayName),
            Construtor.LinhaValor("Tamanho do arquivo", Tamanho(tamanho)),
            Construtor.LinhaValor("Número de páginas", p.PageCount.ToString(Pt)),
            Construtor.LinhaValor("Tamanho da página", TamanhoDaPagina(p.PageWidthPt, p.PageHeightPt)),
            Construtor.LinhaValor("Versão do PDF", p.PdfVersion == "desconhecida" ? "" : p.PdfVersion),
            Construtor.LinhaValor("Criado em", Data(p.Created)),
            Construtor.LinhaValor("Modificado em", Data(p.Modified)),
            Construtor.LinhaValor("Programa que criou o documento", p.Creator),
            Construtor.LinhaValor("Programa que gerou o PDF", p.Producer),
        ]));

        Conteudo.Add(Construtor.Rotulo("Segurança"));
        var linhas = new List<View>
        {
            Construtor.LinhaValor("Proteção", protecao switch
            {
                PasswordState.OpenPassword => "Protegido: pede senha para abrir",
                PasswordState.Restricted => "Protegido: limita o que se pode fazer com o documento (imprimir, copiar ou editar)",
                _ => "Sem proteção",
            }),
            Construtor.LinhaValor("Assinaturas digitais", p.Signatures.Count == 0 ? "Sem assinaturas"
                : p.Signatures.Count == 1 ? "1 assinatura" : $"{p.Signatures.Count} assinaturas"),
        };
        foreach (var s in p.Signatures)
        {
            string quem = !string.IsNullOrWhiteSpace(s.Signer) ? s.Signer! : s.FieldName;
            string detalhe = s.SignedAt is { } quando ? $"{quem}, em {Data(quando)}" : quem;
            (string situacao, string cor) = s.IsIntact switch
            {
                true => ("Documento sem alterações desde a assinatura", "Sucesso"),
                false => ("Documento alterado depois de assinado", "Perigo"),
                _ => ("Não foi possível conferir a assinatura", "Alerta"),
            };
            linhas.Add(Construtor.LinhaValor(detalhe, situacao, cor));
        }
        Conteudo.Add(Construtor.Grupo(linhas));
    }

    /// <summary>"73,5 KB" com vírgula, qualquer que seja o idioma do aparelho.</summary>
    private static string Tamanho(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => $"{(bytes / 1024.0).ToString("0.0", Pt)} KB",
        < 1024L * 1024 * 1024 => $"{(bytes / (1024.0 * 1024)).ToString("0.0", Pt)} MB",
        _ => $"{(bytes / (1024.0 * 1024 * 1024)).ToString("0.00", Pt)} GB",
    };

    private static string Data(DateTime? data) => data is { } d ? d.ToString("dd/MM/yyyy HH:mm", Pt) : "";

    /// <summary>"21,0 × 29,7 cm (A4)": largura e altura em centímetros e o nome do papel, quando bate com um comum.</summary>
    internal static string TamanhoDaPagina(double larguraPt, double alturaPt)
    {
        if (larguraPt <= 0 || alturaPt <= 0) return "";
        double l = DocumentPropertiesService.Convert(larguraPt, PageSizeUnit.Centimeters);
        double a = DocumentPropertiesService.Convert(alturaPt, PageSizeUnit.Centimeters);
        string texto = $"{l.ToString("0.0", Pt)} × {a.ToString("0.0", Pt)} cm";
        double menor = Math.Min(larguraPt, alturaPt), maior = Math.Max(larguraPt, alturaPt);
        string? papel = null;
        if (Perto(menor, 595.3) && Perto(maior, 841.9)) papel = "A4";
        else if (Perto(menor, 419.5) && Perto(maior, 595.3)) papel = "A5";
        else if (Perto(menor, 841.9) && Perto(maior, 1190.6)) papel = "A3";
        else if (Perto(menor, 612) && Perto(maior, 792)) papel = "Carta";
        return papel is null ? texto : $"{texto} ({papel})";
    }

    private static bool Perto(double a, double b) => Math.Abs(a - b) <= 3;

    private async void OnVoltar(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}
