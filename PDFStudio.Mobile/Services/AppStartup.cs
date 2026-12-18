using PDFStudio.Core;

namespace PDFStudio.Mobile.Services;

/// <summary>Tarefas de início, em segundo plano: fontes, limpeza de cópias antigas e de rascunhos do Core.</summary>
public static class AppStartup
{
    public static void Iniciar()
    {
        _ = Task.Run(async () =>
        {
            try { await AndroidFontInstaller.InstalarAsync(); }
            catch (Exception ex) { Android.Util.Log.Warn(AndroidFontInstaller.Tag, $"Fontes não instaladas: {ex}"); }
        });
        _ = Task.Run(() =>
        {
            try { WorkingCopy.CleanupStale(); AndroidFileService.LimparAntigos(); }
            catch (Exception ex) { Android.Util.Log.Warn(AndroidFontInstaller.Tag, $"Limpeza não feita: {ex.Message}"); }
        });
    }
}
