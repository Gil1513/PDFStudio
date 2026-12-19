using Android.Graphics;

namespace PDFStudio.Mobile.Assinar;

/// <summary>Lê um JPG de dentro do PDF em pixels crus, para a redação apagar só a parte da foto que fica embaixo da tarja (no PC quem faz isso é o Windows).</summary>
internal static class JpegAndroid
{
    /// <summary>Cinza: 1 byte por pixel; cor: R, G, B. Linha a linha, de cima para baixo, sem girar nem aplicar perfil de cor. Null = não conseguiu.</summary>
    public static byte[]? DecodificarPixels(byte[] jpeg, int componentes)
    {
        if (componentes is not (1 or 3)) return null;
        try
        {
            using var opcoes = new BitmapFactory.Options { InPreferredConfig = Bitmap.Config.Argb8888, InScaled = false };
            using var bitmap = BitmapFactory.DecodeByteArray(jpeg, 0, jpeg.Length, opcoes);
            if (bitmap is null) return null;
            int largura = bitmap.Width, altura = bitmap.Height;
            var argb = new int[largura * altura];
            bitmap.GetPixels(argb, 0, largura, 0, 0, largura, altura);
            var saida = new byte[largura * altura * componentes];
            for (int i = 0, o = 0; i < argb.Length; i++)
            {
                int p = argb[i];
                byte r = (byte)((p >> 16) & 0xFF);
                if (componentes == 1)
                {
                    saida[o++] = r; // JPG em cinza vira R = G = B
                }
                else
                {
                    saida[o++] = r;
                    saida[o++] = (byte)((p >> 8) & 0xFF);
                    saida[o++] = (byte)(p & 0xFF);
                }
            }
            return saida;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return null;
        }
    }
}
