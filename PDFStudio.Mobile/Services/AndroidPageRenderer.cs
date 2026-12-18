using Android.Graphics;
using Android.Graphics.Pdf;
using Android.OS;
using Java.IO;
using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// IPageRenderer sobre android.graphics.pdf.PdfRenderer. O PdfRenderer não aceita duas páginas abertas nem chamadas
/// em paralelo, então tudo passa por um semáforo. Páginas já desenhadas ficam num cache LRU (página, largura).
/// </summary>
public sealed class AndroidPageRenderer : IPageRenderer
{
    private const int LarguraMaxima = 4096;
    private const long PixelsMaximos = 24_000_000; // 4096 x ~5800: uma A4 inteira na largura máxima
    private const int TamanhoCache = 16;

    private readonly SemaphoreSlim _porta = new(1, 1);
    private readonly Dictionary<(int, int), LinkedListNode<(int Pagina, int Largura, byte[] Png)>> _cache = new();
    private readonly LinkedList<(int Pagina, int Largura, byte[] Png)> _ordem = new();
    private PdfRenderer? _renderer;
    private ParcelFileDescriptor? _arquivo;
    private SizeF[] _tamanhos = [];
    private bool _liberado;

    public int PageCount => _tamanhos.Length;

    public SizeF PageSize(int index) => _tamanhos[index];

    public async Task OpenAsync(string path, CancellationToken ct = default)
    {
        await _porta.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                Fechar();
                lock (_cache) { _cache.Clear(); _ordem.Clear(); } // o Shell pode reaproveitar a tela com outro arquivo
                _liberado = false;
                _arquivo = ParcelFileDescriptor.Open(new Java.IO.File(path), ParcelFileMode.ReadOnly)!;
                _renderer = new PdfRenderer(_arquivo);
                var tamanhos = new SizeF[_renderer.PageCount];
                for (int i = 0; i < tamanhos.Length; i++)
                {
                    using var pagina = _renderer.OpenPage(i)!;
                    tamanhos[i] = new SizeF(pagina.Width, pagina.Height);
                }
                _tamanhos = tamanhos;
            }, ct).ConfigureAwait(false);
        }
        catch
        {
            Fechar();
            throw;
        }
        finally
        {
            _porta.Release();
        }
    }

    public async Task<ImageSource> RenderAsync(int index, int widthPx, CancellationToken ct = default)
    {
        widthPx = Math.Clamp(widthPx, 16, LarguraMaxima);
        if (TentarCache(index, widthPx) is { } guardado) return ParaImagem(guardado);

        await _porta.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested(); // a página saiu da tela enquanto esperava a vez
            if (TentarCache(index, widthPx) is { } depois) return ParaImagem(depois);
            if (_renderer is null) throw new ObjectDisposedException(nameof(AndroidPageRenderer));
            byte[] png = await Task.Run(() => Desenhar(index, widthPx), ct).ConfigureAwait(false);
            Guardar(index, widthPx, png);
            return ParaImagem(png);
        }
        finally
        {
            _porta.Release();
        }
    }

    private byte[] Desenhar(int index, int widthPx)
    {
        using var pagina = _renderer!.OpenPage(index)!;
        double proporcao = (double)pagina.Height / pagina.Width;
        int largura = widthPx;
        int altura = Math.Max(1, (int)Math.Round(largura * proporcao));
        if ((long)largura * altura > PixelsMaximos)
        {
            double fator = Math.Sqrt((double)PixelsMaximos / ((long)largura * altura));
            largura = Math.Max(16, (int)(largura * fator));
            altura = Math.Max(1, (int)Math.Round(largura * proporcao));
        }

        using var bitmap = Bitmap.CreateBitmap(largura, altura, Bitmap.Config.Argb8888!)!;
        try
        {
            bitmap.EraseColor(Android.Graphics.Color.White); // o PdfRenderer desenha sobre fundo transparente
            pagina.Render(bitmap, null, null, PdfRenderMode.ForDisplay);
            using var saida = new MemoryStream();
            bitmap.Compress(Bitmap.CompressFormat.Png!, 100, saida);
            return saida.ToArray();
        }
        finally
        {
            bitmap.Recycle();
        }
    }

    private static ImageSource ParaImagem(byte[] png) => ImageSource.FromStream(() => new MemoryStream(png, writable: false));

    private byte[]? TentarCache(int pagina, int largura)
    {
        lock (_cache)
        {
            if (!_cache.TryGetValue((pagina, largura), out var no)) return null;
            _ordem.Remove(no);
            _ordem.AddFirst(no);
            return no.Value.Png;
        }
    }

    private void Guardar(int pagina, int largura, byte[] png)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue((pagina, largura), out var antigo)) _ordem.Remove(antigo);
            _cache[(pagina, largura)] = _ordem.AddFirst((pagina, largura, png));
            while (_ordem.Count > TamanhoCache)
            {
                var ultimo = _ordem.Last!;
                _cache.Remove((ultimo.Value.Pagina, ultimo.Value.Largura));
                _ordem.RemoveLast();
            }
        }
    }

    private void Fechar()
    {
        try { _renderer?.Close(); } catch (Java.Lang.Exception) { }
        try { _arquivo?.Close(); } catch (Java.Lang.Exception) { }
        _renderer = null;
        _arquivo = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_liberado) return;
        _liberado = true;
        await _porta.WaitAsync().ConfigureAwait(false); // espera o desenho em andamento
        try
        {
            Fechar();
            lock (_cache) { _cache.Clear(); _ordem.Clear(); }
        }
        finally
        {
            _porta.Release();
        }
    }
}
