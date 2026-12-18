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

    // ------------------------------------------------------------ edição (frente A)

    /// <summary>
    /// Altera o PDF: <paramref name="operation"/> recebe (arquivo atual, arquivo novo) e grava o novo com uma função do Core.
    /// Roda fora da tela principal, recarrega as páginas mantendo a página atual e mostra um erro claro se falhar.
    /// Cada chamada vira um passo de desfazer, com o nome <paramref name="label"/> (ex.: "Girar página").
    /// </summary>
    Task ApplyAsync(Action<string, string> operation, string label);

    /// <summary>Há alterações ainda não salvas.</summary>
    bool HasChanges { get; }

    Task UndoAsync();

    Task RedoAsync();

    /// <summary>Grava no arquivo de onde o documento veio (ou, sem permissão para isso, pergunta onde salvar uma cópia).
    /// Devolve false se não salvou (cancelou ou deu erro).</summary>
    Task<bool> SaveAsync();

    /// <summary>Pergunta onde salvar uma cópia e grava lá. Devolve false se não salvou.</summary>
    Task<bool> SaveCopyAsync();

    // ------------------------------------------------------------ comentar (frente D)

    /// <summary>Tudo do modo Comentar neste documento (ferramenta, seleção, lista de comentários).</summary>
    Comentar.SessaoComentario Comentarios { get; }

    /// <summary>Põe uma barra de ferramentas no lugar da barra de modos (Ler, Comentar…). Null devolve a barra de modos.</summary>
    void ShowToolbar(View? bar);

    /// <summary>Barra flutuante no alto do documento (menu da seleção de texto, "Concluir desenho"). Null tira.</summary>
    void ShowFloatingBar(View? bar);

    /// <summary>Folha inferior com o conteúdo dado (sobe acima do teclado). Null fecha. <paramref name="closed"/> roda quando a folha fecha por toque fora ou voltar.</summary>
    void ShowSheet(View? content, Action? closed = null);

    /// <summary>Quem está em primeiro plano (o modo Comentar) trata o "voltar" do Android antes do visualizador: devolve true se tratou.</summary>
    Func<bool>? BackHandler { get; set; }
}
