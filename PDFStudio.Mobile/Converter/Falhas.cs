using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Converter;

/// <summary>De onde vem o PDF de uma ferramenta: o documento aberto no visualizador (<see cref="Host"/>) ou um arquivo escolhido na aba Ferramentas.</summary>
internal sealed record Fonte(string Caminho, string Nome, IViewerHost? Host, int PaginaAtual);

/// <summary>Mensagens claras em português para o que pode dar errado (nunca a mensagem crua da exceção).</summary>
internal static class Falhas
{
    public const string ComSenha = "Este PDF tem senha. Abra-o no PDF Studio primeiro.";

    public static string Mensagem(Exception ex, string acao)
    {
        System.Diagnostics.Debug.WriteLine($"PDFStudio: falha ao {acao}: {ex}");
        string texto = ex.Message;
        return ex switch
        {
            PdfPasswordException => ComSenha,
            _ when texto.Contains("password", StringComparison.OrdinalIgnoreCase) || texto.Contains("senha", StringComparison.OrdinalIgnoreCase) => ComSenha,
            OutOfMemoryException or Java.Lang.OutOfMemoryError => "O aparelho ficou sem memória para isto. Feche outros apps ou tente um nível mais leve.",
            IOException when texto.Contains("ENOSPC", StringComparison.Ordinal) || texto.Contains("No space", StringComparison.OrdinalIgnoreCase) =>
                "Não há espaço livre no aparelho. Apague alguns arquivos e tente de novo.",
            IOException or UnauthorizedAccessException => "Não foi possível ler ou gravar o arquivo. Confira se ele ainda está no aparelho e tente de novo.",
            _ => $"Não foi possível {acao}. O arquivo pode estar danificado.",
        };
    }

    /// <summary>
    /// Confere se a ferramenta pode usar o PDF. Devolve a mensagem para a pessoa, ou null se está tudo certo.
    /// <paramref name="exigirCopia"/>: PDF→imagem e PDF→Word respeitam a restrição "não copiar" do autor, como o programa do PC.
    /// </summary>
    public static async Task<string?> VerificarAsync(string caminho, bool exigirCopia) => await Task.Run(() =>
    {
        try
        {
            if (PdfPasswords.Inspect(caminho) == PasswordState.OpenPassword) return ComSenha;
            if (exigirCopia && !PdfPasswords.Permissions(caminho).Copy)
                return "Quem criou este PDF não permite copiar o conteúdo dele (restrição de permissões).";
            return null;
        }
        catch (Exception ex)
        {
            return Mensagem(ex, "ler este PDF");
        }
    });

    /// <summary>
    /// Abre a tela da ferramenta já com "Abrindo o PDF…" (arquivos grandes demoram para ser conferidos) e, passada a conferência, chama
    /// <paramref name="montar"/> para pôr as opções. Se o PDF não serve (senha, sem permissão de copiar), fecha a tela e explica.
    /// </summary>
    public static async Task AbrirFolhaAsync(Page origem, string titulo, string caminho, bool exigirCopia, Func<FolhaConversao, Task> montar)
    {
        var folha = new FolhaConversao(titulo);
        folha.MostrarEspera("Abrindo o PDF…");
        await origem.Navigation.PushModalAsync(folha);
        string? problema = await VerificarAsync(caminho, exigirCopia);
        if (folha.Cancelamento.IsCancellationRequested) return; // a pessoa saiu enquanto isso
        if (problema is not null)
        {
            await folha.FecharAsync();
            await origem.DisplayAlertAsync(titulo, problema, "OK");
            return;
        }
        try
        {
            await montar(folha);
        }
        catch (Exception ex)
        {
            await folha.FecharAsync();
            await origem.DisplayAlertAsync(titulo, Mensagem(ex, "abrir este PDF"), "OK");
        }
    }
}

/// <summary>Andamento que também serve de ponto de cancelamento: o Core chama <c>Report</c> a cada etapa e, se a pessoa cancelou, a exceção interrompe a conversão.</summary>
internal sealed class Relato(CancellationToken cancelamento, Action<double> aoMudar, int total = 100) : IProgress<double>, IProgress<int>
{
    public void Report(double fracao)
    {
        cancelamento.ThrowIfCancellationRequested();
        aoMudar(fracao);
    }

    public void Report(int passo) => Report(passo / (double)Math.Max(1, total));
}
