namespace PDFStudio.Mobile.Services;

/// <summary>Atalhos de navegação e o que chega de fora ("Abrir com"), tratado quando o Shell já está de pé.</summary>
public static class Navegacao
{
    private static Func<Task<string>>? _pendente;

    /// <summary>O Shell da janela principal, ou null enquanto a janela ainda não existe (Shell.Current lança nesse caso).</summary>
    private static Shell? ShellAtual => Application.Current?.Windows.FirstOrDefault()?.Page as Shell;

    /// <summary>Abre o visualizador; <paramref name="pagina"/> (base 0) é onde o documento começa.</summary>
    public static Task AbrirVisualizadorAsync(string caminho, int pagina = 0)
    {
        // Já está num visualizador ("Abrir com" chegou com outro arquivo): troca em vez de empilhar.
        var shell = ShellAtual ?? throw new InvalidOperationException("A tela ainda não existe.");
        string prefixo = shell.CurrentPage is Pages.ViewerPage ? "../" : "";
        return shell.GoToAsync($"{prefixo}viewer?path={Uri.EscapeDataString(caminho)}&page={pagina}");
    }

    /// <summary>Guarda um arquivo que chegou de fora (importa quando for processado).</summary>
    public static void Receber(Func<Task<string>> importar) => _pendente = importar;

    /// <summary>Abre o que chegou de fora. Se o Shell ainda não existe, fica guardado para a próxima chamada.</summary>
    public static async Task ProcessarPendenteAsync()
    {
        var shell = ShellAtual;
        if (shell?.CurrentPage is null) return;
        var importar = Interlocked.Exchange(ref _pendente, null);
        if (importar is null) return;
        try
        {
            string caminho = await importar();
            await AbrirVisualizadorAsync(caminho);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await shell.DisplayAlertAsync("Não foi possível abrir",
                "O arquivo não pôde ser lido. Confira se ele ainda existe e tente de novo.", "OK");
        }
    }
}
