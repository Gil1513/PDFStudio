using System.Security.Cryptography;
using System.Text;

namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>
/// Miniatura da página 1, em PNG pequeno guardado em cache por caminho + data de modificação (mudou o arquivo, gera de novo).
/// Usa um renderer próprio, um documento por vez, sem atrapalhar o do visualizador.
/// </summary>
public sealed class Miniaturas(Func<IPageRenderer> criarRenderer)
{
    private const int LarguraPx = 180;
    private readonly SemaphoreSlim _porta = new(1, 1);
    private readonly HashSet<string> _falhas = [];

    private static string Pasta => Path.Combine(FileSystem.CacheDirectory, "miniaturas");

    private static string Prefixo(string caminho) =>
        Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(caminho)))[..16];

    private static string Nome(string caminho) =>
        Path.Combine(Pasta, $"{Prefixo(caminho)}_{File.GetLastWriteTimeUtc(caminho).Ticks}.png");

    /// <summary>Preenche as miniaturas dos itens, uma de cada vez (o que já está em cache aparece na hora).</summary>
    public async Task CarregarAsync(IEnumerable<ItemDocumento> itens, CancellationToken ct)
    {
        foreach (var item in itens.ToList())
        {
            if (ct.IsCancellationRequested) return;
            try
            {
                string? png = await ObterAsync(item.Caminho, ct);
                if (png is not null && !ct.IsCancellationRequested)
                    MainThread.BeginInvokeOnMainThread(() => item.Miniatura = ImageSource.FromFile(png));
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"PDFStudio: miniatura de {item.Caminho}: {ex.Message}"); }
        }
    }

    public async Task<string?> ObterAsync(string caminho, CancellationToken ct = default)
    {
        if (!File.Exists(caminho)) return null;
        string destino = Nome(caminho);
        if (File.Exists(destino)) return destino;
        if (_falhas.Contains(destino)) return null;

        await _porta.WaitAsync(ct);
        try
        {
            if (File.Exists(destino)) return destino;
            await using var renderer = criarRenderer();
            string? copia = null;
            try
            {
                // O PdfRenderer não desenha comentários: a miniatura sai da cópia com eles desenhados (se houver).
                string exibir = await Comentar.CopiaDeExibicao.PrepararAsync(caminho);
                if (exibir != caminho) copia = exibir;
                await renderer.OpenAsync(exibir, ct);
                if (renderer.PageCount == 0) throw new IOException("sem páginas");
                var imagem = await renderer.RenderAsync(0, LarguraPx, ct);
                if (imagem is not StreamImageSource fluxo) throw new IOException("imagem sem fluxo");
                Directory.CreateDirectory(Pasta);
                string temp = destino + ".tmp";
                await using (var origem = await fluxo.Stream(ct))
                await using (var saida = File.Create(temp))
                    await origem.CopyToAsync(saida, ct);
                File.Move(temp, destino, overwrite: true);
                ApagarAntigas(caminho, destino);
                return destino;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // PDF com senha, danificado ou ilegível: fica sem miniatura (marcado para não tentar de novo a cada abertura da tela).
                System.Diagnostics.Debug.WriteLine($"PDFStudio: sem miniatura para {caminho}: {ex.Message}");
                _falhas.Add(destino);
                return null;
            }
            finally
            {
                if (copia is not null)
                {
                    await renderer.DisposeAsync();
                    Comentar.CopiaDeExibicao.Apagar(copia);
                }
            }
        }
        finally
        {
            _porta.Release();
        }
    }

    private static void ApagarAntigas(string caminho, string manter)
    {
        try
        {
            foreach (string f in Directory.EnumerateFiles(Pasta, Prefixo(caminho) + "_*"))
                if (f != manter) File.Delete(f);
        }
        catch (IOException) { }
    }

    /// <summary>Apaga as miniaturas guardadas deste documento.</summary>
    public static void Apagar(string caminho)
    {
        try
        {
            if (!Directory.Exists(Pasta)) return;
            foreach (string f in Directory.EnumerateFiles(Pasta, Prefixo(caminho) + "_*")) File.Delete(f);
        }
        catch (IOException) { }
    }
}
