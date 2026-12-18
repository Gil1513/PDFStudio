namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>O que Início e Arquivos fazem do mesmo jeito com um documento: abrir, menu de toque longo, abrir do aparelho.</summary>
public sealed class AcoesDocumento(Acervo acervo, IFileService arquivos)
{
    private bool _ocupado;

    /// <summary>Abre na última página lida. Se o arquivo sumiu, tira da lista e avisa. Devolve false se sumiu.</summary>
    public async Task<bool> AbrirAsync(ItemDocumento item, Action<string> avisar)
    {
        if (_ocupado) return true;
        _ocupado = true;
        try
        {
            if (!File.Exists(item.Caminho))
            {
                acervo.Remover(item.Caminho);
                avisar($"{item.Nome} não está mais no aparelho e saiu da lista.");
                return false;
            }
            await Navegacao.AbrirVisualizadorAsync(item.Caminho, acervo.UltimaPagina(item.Caminho));
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            avisar("Não foi possível abrir o arquivo. Tente de novo.");
            return true;
        }
        finally
        {
            _ocupado = false;
        }
    }

    /// <summary>Menu do toque longo. Devolve true se a lista mudou (favorito ou remoção).</summary>
    public async Task<bool> MenuAsync(Page pagina, ItemDocumento item, Action<string> avisar)
    {
        string favoritar = item.Favorito ? "Desfavoritar" : "Favoritar";
        string? escolha = await pagina.DisplayActionSheetAsync(item.Nome, "Cancelar", null, favoritar, "Compartilhar", "Remover da lista");
        switch (escolha)
        {
            case "Favoritar":
            case "Desfavoritar":
                AlternarFavorito(item);
                return true;
            case "Compartilhar":
                try { await Acervo.CompartilharAsync(item); }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    avisar("Não foi possível compartilhar este arquivo.");
                }
                return false;
            case "Remover da lista":
                acervo.Remover(item.Caminho);
                avisar($"{item.Nome} saiu da lista. O arquivo original continua no aparelho.");
                return true;
            default:
                return false;
        }
    }

    public void AlternarFavorito(ItemDocumento item)
    {
        bool novo = !item.Favorito;
        acervo.Favoritar(item.Caminho, novo);
        item.Favorito = novo;
    }

    /// <summary>Seletor de documentos do Android; abre o escolhido na última página lida.</summary>
    public async Task AbrirDoAparelhoAsync(Page pagina)
    {
        if (_ocupado) return;
        _ocupado = true;
        try
        {
            string? caminho = await arquivos.PickPdfAsync();
            if (caminho is not null) await Navegacao.AbrirVisualizadorAsync(caminho, acervo.UltimaPagina(caminho));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await pagina.DisplayAlertAsync("Não foi possível abrir",
                "O arquivo não pôde ser lido. Confira se ele ainda existe e tente de novo.", "OK");
        }
        finally
        {
            _ocupado = false;
        }
    }
}
