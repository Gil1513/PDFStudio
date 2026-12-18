using Android.OS;
using Android.Print;

namespace PDFStudio.Mobile.Recursos;

/// <summary>Entrega um PDF pronto ao serviço de impressão do Android (que mostra a prévia, deixa escolher impressora ou "Salvar como PDF").</summary>
internal sealed class PdfPrintAdapter(string arquivo, string nomeDoTrabalho, int paginas) : PrintDocumentAdapter
{
    public override void OnLayout(PrintAttributes? antigos, PrintAttributes? novos, CancellationSignal? cancelamento,
        LayoutResultCallback? retorno, Bundle? extras)
    {
        if (cancelamento?.IsCanceled == true)
        {
            retorno?.OnLayoutCancelled();
            return;
        }
        var info = new PrintDocumentInfo.Builder(nomeDoTrabalho)
            .SetContentType(PrintContentType.Document)!
            .SetPageCount(paginas)!
            .Build();
        // false: o conteúdo não muda com o papel escolhido (o PDF já tem o tamanho das páginas).
        retorno?.OnLayoutFinished(info, false);
    }

    public override void OnWrite(PageRange[]? paginasPedidas, ParcelFileDescriptor? destino, CancellationSignal? cancelamento,
        WriteResultCallback? retorno)
    {
        Task.Run(() =>
        {
            try
            {
                if (destino is null) throw new IOException("Sem destino para gravar.");
                using var origem = File.OpenRead(arquivo);
                using var saida = new Java.IO.FileOutputStream(destino.FileDescriptor);
                var buffer = new byte[64 * 1024];
                int lidos;
                while ((lidos = origem.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (cancelamento?.IsCanceled == true)
                    {
                        retorno?.OnWriteCancelled();
                        return;
                    }
                    saida.Write(buffer, 0, lidos);
                }
                saida.Flush();
                retorno?.OnWriteFinished([PageRange.AllPages!]);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                retorno?.OnWriteFailed("Não foi possível preparar o PDF para imprimir.");
            }
        });
    }
}
