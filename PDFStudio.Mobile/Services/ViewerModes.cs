namespace PDFStudio.Mobile.Services;

/// <summary>Um modo da barra inferior do visualizador (Comentar, Editar, Assinar, Organizar).</summary>
/// <param name="Name">Exatamente o rótulo do botão: "Comentar", "Editar", "Assinar" ou "Organizar".</param>
/// <param name="Enter">O que fazer ao tocar no botão (abrir uma tela, trocar a barra de ferramentas...).</param>
public sealed record ViewerMode(string Name, Func<IViewerHost, Task> Enter);

/// <summary>
/// Ponto de encaixe da barra de modos: o botão de um modo só fica ativo quando alguém o registra aqui.
/// Registre só no início do app (nos arquivos de <c>Frentes/</c>). "Ler" é do visualizador e não entra aqui.
/// </summary>
public static class ViewerModes
{
    private static readonly Dictionary<string, ViewerMode> _modos = new(StringComparer.Ordinal);

    public static void Add(ViewerMode mode) => _modos[mode.Name] = mode;

    public static ViewerMode? Find(string name) => _modos.GetValueOrDefault(name);
}
