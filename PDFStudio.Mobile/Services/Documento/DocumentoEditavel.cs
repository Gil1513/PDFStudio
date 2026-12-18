using PDFStudio.Core;

namespace PDFStudio.Mobile.Services.Documento;

/// <summary>
/// O documento aberto como cópia de trabalho (<see cref="WorkingCopy"/> do Core): cada alteração cria uma versão nova,
/// o que dá desfazer/refazer. A cópia só existe depois da primeira alteração. Guarda também a senha de abrir, só na
/// memória, para proteger o PDF de novo ao salvar.
/// </summary>
public sealed class DocumentoEditavel : IDisposable
{
    private WorkingCopy? _trabalho;

    /// <summary>Senha usada para abrir o PDF (só na memória, enquanto o documento está aberto). Null = sem senha.</summary>
    public string? Senha { get; set; }

    public bool Iniciado => _trabalho is not null;
    public bool TemAlteracoes => _trabalho?.IsDirty ?? false;
    public bool PodeDesfazer => _trabalho?.CanUndo ?? false;
    public bool PodeRefazer => _trabalho?.CanRedo ?? false;

    /// <summary>Versão que deve aparecer na tela, ou null se ainda não houve alteração.</summary>
    public string? ArquivoAtual => _trabalho?.CurrentPath;

    /// <summary>Cria a cópia de trabalho a partir de um arquivo legível.</summary>
    public void Iniciar(string arquivoLegivel)
    {
        if (_trabalho is not null) return;
        _trabalho = new WorkingCopy(arquivoLegivel);
    }

    public void Aplicar(Action<string, string> operacao, string rotulo) =>
        (_trabalho ?? throw new InvalidOperationException("O documento ainda não foi iniciado.")).Apply(operacao, rotulo);

    public void Desfazer() => _trabalho?.Undo();
    public void Refazer() => _trabalho?.Redo();

    /// <summary>
    /// Monta o arquivo final do "Salvar" numa pasta temporária: a versão atual, protegida de novo com a senha se o PDF
    /// abriu com senha. <paramref name="semSenha"/> decide o que fazer se não der para proteger (true = salva sem senha).
    /// Devolve null se a pessoa preferiu não salvar sem senha.
    /// </summary>
    public async Task<string?> GerarArquivoFinalAsync(Func<Task<bool>> semSenha)
    {
        var trabalho = _trabalho ?? throw new InvalidOperationException("O documento ainda não foi iniciado.");
        string pasta = Path.Combine(FileSystem.CacheDirectory, "salvar");
        Directory.CreateDirectory(pasta);
        string saida = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".pdf");
        string atual = trabalho.CurrentPath;
        string? senha = Senha;
        if (!string.IsNullOrEmpty(senha))
        {
            try
            {
                await Task.Run(() => PdfPasswords.Protect(atual, new PasswordOptions(senha), saida));
                return saida;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                Apagar(saida);
                if (!await semSenha()) return null;
            }
        }
        File.Copy(atual, saida, overwrite: true);
        return saida;
    }

    /// <summary>A versão atual passa a ser a salva (não há mais alterações pendentes).</summary>
    public void MarcarSalvo()
    {
        if (_trabalho is null) return;
        string descartavel = Path.Combine(FileSystem.CacheDirectory, "salvar", Guid.NewGuid().ToString("N") + ".marca");
        Directory.CreateDirectory(Path.GetDirectoryName(descartavel)!);
        _trabalho.SaveAs(descartavel); // o Core só marca como salvo gravando; o arquivo em si não interessa
        Apagar(descartavel);
    }

    public static void Apagar(string? caminho)
    {
        try { if (caminho is not null && File.Exists(caminho)) File.Delete(caminho); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        _trabalho?.Dispose();
        _trabalho = null;
        Senha = null;
    }
}
