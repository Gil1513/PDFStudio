using Android.App;
using Android.Content;
using Android.Provider;
using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Editar;

// Anexos (arquivos guardados dentro do PDF): listar, adicionar, salvar no aparelho, abrir (só os seguros) e remover.
internal sealed partial class SessaoEditar
{
    private static string Tamanho(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.#} MB",
    };

    public async Task MostrarAnexosAsync()
    {
        string arquivo = _host.CurrentFile;
        List<AttachmentInfo> lista;
        try { lista = await Task.Run(() => PdfAttachments.List(arquivo)); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _host.ShowMessage("Não foi possível ler os anexos deste PDF.");
            return;
        }
        var pilha = new VerticalStackLayout { Spacing = 2 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Anexos"));
        pilha.Add(Pecas.Legenda(lista.Count == 0 ? "Este PDF não tem arquivos anexados." : Pecas.Plural(lista.Count, "arquivo anexado", "arquivos anexados") + ". Toque num para ver o que fazer."));
        foreach (var a in lista)
        {
            var info = a;
            string detalhe = Tamanho(a.Size) + (a.PageIndex is { } p ? $" · preso à página {p + 1}" : "") + (a.Description.Length > 0 ? $" · {a.Description}" : "");
            pilha.Add(Pecas.Linha("anexo", a.Name, () => { MostrarAnexo(info); return Task.CompletedTask; }, detalhe: detalhe));
        }
        pilha.Add(Pecas.Linha("novo", "Adicionar um arquivo", AdicionarAnexoAsync));
        pilha.Add(Pecas.BotaoSecundario("Fechar", Fechar));
        _host.ShowSheet(pilha, null);
    }

    private void MostrarAnexo(AttachmentInfo a)
    {
        bool arriscado = PdfAttachments.IsRisky(a.Name);
        var pilha = new VerticalStackLayout { Spacing = 2 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo(a.Name));
        pilha.Add(Pecas.Legenda(Tamanho(a.Size) + (a.Description.Length > 0 ? " · " + a.Description : "")));
        pilha.Add(Pecas.Linha("abrir", "Abrir em outro app", () => AbrirAnexoAsync(a), detalhe: arriscado ? "Este tipo de arquivo não é aberto por segurança" : "Compartilha com o app que você escolher"));
        pilha.Add(Pecas.Linha("compartilhar", "Salvar no aparelho", () => SalvarAnexoAsync(a)));
        if (a.PageIndex is null) pilha.Add(Pecas.Linha("lixo", "Remover do PDF", () => RemoverAnexoAsync(a), perigo: true));
        pilha.Add(Pecas.BotaoSecundario("Voltar", () => _ = MostrarAnexosAsync()));
        _host.ShowSheet(pilha, null);
    }

    private async Task AbrirAnexoAsync(AttachmentInfo a)
    {
        if (PdfAttachments.IsRisky(a.Name))
        {
            await _host.Page.DisplayAlertAsync("Não dá para abrir este anexo", $"\"{a.Name}\" é de um tipo que o app não abre por segurança (pode ser um programa ou um arquivo que roda código). Você pode salvá-lo no aparelho.", "OK");
            return;
        }
        bool ok = await _host.Page.DisplayAlertAsync("Abrir o anexo?", $"\"{a.Name}\" será enviado para outro app do aparelho. Abra apenas se confiar neste documento.", "Abrir", "Cancelar");
        if (!ok) return;
        try
        {
            string pasta = PastaTemporaria();
            string nome = PdfAttachments.SafeFileName(a.Name);
            string destino = Path.Combine(pasta, nome);
            string origem = _host.CurrentFile;
            await Task.Run(() => File.WriteAllBytes(destino, PdfAttachments.Read(origem, a)));
            string mime = Android.Webkit.MimeTypeMap.Singleton?.GetMimeTypeFromExtension(Path.GetExtension(nome).TrimStart('.').ToLowerInvariant()) ?? "application/octet-stream";
            Fechar();
            await Share.Default.RequestAsync(new ShareFileRequest { Title = nome, File = new ShareFile(destino, mime) });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await _host.Page.DisplayAlertAsync("Não foi possível abrir o anexo", ex is InvalidOperationException ? ex.Message : "O anexo não pôde ser lido.", "OK");
        }
    }

    private async Task SalvarAnexoAsync(AttachmentInfo a)
    {
        try
        {
            string pasta = PastaTemporaria();
            string nome = PdfAttachments.SafeFileName(a.Name);
            string temp = Path.Combine(pasta, nome);
            string origem = _host.CurrentFile;
            await Task.Run(() => File.WriteAllBytes(temp, PdfAttachments.Read(origem, a)));
            string mime = Android.Webkit.MimeTypeMap.Singleton?.GetMimeTypeFromExtension(Path.GetExtension(nome).TrimStart('.').ToLowerInvariant()) ?? "application/octet-stream";
            string? salvo = await Resultados.SalvarComoAsync(temp, nome, mime);
            if (salvo is not null) _host.ShowMessage($"Salvo em {salvo}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await _host.Page.DisplayAlertAsync("Não foi possível salvar o anexo", ex is InvalidOperationException ? ex.Message : "Não foi possível gravar o arquivo neste lugar.", "OK");
        }
    }

    private async Task RemoverAnexoAsync(AttachmentInfo a)
    {
        bool ok = await _host.Page.DisplayAlertAsync("Remover o anexo?", $"\"{a.Name}\" sai do PDF. Dá para voltar com Desfazer.", "Remover", "Cancelar");
        if (!ok) return;
        Fechar();
        int numero = a.Number;
        if (await Aplicar((i, o) => PdfAttachments.Remove(i, numero, o), "Remover anexo")) _host.ShowMessage("Anexo removido. Use Desfazer para voltar.");
    }

    private async Task AdicionarAnexoAsync()
    {
        try
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            var (codigo, dados) = await ActivityResults.StartAsync(intent);
            if (codigo != Result.Ok || dados?.Data is not { } uri) return;
            var resolver = Android.App.Application.Context.ContentResolver ?? throw new IOException("Sem acesso aos arquivos do aparelho.");
            string nome = "anexo";
            try
            {
                using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
                if (cursor is not null && cursor.MoveToFirst() && cursor.GetString(0) is { Length: > 0 } n) nome = n;
            }
            catch (Exception) { }
            nome = PdfAttachments.SafeFileName(nome);
            string pasta = PastaTemporaria();
            string copia = Path.Combine(pasta, nome);
            long tamanho = 0;
            await Task.Run(() =>
            {
                using var entrada = resolver.OpenInputStream(uri) ?? throw new IOException("Não foi possível abrir o arquivo.");
                using var saida = File.Create(copia);
                entrada.CopyTo(saida);
                tamanho = saida.Length;
            });
            if (tamanho > PdfAttachments.MaxSize)
            {
                await _host.Page.DisplayAlertAsync("Arquivo grande demais", $"O arquivo passa do máximo de {PdfAttachments.MaxSize / 1024 / 1024} MB que cabe num anexo.", "OK");
                return;
            }
            var descricao = Pecas.Campo("", "Descrição (opcional)", "Descrição do anexo");
            descricao.MaxLength = 200;
            var pilha = new VerticalStackLayout { Spacing = 8 };
            pilha.Add(Pecas.Puxador());
            pilha.Add(Pecas.Titulo("Anexar arquivo"));
            pilha.Add(Pecas.Corpo($"{nome} ({Tamanho(tamanho)})"));
            pilha.Add(descricao);
            pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", Fechar), Pecas.BotaoPrimario("Anexar", async () =>
            {
                string d = descricao.Text ?? "";
                Fechar();
                if (await Aplicar((i, o) => PdfAttachments.Add(i, copia, d, o), "Anexar arquivo")) _host.ShowMessage("Arquivo anexado. Use Desfazer para voltar.");
            })));
            _host.ShowSheet(pilha, null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await _host.Page.DisplayAlertAsync("Não foi possível anexar", "Não foi possível ler o arquivo escolhido.", "OK");
        }
    }
}
