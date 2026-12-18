using Microsoft.Maui.Graphics;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// O que o visualizador oferece às outras partes do app (ações do menu "⋮", recentes, painéis). Quem implementa é a
/// <see cref="Pages.ViewerPage"/>. Índices de página começam em 0.
/// </summary>
public interface IViewerHost
{
    /// <summary>A tela do visualizador (para alertas, folhas e navegação).</summary>
    Page Page { get; }

    /// <summary>O arquivo que a pessoa abriu (cópia local do app, nunca a cópia temporária sem senha).</summary>
    string OriginalPath { get; }

    /// <summary>O arquivo legível que está na tela agora: pode ser a cópia sem senha ou a cópia de trabalho com edições.
    /// É este que as funções do Core devem ler.</summary>
    string CurrentFile { get; }

    /// <summary>Nome que a pessoa conhece (ex.: "contrato.pdf").</summary>
    string DisplayName { get; }

    int PageCount { get; }

    /// <summary>Página mais visível agora.</summary>
    int CurrentPage { get; }

    /// <summary>Tamanho da página em pontos PDF (1/72 pol.), já com a rotação aplicada.</summary>
    SizeF PageSize(int index);

    /// <summary>Rola até a página (sem animação).</summary>
    Task GoToPageAsync(int index);

    /// <summary>Muda quando a página mais visível muda.</summary>
    event EventHandler<int>? CurrentPageChanged;

    /// <summary>Mostra uma barra/painel acima da barra de modos (ex.: o leitor de voz). Null tira o painel.</summary>
    void ShowPanel(View? panel);

    /// <summary>Avisa curto no rodapé (some sozinho).</summary>
    void ShowMessage(string text);
}
