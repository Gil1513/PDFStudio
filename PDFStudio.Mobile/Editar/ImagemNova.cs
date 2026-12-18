using Android.App;
using Android.Content;
using PDFStudio.Core;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Editar;

// Adicionar imagem (PdfPageContent.AddImage): galeria ou câmera, depois a área (ou um ponto, com o tamanho natural).
internal sealed partial class SessaoEditar
{
    private const double MaximoDaPagina = 0.5; // como no PC: sem arrastar, a imagem ocupa no máximo metade da página

    public Task AdicionarImagemAsync()
    {
        var pilha = new VerticalStackLayout { Spacing = 4 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Adicionar imagem"));
        pilha.Add(Pecas.Linha("imagem", "Escolher da galeria", async () => { Fechar(); await ColocarImagemAsync(await ImagemDaGaleriaAsync()); }));
        if (CameraAndroid.Disponivel())
            pilha.Add(Pecas.Linha("camera", "Tirar uma foto", async () => { Fechar(); await ColocarImagemAsync(await ImagemDaCameraAsync()); }));
        pilha.Add(Pecas.BotaoSecundario("Cancelar", Fechar));
        _host.ShowSheet(pilha, null);
        return Task.CompletedTask;
    }

    private async Task<string?> ImagemDaCameraAsync()
    {
        try { return await CameraAndroid.TirarFotoAsync(); }
        catch (Exception ex) { await _host.Page.DisplayAlertAsync("Não foi possível usar a câmera", Falhas.Mensagem(ex, "usar a câmera"), "OK"); return null; }
    }

    private async Task<string?> ImagemDaGaleriaAsync()
    {
        try
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("image/*");
            var (codigo, dados) = await ActivityResults.StartAsync(intent);
            if (codigo != Result.Ok || dados?.Data is not { } uri) return null;
            var resolver = Android.App.Application.Context.ContentResolver ?? throw new IOException("Sem acesso aos arquivos do aparelho.");
            string pasta = PastaTemporaria();
            return await Task.Run(() =>
            {
                using var entrada = resolver.OpenInputStream(uri) ?? throw new IOException("Não foi possível abrir a imagem.");
                return Importar(entrada, pasta);
            });
        }
        catch (Exception ex)
        {
            await _host.Page.DisplayAlertAsync("Não foi possível usar a imagem", Falhas.Mensagem(ex, "ler a imagem"), "OK");
            return null;
        }
    }

    /// <summary>PNG e JPG entram como estão; outros formatos (HEIC, WebP...) viram JPG. null = formato que o aparelho não lê.</summary>
    private static string? Importar(Stream origem, string pasta)
    {
        using var memoria = new MemoryStream();
        origem.CopyTo(memoria);
        byte[] d = memoria.ToArray();
        string? ext = d.Length > 4 && d[0] == 0xFF && d[1] == 0xD8 ? ".jpg"
            : d.Length > 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47 ? ".png" : null;
        string destino = Path.Combine(pasta, "imagem" + (ext ?? ".bin"));
        File.WriteAllBytes(destino, d);
        if (ext is not null) return destino;
        try
        {
            string jpg = Path.Combine(pasta, "imagem.jpg");
            ImagensAndroid.ParaJpeg(destino, jpg);
            File.Delete(destino);
            return jpg;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            File.Delete(destino);
            return null;
        }
    }

    private async Task ColocarImagemAsync(string? arquivo)
    {
        if (arquivo is null) { return; }
        double larg, alt;
        try { (larg, alt) = await Task.Run(() => PdfPageContent.ImageSize(arquivo)); if (larg <= 0 || alt <= 0) throw new InvalidOperationException(); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            await _host.Page.DisplayAlertAsync("Não foi possível usar a imagem", "Use uma imagem PNG ou JPG que não esteja danificada.", "OK");
            return;
        }

        var pilha = new VerticalStackLayout { Spacing = 4 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Onde a imagem fica?"));
        pilha.Add(Pecas.Linha("formas", "Marcar a área", async () =>
        {
            var e = await EscolherArea("Arraste para marcar onde a imagem deve ficar. Ela mantém a proporção.");
            if (e is not { } escolha) { await ColocarImagemAsync(arquivo); return; }
            var a = escolha.Area;
            double escala = Math.Min(a.Width / larg, a.Height / alt);
            double w = larg * escala, h = alt * escala;
            await GravarImagemAsync(arquivo, escolha.Pagina, a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
        }, detalhe: "Arraste o dedo na página"));
        pilha.Add(Pecas.Linha("novo", "Tocar num ponto", async () =>
        {
            var e = await EscolherPonto("Toque no centro de onde a imagem deve ficar.");
            if (e is not { } escolha) { await ColocarImagemAsync(arquivo); return; }
            var pag = _host.PageSize(escolha.Pagina);
            double escala = Math.Min(1, Math.Min(pag.Width * MaximoDaPagina / larg, pag.Height * MaximoDaPagina / alt));
            double w = larg * escala, h = alt * escala;
            double x = Math.Clamp(escolha.Ponto.X - w / 2, 0, Math.Max(0, pag.Width - w));
            double y = Math.Clamp(escolha.Ponto.Y - h / 2, 0, Math.Max(0, pag.Height - h));
            await GravarImagemAsync(arquivo, escolha.Pagina, x, y, w, h);
        }, detalhe: "Tamanho natural, até metade da página"));
        pilha.Add(Pecas.BotaoSecundario("Cancelar", Fechar));
        _host.ShowSheet(pilha, null);
    }

    private async Task GravarImagemAsync(string arquivo, int pagina, double x, double y, double w, double h)
    {
        if (await Aplicar((i, o) => PdfPageContent.AddImage(i, pagina, x, y, w, h, arquivo, o), "Adicionar imagem"))
            _host.ShowMessage("Imagem adicionada. Use Desfazer para voltar.");
    }
}
