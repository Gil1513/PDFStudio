using Android.Graphics;
using PDFStudio.Core;
using Bitmap = Android.Graphics.Bitmap;

namespace PDFStudio.Mobile.Converter;

/// <summary>
/// O que a conversão precisa do Android para mexer em imagens (o Core não tem decodificador de JPG): reduzir fotos de dentro do
/// PDF (compressão), trocar PNG por JPG, gerar miniaturas e converter fotos de formatos que o PDF não aceita (HEIC, WebP...).
/// </summary>
internal static class ImagensAndroid
{
    /// <summary>Acima disso (pixels) uma imagem crua do PDF não é aberta: o aparelho ficaria sem memória.</summary>
    private const long MaxPixelsCrus = 40_000_000;

    /// <summary>
    /// Para <see cref="PdfCompressor.Compress"/>: reduz a imagem para caber em <paramref name="maxSide"/> pixels e regrava em JPG.
    /// O Android só grava JPG colorido, então imagem cinza volta com 3 cores (o Core troca o espaço de cor no PDF). Null = deixa como está.
    /// </summary>
    public static ShrunkImage? Reduzir(PdfImageData imagem, int maxSide, int qualidade)
    {
        Bitmap? lida = null, reduzida = null;
        try
        {
            if (imagem.IsJpeg)
            {
                int maior = Math.Max(imagem.Width, imagem.Height), amostra = 1;
                while (maior / (amostra * 2) >= maxSide) amostra *= 2;
                using var opcoes = new BitmapFactory.Options { InSampleSize = amostra, InPreferredConfig = Bitmap.Config.Argb8888 };
                lida = BitmapFactory.DecodeByteArray(imagem.Data, 0, imagem.Data.Length, opcoes);
            }
            else
            {
                if ((long)imagem.Width * imagem.Height > MaxPixelsCrus) return null;
                lida = DePixelsCrus(imagem);
            }
            if (lida is null) return null;

            double escala = Math.Min(1.0, (double)maxSide / Math.Max(imagem.Width, imagem.Height));
            int largura = Math.Max(1, (int)Math.Round(imagem.Width * escala)), altura = Math.Max(1, (int)Math.Round(imagem.Height * escala));
            // A leitura em "amostras" pode já ter deixado a imagem menor que o pedido; nunca amplia.
            largura = Math.Min(largura, lida.Width);
            altura = Math.Min(altura, lida.Height);
            reduzida = largura == lida.Width && altura == lida.Height ? lida : Bitmap.CreateScaledBitmap(lida, largura, altura, true)!;

            using var saida = new MemoryStream();
            if (!reduzida.Compress(Bitmap.CompressFormat.Jpeg!, qualidade, saida)) return null;
            return new ShrunkImage(saida.ToArray(), largura, altura, Components: 3);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: imagem deixada como estava: {ex.Message}");
            return null;
        }
        finally
        {
            if (reduzida is not null && !ReferenceEquals(reduzida, lida)) reduzida.Recycle();
            lida?.Recycle();
        }
    }

    private static Bitmap? DePixelsCrus(PdfImageData imagem)
    {
        int total = imagem.Width * imagem.Height;
        var pixels = new int[total];
        byte[] d = imagem.Data;
        if (imagem.Components == 1)
            for (int i = 0; i < total; i++) pixels[i] = unchecked((int)0xFF000000) | (d[i] << 16) | (d[i] << 8) | d[i];
        else
            for (int i = 0, j = 0; i < total; i++, j += 3) pixels[i] = unchecked((int)0xFF000000) | (d[j] << 16) | (d[j + 1] << 8) | d[j + 2];
        return Bitmap.CreateBitmap(pixels, imagem.Width, imagem.Height, Bitmap.Config.Argb8888!);
    }

    /// <summary>PNG (do desenho da página) → JPG, para "PDF em imagens" no formato JPG.</summary>
    public static byte[] PngParaJpeg(byte[] png, int qualidade = 92)
    {
        using var bitmap = BitmapFactory.DecodeByteArray(png, 0, png.Length) ?? throw new IOException("A imagem da página não pôde ser lida.");
        try
        {
            using var saida = new MemoryStream();
            if (!bitmap.Compress(Bitmap.CompressFormat.Jpeg!, qualidade, saida)) throw new IOException("A imagem não pôde ser gravada em JPG.");
            return saida.ToArray();
        }
        finally
        {
            bitmap.Recycle();
        }
    }

    /// <summary>Miniatura (PNG) com o lado maior de <paramref name="lado"/> pixels, já de pé conforme a marcação EXIF da foto. Null se não der para ler.</summary>
    public static byte[]? Miniatura(string caminho, int lado)
    {
        try
        {
            using var medidas = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeFile(caminho, medidas);
            int maior = Math.Max(medidas.OutWidth, medidas.OutHeight), amostra = 1;
            while (maior / (amostra * 2) >= lado) amostra *= 2;
            using var opcoes = new BitmapFactory.Options { InSampleSize = amostra };
            using var lida = BitmapFactory.DecodeFile(caminho, opcoes);
            if (lida is null) return null;

            int giro = ImagesToPdf.ExifRotation(File.ReadAllBytes(caminho));
            Bitmap pronta = lida;
            if (giro != 0)
            {
                using var matriz = new Matrix();
                matriz.PostRotate(giro);
                pronta = Bitmap.CreateBitmap(lida, 0, 0, lida.Width, lida.Height, matriz, true)!;
            }
            try
            {
                using var saida = new MemoryStream();
                pronta.Compress(Bitmap.CompressFormat.Png!, 100, saida);
                return saida.ToArray();
            }
            finally
            {
                if (!ReferenceEquals(pronta, lida)) pronta.Recycle();
                lida.Recycle();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PDFStudio: miniatura de {caminho}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Converte uma foto de outro formato (HEIC, WebP, BMP, GIF...) em JPG. A marcação EXIF de giro, quando há, é aplicada na própria imagem.</summary>
    public static void ParaJpeg(string origem, string destino)
    {
        using var lida = BitmapFactory.DecodeFile(origem) ?? throw new IOException("Não foi possível ler esta foto.");
        try
        {
            Bitmap pronta = lida;
            try
            {
                using var exif = new Android.Media.ExifInterface(origem);
                int giro = exif.GetAttributeInt(Android.Media.ExifInterface.TagOrientation, 1) switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
                if (giro != 0)
                {
                    using var matriz = new Matrix();
                    matriz.PostRotate(giro);
                    pronta = Bitmap.CreateBitmap(lida, 0, 0, lida.Width, lida.Height, matriz, true)!;
                }
            }
            catch (Exception) { /* formato sem EXIF: segue sem girar */ }

            using var saida = File.Create(destino);
            // Fundo branco para imagens com transparência (o JPG não tem).
            using var chapada = Bitmap.CreateBitmap(pronta.Width, pronta.Height, Bitmap.Config.Argb8888!)!;
            using (var tela = new Canvas(chapada))
            {
                tela.DrawColor(Android.Graphics.Color.White);
                tela.DrawBitmap(pronta, 0, 0, null);
            }
            chapada.Compress(Bitmap.CompressFormat.Jpeg!, 95, saida);
            if (!ReferenceEquals(pronta, lida)) pronta.Recycle();
        }
        finally
        {
            lida.Recycle();
        }
    }
}
