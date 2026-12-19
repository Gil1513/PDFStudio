using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>Campos de assinatura vazios ("Assinar aqui") para alguém assinar depois: lista, adicionar e remover (<see cref="PdfSignatureFields"/>).</summary>
internal static class CamposDeAssinatura
{
    public static async Task AbrirAsync(IViewerHost host)
    {
        List<SignatureField> campos;
        try
        {
            campos = await Task.Run(() => PdfSignatureFields.List(host.CurrentFile));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Ui.Mensagem(host, "Não foi possível ler o PDF", "O arquivo não pôde ser lido para listar os campos de assinatura.");
            return;
        }

        var pilha = new VerticalStackLayout { Spacing = 6 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Campos de assinatura"));
        pilha.Add(Ui.Legenda("Um campo aparece como \"Assinar aqui\". Quem receber o PDF pode assinar dentro dele (aqui: Assinar, Assinar com certificado)."));
        if (campos.Count == 0)
            pilha.Add(Ui.Corpo("Este PDF ainda não tem campos de assinatura."));
        foreach (var campo in campos)
        {
            var c = campo;
            string legenda = c.Signed ? $"Página {c.Page + 1} · já assinado" : $"Página {c.Page + 1} · vazio";
            var linha = Ui.Linha(c.Signed ? "escudo" : "campo", $"\"{c.Name}\"", legenda, async () =>
            {
                if (c.Signed)
                {
                    Ui.Mensagem(host, $"Campo \"{c.Name}\"", "Este campo já tem uma assinatura e não pode ser removido (isso a invalidaria).");
                    return;
                }
                await host.GoToPageAsync(c.Page);
                bool sim = await Ui.Confirmar(host, $"Remover o campo \"{c.Name}\"?", "O campo está vazio. Você pode desfazer até salvar.", "Remover", perigo: true);
                if (!sim) return;
                await host.ApplyAsync((entrada, saida) => PdfSignatureFields.Remove(entrada, c.Name, saida), "Remover campo de assinatura");
                host.ShowMessage($"Campo \"{c.Name}\" removido.");
            }, seta: false);
            pilha.Add(linha);
        }
        pilha.Add(Ui.Botoes(
            Ui.BotaoSecundario("Fechar", (_, _) => host.ShowSheet(null)),
            Ui.BotaoPrimario("Adicionar campo", async (_, _) => await AdicionarAsync(host))));
        host.ShowSheet(pilha);
    }

    private static async Task AdicionarAsync(IViewerHost host)
    {
        host.ShowSheet(null);
        var escolha = await host.Comentarios.EscolherAreaAsync("Arraste para marcar onde o campo de assinatura vai ficar.");
        if (escolha is not { } e) return;

        double largura = Math.Max(e.Area.Width, PdfSignatureFields.MinWidth), altura = Math.Max(e.Area.Height, PdfSignatureFields.MinHeight);
        var pagina = host.PageSize(e.Pagina);
        double x = Math.Max(0, Math.Min(e.Area.X, pagina.Width - largura)), y = Math.Max(0, Math.Min(e.Area.Y, pagina.Height - altura));
        string sugestao;
        try { sugestao = await Task.Run(() => PdfSignatureFields.SuggestName(host.CurrentFile)); }
        catch (Exception) { sugestao = "Assinatura1"; }

        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var nome = Ui.Campo("Nome do campo", "Nome do campo", sugestao, teclado: Keyboard.Text);
        var erro = Ui.Erro();
        var criar = Ui.BotaoPrimario("Criar", (_, _) =>
        {
            string n = (nome.Text ?? "").Trim();
            if (n.Length == 0) { erro.Text = "Dê um nome ao campo."; erro.IsVisible = true; return; }
            if (n.Contains('.')) { erro.Text = "O nome do campo não pode ter ponto."; erro.IsVisible = true; return; }
            tcs.TrySetResult(n); // antes de fechar: fechar a folha avisa "cancelou"
            host.ShowSheet(null);
        });
        var pilha = new VerticalStackLayout { Spacing = 10 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Campo de assinatura"));
        pilha.Add(nome);
        pilha.Add(Ui.Legenda($"Página {e.Pagina + 1}, {largura / 72 * 2.54:0.#} × {altura / 72 * 2.54:0.#} cm."));
        pilha.Add(erro);
        pilha.Add(Ui.Botoes(Ui.BotaoSecundario("Cancelar", (_, _) => { tcs.TrySetResult(null); host.ShowSheet(null); }), criar));
        host.ShowSheet(pilha, () => tcs.TrySetResult(null));
        string? escolhido = await tcs.Task;
        if (escolhido is null) return;

        await host.ApplyAsync((entrada, saida) => PdfSignatureFields.Add(entrada, e.Pagina, x, y, largura, altura, escolhido, saida), "Adicionar campo de assinatura");
        host.ShowMessage($"Campo \"{escolhido}\" criado na página {e.Pagina + 1}.");
    }
}
