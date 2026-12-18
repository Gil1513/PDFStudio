using Android.Content;
using PDFStudio.Core;

namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>
/// Os documentos do app: recentes (com estrela e última página lida) e a biblioteca de cópias em
/// <c>AppDataDirectory/documentos/&lt;id&gt;/&lt;nome&gt;.pdf</c>. As cópias ficam fora do cache (que o Android apaga).
/// </summary>
public sealed class Acervo
{
    private static readonly TimeSpan IdadeMaxima = TimeSpan.FromDays(7);
    private static readonly TimeSpan EsperaGravarPagina = TimeSpan.FromMilliseconds(500);

    public static Acervo Atual { get; } = new();

    /// <summary>Onde ficam as cópias dos arquivos abertos (uma subpasta por documento).</summary>
    public static string Pasta => Path.Combine(FileSystem.AppDataDirectory, "documentos");

    public RecentFilesStore Recentes { get; } = new(Path.Combine(FileSystem.AppDataDirectory, "recentes.json"));

    private readonly object _paginaTrava = new();
    private readonly Timer _gravarPagina;
    private (string Caminho, int Pagina)? _paginaPendente;
    private int _paginaAoAbrir;
    private long _abertoEm;

    private Acervo()
    {
        _gravarPagina = new Timer(_ => GravarPaginaPendente(), null, Timeout.Infinite, Timeout.Infinite);
    }

    // ---------------------------------------------------------------- ouvir o visualizador

    internal static void AoAbrir(IViewerHost host)
    {
        var acervo = Atual;
        acervo.Recentes.Add(host.OriginalPath);
        acervo._paginaAoAbrir = host.CurrentPage;
        acervo._abertoEm = Environment.TickCount64;
#if DEBUG
        Android.Util.Log.Info("PDFStudio.Origem", $"{host.DisplayName}: origem={OrigensStore.Obter(host.OriginalPath) ?? "(desconhecida)"}, página inicial={host.CurrentPage + 1}");
#endif
        host.CurrentPageChanged -= acervo.AoMudarPagina;
        host.CurrentPageChanged += acervo.AoMudarPagina;
    }

    internal static void AoFechar(IViewerHost host)
    {
        var acervo = Atual;
        host.CurrentPageChanged -= acervo.AoMudarPagina;
        acervo.GravarPaginaPendente();
    }

    private void AoMudarPagina(object? sender, int pagina)
    {
        if (sender is not IViewerHost host) return;
        // Ao abrir numa página adiante, o visualizador ainda avisa "página 1" nos primeiros instantes (a lista começa em zero
        // antes de rolar até lá). Esse aviso falso não pode apagar a página guardada.
        if (_paginaAoAbrir > 0 && pagina != _paginaAoAbrir && Environment.TickCount64 - _abertoEm < 2000) return;
        lock (_paginaTrava) _paginaPendente = (host.OriginalPath, pagina + 1); // o Core guarda base 1
        _gravarPagina.Change(EsperaGravarPagina, Timeout.InfiniteTimeSpan);
    }

    private void GravarPaginaPendente()
    {
        (string Caminho, int Pagina)? pendente;
        lock (_paginaTrava) { pendente = _paginaPendente; _paginaPendente = null; }
        if (pendente is { } p) Recentes.SetLastPage(p.Caminho, p.Pagina);
    }

    /// <summary>Onde abrir o documento (base 0): na última página lida.</summary>
    public int UltimaPagina(string caminho)
    {
        GravarPaginaPendente();
        return Recentes.Find(Path.GetFullPath(caminho)) is { LastPage: > 1 } e ? e.LastPage - 1 : 0;
    }

    // ---------------------------------------------------------------- listas

    /// <summary>Recentes: favoritos primeiro, depois do mais novo para o mais antigo.</summary>
    public List<ItemDocumento> ListarRecentes()
    {
        return Recentes.Entries
            .OrderByDescending(e => e.Starred)
            .ThenByDescending(e => e.LastOpened)
            .Select(e =>
            {
                string quando = Formatacao.Quando(e.LastOpened);
                string detalhe = e.LastPage > 1 ? $"{quando} · página {e.LastPage}" : quando;
                return Item(e.Path, e.LastOpened, e.Starred, detalhe, comTamanho: false);
            })
            .ToList();
    }

    /// <summary>Biblioteca: todos os documentos que o app guarda.</summary>
    public List<ItemDocumento> ListarBiblioteca()
    {
        var lista = new List<ItemDocumento>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (string arquivo in ArquivosDaPasta())
        {
            vistos.Add(arquivo);
            var entrada = Recentes.Find(arquivo);
            var data = entrada?.LastOpened ?? File.GetLastWriteTime(arquivo);
            lista.Add(Item(arquivo, data, entrada?.Starred ?? false, Formatacao.Quando(data), comTamanho: true));
        }
        return lista;
    }

    private static ItemDocumento Item(string caminho, DateTime data, bool favorito, string detalhe, bool comTamanho)
    {
        long tamanho = 0;
        try { tamanho = new FileInfo(caminho).Length; } catch (IOException) { }
        if (comTamanho) detalhe = $"{detalhe} · {Formatacao.Tamanho(tamanho)}";
        return new ItemDocumento
        {
            Caminho = caminho,
            Nome = Path.GetFileName(caminho),
            Detalhe = detalhe,
            Data = data,
            Tamanho = tamanho,
            Favorito = favorito,
        };
    }

    private static IEnumerable<string> ArquivosDaPasta()
    {
        if (!Directory.Exists(Pasta)) yield break;
        foreach (string pasta in Directory.EnumerateDirectories(Pasta))
            foreach (string arquivo in Directory.EnumerateFiles(pasta, "*.pdf"))
                yield return arquivo;
    }

    /// <summary>Tira dos recentes (e da lista) os arquivos que não existem mais. Devolve os nomes.</summary>
    public List<string> RemoverAusentes()
    {
        var nomes = new List<string>();
        foreach (var entrada in Recentes.Entries)
        {
            if (File.Exists(entrada.Path)) continue;
            nomes.Add(Path.GetFileName(entrada.Path));
            Remover(entrada.Path);
        }
        return nomes;
    }

    // ---------------------------------------------------------------- ações

    public void Favoritar(string caminho, bool favorito)
    {
        if (Recentes.Find(Path.GetFullPath(caminho)) is null)
        {
            if (!favorito) return;
            Recentes.Add(caminho); // documento da biblioteca que ainda não estava nos recentes
        }
        Recentes.SetStarred(Path.GetFullPath(caminho), favorito);
    }

    /// <summary>Tira dos recentes e apaga a cópia local (o arquivo original no aparelho não é tocado).</summary>
    public void Remover(string caminho)
    {
        Recentes.Remove(Path.GetFullPath(caminho));
        Miniaturas.Apagar(caminho);
        string? uri = OrigensStore.Remover(caminho);
        if (uri is not null && !OrigensStore.AlguemUsa(uri)) SoltarPermissao(uri);

        string? pasta = Path.GetDirectoryName(caminho);
        try
        {
            if (pasta is not null && string.Equals(Path.GetDirectoryName(pasta), Pasta, StringComparison.Ordinal))
                Directory.Delete(pasta, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static Task CompartilharAsync(ItemDocumento item) =>
        Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = item.Nome,
            File = new ShareFile(item.Caminho, "application/pdf"),
        });

    private static void SoltarPermissao(string uri)
    {
        try
        {
            var resolver = Android.App.Application.Context.ContentResolver;
            resolver?.ReleasePersistableUriPermission(Android.Net.Uri.Parse(uri)!,
                ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
        }
        catch (Java.Lang.Exception) { /* já não havia permissão guardada */ }
    }

    // ---------------------------------------------------------------- limpeza

    /// <summary>Ao iniciar: apaga só as cópias que não estão nos recentes e têm mais de 7 dias.</summary>
    public static void LimparAntigos()
    {
        var acervo = Atual;
        try
        {
            if (Directory.Exists(Pasta))
            {
                var emUso = new HashSet<string>(acervo.Recentes.Entries.Select(e => Path.GetDirectoryName(e.Path) ?? ""), StringComparer.Ordinal);
                foreach (string pasta in Directory.EnumerateDirectories(Pasta))
                {
                    if (emUso.Contains(pasta)) continue;
                    if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(pasta) < IdadeMaxima) continue;
                    foreach (string arquivo in Directory.EnumerateFiles(pasta, "*.pdf")) Miniaturas.Apagar(arquivo);
                    try { Directory.Delete(pasta, recursive: true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            foreach (string uri in OrigensStore.Podar())
                if (!OrigensStore.AlguemUsa(uri)) SoltarPermissao(uri);
        }
        catch (IOException) { }
    }
}
