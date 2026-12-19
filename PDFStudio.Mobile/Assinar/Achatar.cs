using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>Achatar (<see cref="PdfFlatten"/>): comentários e campos de formulário viram parte da página. Mesmas opções e textos do PC.</summary>
internal static class Achatar
{
    public static async Task AbrirAsync(IViewerHost host)
    {
        int comentarios, campos;
        try
        {
            (comentarios, campos) = await Task.Run(() => PdfFlatten.Count(host.CurrentFile));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Ui.Mensagem(host, "Não foi possível ler o PDF", "O arquivo não pôde ser lido para contar o que há para achatar.");
            return;
        }
        if (comentarios == 0 && campos == 0)
        {
            Ui.Mensagem(host, "Nada para achatar", "Este PDF não tem comentários nem campos de formulário (links e assinaturas não contam).");
            return;
        }

        var (linhaCom, chaveCom) = Ui.Interruptor($"Comentários ({comentarios})", comentarios > 0);
        var (linhaCam, chaveCam) = Ui.Interruptor($"Campos de formulário ({campos})", campos > 0);
        chaveCom.IsEnabled = comentarios > 0;
        chaveCam.IsEnabled = campos > 0;
        var achatar = Ui.BotaoPrimario("Achatar", async (_, _) =>
        {
            bool fazerCom = chaveCom.IsToggled, fazerCam = chaveCam.IsToggled;
            if (!fazerCom && !fazerCam) { host.ShowMessage("Marque o que achatar."); return; }
            host.ShowSheet(null);
            FlattenResult? resultado = null;
            await host.ApplyAsync((entrada, saida) => resultado = PdfFlatten.Apply(entrada, saida, fazerCom, fazerCam), "Achatar");
            if (resultado is null) return;
            var partes = new List<string>();
            if (resultado.Comments > 0) partes.Add(Ui.Plural(resultado.Comments, "comentário", "comentários"));
            if (resultado.Fields > 0) partes.Add(Ui.Plural(resultado.Fields, "campo", "campos"));
            string resumo = $"{string.Join(" e ", partes)} agora fazem parte da página.";
            if (resultado.WithoutAppearance > 0)
                Ui.Mensagem(host, "Achatado, com ressalva",
                    $"{resumo} {Ui.Plural(resultado.WithoutAppearance, "item não tinha", "itens não tinham")} desenho guardado no PDF (ou estava oculto) e saiu sem aparecer. Você pode desfazer.", "alerta");
            else
                host.ShowMessage("Achatado. Você pode desfazer até salvar.");
        });
        achatar.Margin = new Thickness(0, 4, 0, 0);

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Achatar"));
        pilha.Add(Ui.Corpo("O que for achatado passa a ser parte do desenho da página, do jeito que aparece agora: não pode mais ser editado, movido ou apagado, e campos deixam de ser preenchíveis. " +
                           "Links continuam funcionando e campos de assinatura digital não são alterados."));
        pilha.Add(linhaCom);
        pilha.Add(linhaCam);
        pilha.Add(Ui.Legenda("Até salvar, o botão de desfazer volta atrás."));
        pilha.Add(Ui.Botoes(Ui.BotaoSecundario("Cancelar", (_, _) => host.ShowSheet(null)), achatar));
        host.ShowSheet(pilha);
    }
}
