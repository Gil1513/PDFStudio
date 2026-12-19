using Android.Graphics;
using PDFStudio.Core;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Lote;

/// <summary>
/// Tirar páginas em branco: o Core decide pela fração de tinta de cada página (<see cref="BlankPages.InkRatio"/>), e aqui as páginas
/// são desenhadas pelo PdfRenderer do Android, num tamanho pequeno, só para medir.
/// </summary>
internal static class PaginasBrancas
{
    private const int LarguraDeMedida = 500;

    public static Opcoes Montar(IReadOnlyList<Entrada> entradas)
    {
        var niveis = new (string Titulo, string Detalhe, double Tolerancia)[]
        {
            ("Padrão", "Aceita só sujeirinhas e pontos soltos (até 0,1% da página).", BlankPages.DefaultTolerancePercent),
            ("Tolerante", "Também tira páginas de escaneados com manchas leves (até 0,5%).", 0.5),
            ("Muito tolerante", "Tira até páginas com um carimbo pequeno ou número de página (até 2%).", 2),
        };
        var grupo = new GrupoEscolha([.. niveis.Select(n => (n.Titulo, (string?)n.Detalhe))], 0);
        var tela = Controles.Pilha(
            Montagem.Legenda("Cada página é desenhada e medida. Se todas as páginas de um PDF parecem em branco, nada é tirado desse PDF."),
            Montagem.Rotulo("Quanto de tinta ainda conta como em branco"), grupo);
        return new(tela, () => null, () =>
        {
            double tolerancia = niveis[grupo.Selecionado].Tolerancia;
            return (caminhos, pasta, sufixo, progresso, cancelar) => Task.Run(async () =>
                new ResultadoLote(await PdfBatch.RunAsync(caminhos, pasta, sufixo, PdfBatch.RemoveBlankPages(TintaAsync, tolerancia), progresso, cancelar)));
        });
    }

    private static async Task<IReadOnlyList<double>> TintaAsync(string caminho, CancellationToken cancelar)
    {
        var renderer = IPlatformApplication.Current!.Services.GetRequiredService<Func<IPageRenderer>>()();
        try
        {
            await renderer.OpenAsync(caminho, cancelar);
            var tinta = new List<double>(renderer.PageCount);
            for (int i = 0; i < renderer.PageCount; i++)
            {
                cancelar.ThrowIfCancellationRequested();
                var imagem = await renderer.RenderAsync(i, LarguraDeMedida, cancelar);
                if (imagem is not StreamImageSource fluxo) throw new IOException("A página não foi desenhada.");
                byte[] png;
                await using (var origem = await fluxo.Stream(cancelar))
                using (var memoria = new MemoryStream())
                {
                    await origem.CopyToAsync(memoria, cancelar);
                    png = memoria.ToArray();
                }
                tinta.Add(await Task.Run(() => Medir(png), cancelar));
            }
            return tinta;
        }
        finally
        {
            await renderer.DisposeAsync();
        }
    }

    private static double Medir(byte[] png)
    {
        using var bitmap = BitmapFactory.DecodeByteArray(png, 0, png.Length) ?? throw new IOException("A página não foi lida.");
        try
        {
            int largura = bitmap.Width, altura = bitmap.Height;
            var memoria = Java.Nio.ByteBuffer.Allocate(largura * altura * 4)!;
            bitmap.CopyPixelsToBuffer(memoria);
            memoria.Rewind();
            var pixels = new byte[largura * altura * 4];
            memoria.Get(pixels);
            for (int i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]); // RGBA → BGRA
            return BlankPages.InkRatio(pixels, largura, altura);
        }
        finally
        {
            bitmap.Recycle();
        }
    }
}
