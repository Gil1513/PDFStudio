using Android.App;
using Android.Content;
using Android.Provider;
using PDFStudio.Mobile.Services.Biblioteca;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// Onde vão os arquivos que uma ferramenta cria (juntar, dividir, converter, comprimir...): uma pasta de trabalho no cache,
/// depois "Salvar como" num arquivo, numa pasta escolhida, ou na biblioteca do app (que aparece em Início e Arquivos).
/// Compartilhado entre as frentes: não mude o que existe, acrescente se precisar e avise no relatório.
/// </summary>
public static class Resultados
{
    private static string PastaBase => Path.Combine(FileSystem.CacheDirectory, "resultados");

    /// <summary>Uma pasta vazia e só sua no cache, para a ferramenta gravar a saída. Pastas com mais de 1 hora são apagadas.</summary>
    public static string NovaPastaDeTrabalho()
    {
        try
        {
            if (Directory.Exists(PastaBase))
                foreach (string antiga in Directory.EnumerateDirectories(PastaBase))
                    if (DateTime.UtcNow - Directory.GetCreationTimeUtc(antiga) > TimeSpan.FromHours(1))
                        Directory.Delete(antiga, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        string pasta = Path.Combine(PastaBase, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    /// <summary>Tela "Salvar como" do Android para um arquivo. Devolve o nome gravado, ou null se a pessoa cancelou.</summary>
    /// <param name="mime">Ex.: "application/pdf", "image/png",
    /// "application/vnd.openxmlformats-officedocument.wordprocessingml.document".</param>
    public static async Task<string?> SalvarComoAsync(string arquivo, string nomeSugerido, string mime)
    {
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType(mime);
        intent.PutExtra(Intent.ExtraTitle, nomeSugerido);

        var (codigo, dados) = await ActivityResults.StartAsync(intent);
        if (codigo != Result.Ok || dados?.Data is not { } uri) return null;

        var resolver = Resolver();
        await using (var saida = resolver.OpenOutputStream(uri, "wt") ?? throw new IOException("Não foi possível gravar neste lugar."))
        await using (var entrada = File.OpenRead(arquivo))
            await entrada.CopyToAsync(saida);
        return NomeDe(resolver, uri) ?? nomeSugerido;
    }

    /// <summary>
    /// A pessoa escolhe uma pasta do aparelho e todos os arquivos são gravados lá, com o nome que têm.
    /// Devolve quantos foram gravados, ou null se a pessoa cancelou.
    /// </summary>
    public static async Task<int?> SalvarNaPastaAsync(IReadOnlyList<string> arquivos, string mime)
    {
        var (codigo, dados) = await ActivityResults.StartAsync(new Intent(Intent.ActionOpenDocumentTree));
        if (codigo != Result.Ok || dados?.Data is not { } arvore) return null;

        var resolver = Resolver();
        var pasta = DocumentsContract.BuildDocumentUriUsingTree(arvore, DocumentsContract.GetTreeDocumentId(arvore))
                    ?? throw new IOException("Não foi possível usar esta pasta.");
        int gravados = 0;
        foreach (string arquivo in arquivos)
        {
            var novo = DocumentsContract.CreateDocument(resolver, pasta, mime, Path.GetFileName(arquivo))
                       ?? throw new IOException("Não foi possível criar o arquivo nesta pasta.");
            await using (var saida = resolver.OpenOutputStream(novo, "wt") ?? throw new IOException("Não foi possível gravar nesta pasta."))
            await using (var entrada = File.OpenRead(arquivo))
                await entrada.CopyToAsync(saida);
            gravados++;
        }
        return gravados;
    }

    /// <summary>
    /// Guarda um PDF novo na biblioteca do app (aparece nos recentes e na aba Arquivos) e devolve o caminho dele,
    /// pronto para <see cref="Navegacao.AbrirVisualizadorAsync"/>. O nome é o que a pessoa vê.
    /// </summary>
    public static Task<string> GuardarNaBibliotecaAsync(string arquivo, string nome) => Task.Run(() =>
    {
        string pasta = Path.Combine(Acervo.Pasta, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        string destino = Path.Combine(pasta, NomeSeguro(nome));
        File.Copy(arquivo, destino, overwrite: true);
        Acervo.Atual.Recentes.Add(destino);
        return destino;
    });

    /// <summary>Tira do nome o que o Android não aceita (barras, dois-pontos...).</summary>
    public static string NomeSeguro(string? nome)
    {
        string limpo = Path.GetFileName((nome ?? "").Replace('\\', '/'));
        foreach (char c in Path.GetInvalidFileNameChars()) limpo = limpo.Replace(c, '_');
        limpo = limpo.Trim();
        return limpo.Length == 0 ? "documento.pdf" : limpo;
    }

    private static ContentResolver Resolver() =>
        Android.App.Application.Context.ContentResolver ?? throw new IOException("Sem acesso aos arquivos do aparelho.");

    private static string? NomeDe(ContentResolver resolver, Android.Net.Uri uri)
    {
        try
        {
            using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            return cursor is not null && cursor.MoveToFirst() ? cursor.GetString(0) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
