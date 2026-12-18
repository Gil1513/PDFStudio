namespace PDFStudio.Mobile.Services;

public partial interface IFileService
{
    /// <summary>Grava o arquivo no lugar de onde o documento veio (content:// do seletor ou do "Abrir com").
    /// Devolve false, sem gravar nada, se não se sabe de onde veio ou se o Android não deixa escrever ali.</summary>
    Task<bool> GravarNaOrigemAsync(string copiaLocal, string arquivo);

    /// <summary>Abre a tela "Salvar como" do Android e grava o arquivo no lugar escolhido. Devolve o nome do arquivo gravado,
    /// ou null se a pessoa cancelou. O lugar escolhido passa a ser a origem do documento (os próximos "Salvar" gravam lá).</summary>
    Task<string?> GravarCopiaAsync(string copiaLocal, string nomeSugerido, string arquivo);
}
