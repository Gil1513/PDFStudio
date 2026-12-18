using Android.Content;
using Android.Print;
using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Recursos;

/// <summary>As ações do menu "⋮" do visualizador desta frente: Compartilhar, Imprimir, Ouvir, Marcadores e Propriedades.</summary>
internal static class AcoesDoVisualizador
{
    public static void Registrar()
    {
        ViewerActions.Add(new("Compartilhar", 20, CompartilharAsync));
        ViewerActions.Add(new("Imprimir", 21, Imprimir));
        ViewerActions.Add(new("Ouvir", 30, LeitorEmVoz.IniciarAsync));
        ViewerActions.Add(new("Marcadores", 40, MostrarMarcadoresAsync));
        ViewerActions.Add(new("Propriedades", 90, MostrarPropriedadesAsync));
        ViewerActions.DocumentClosed += LeitorEmVoz.AoFecharDocumento;
    }

    // ---------------------------------------------------------------- Compartilhar

    private static string PastaCompartilhar => Path.Combine(FileSystem.CacheDirectory, "compartilhar");

    /// <summary>Copia o arquivo para uma pasta de cache com o nome que a pessoa conhece e abre a folha de compartilhar do sistema.</summary>
    private static async Task CompartilharAsync(IViewerHost host)
    {
        string nome = NomeSeguro(host.DisplayName);
        string copia = await Task.Run(() =>
        {
            LimparCompartilhados();
            string pasta = Path.Combine(PastaCompartilhar, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            string destino = Path.Combine(pasta, nome);
            File.Copy(host.OriginalPath, destino, overwrite: true);
            return destino;
        });
        await Share.Default.RequestAsync(new ShareFileRequest { Title = nome, File = new ShareFile(copia, "application/pdf") });
    }

    /// <summary>Tira do nome o que o Android não aceita e garante a extensão .pdf, mantendo o nome que a pessoa conhece.</summary>
    private static string NomeSeguro(string? nome)
    {
        string limpo = Path.GetFileName((nome ?? "").Replace('\\', '/'));
        foreach (char c in Path.GetInvalidFileNameChars()) limpo = limpo.Replace(c, '_');
        limpo = limpo.Trim();
        if (limpo.Length == 0) limpo = "documento";
        return limpo.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? limpo : limpo + ".pdf";
    }

    /// <summary>Apaga as cópias de compartilhamentos antigos (a que acabou de sair ainda pode estar sendo enviada, então só as de mais de 1 hora).</summary>
    private static void LimparCompartilhados()
    {
        try
        {
            if (!Directory.Exists(PastaCompartilhar)) return;
            foreach (string pasta in Directory.EnumerateDirectories(PastaCompartilhar))
                if (DateTime.UtcNow - Directory.GetCreationTimeUtc(pasta) > TimeSpan.FromHours(1))
                    Directory.Delete(pasta, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // ---------------------------------------------------------------- Imprimir

    private static Task Imprimir(IViewerHost host)
    {
        var atividade = Platform.CurrentActivity ?? throw new InvalidOperationException("O app não está na tela.");
        var impressao = (PrintManager)atividade.GetSystemService(Context.PrintService)!;
        string trabalho = Path.GetFileNameWithoutExtension(host.DisplayName) is { Length: > 0 } sem ? sem : host.DisplayName;
        impressao.Print(trabalho, new PdfPrintAdapter(host.CurrentFile, trabalho, host.PageCount), null);
        return Task.CompletedTask;
    }

    // ---------------------------------------------------------------- Marcadores e Propriedades

    private static async Task MostrarMarcadoresAsync(IViewerHost host)
    {
        string arquivo = host.CurrentFile;
        var marcadores = await Task.Run(() => PdfBookmarks.List(arquivo));
        if (marcadores.Count == 0)
        {
            host.ShowMessage("Este PDF não tem marcadores.");
            return;
        }
        await host.Page.Navigation.PushModalAsync(new MarcadoresPage(host, marcadores));
    }

    private static Task MostrarPropriedadesAsync(IViewerHost host) =>
        host.Page.Navigation.PushModalAsync(new PropriedadesPage(host));
}
