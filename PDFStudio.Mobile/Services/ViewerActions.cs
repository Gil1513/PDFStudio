namespace PDFStudio.Mobile.Services;

/// <summary>Uma entrada do menu "⋮" do visualizador.</summary>
/// <param name="Title">Texto do menu, verbo no infinitivo ("Compartilhar", "Imprimir").</param>
/// <param name="Order">Posição no menu (menor primeiro).</param>
/// <param name="Run">O que fazer ao tocar.</param>
/// <param name="IsAvailable">Se aparece para este documento (null = sempre).</param>
public sealed record ViewerAction(string Title, int Order, Func<IViewerHost, Task> Run, Func<IViewerHost, bool>? IsAvailable = null);

/// <summary>
/// Ponto de encaixe do visualizador: cada parte do app registra aqui as suas ações e ouve a abertura de documentos,
/// sem mexer na <see cref="Pages.ViewerPage"/>. Registre só no início do app (nos arquivos de <c>Frentes/</c>).
/// </summary>
public static class ViewerActions
{
    private static readonly List<ViewerAction> _todas = [];

    public static IReadOnlyList<ViewerAction> All => _todas;

    public static void Add(ViewerAction action)
    {
        _todas.Add(action);
        _todas.Sort((a, b) => a.Order.CompareTo(b.Order));
    }

    /// <summary>Um documento acabou de aparecer na tela (já tem páginas). Útil para recentes e "abrir na última página".</summary>
    public static event Action<IViewerHost>? DocumentOpened;

    /// <summary>A pessoa saiu do visualizador.</summary>
    public static event Action<IViewerHost>? DocumentClosed;

    internal static void RaiseOpened(IViewerHost host) => DocumentOpened?.Invoke(host);

    internal static void RaiseClosed(IViewerHost host) => DocumentClosed?.Invoke(host);
}
