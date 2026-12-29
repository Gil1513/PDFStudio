using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PDFStudio.Mobile.Services.Atualizacao;

/// <summary>Versão publicada no Drive e ainda não instalada.</summary>
public sealed record NovaVersao(string Versao, int Codigo, string ApkId, string Sha256, long Tamanho, string Notas);

/// <summary>Procura, baixa e instala a versão nova. Os erros saem como <see cref="AtualizacaoException"/> com texto pronto para a pessoa.</summary>
public static partial class Atualizador
{
    private const int LimiteManifesto = 64 * 1024;
    private const long TamanhoMinimo = 1L * 1024 * 1024;
    private const long TamanhoMaximo = 300L * 1024 * 1024;

    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex PadraoSha();

    private static string PastaCache => Path.Combine(FileSystem.CacheDirectory, "atualizacao");

    /// <summary>Lê o manifesto. Devolve null se a versão publicada não é mais nova que a instalada.</summary>
    public static async Task<NovaVersao?> ProcurarAsync(CancellationToken ct)
    {
        string url = FonteDaAtualizacao.UrlDoManifesto() ?? throw new AtualizacaoException("Atualizações ainda não configuradas.");
        byte[] corpo;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            using var resposta = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            resposta.EnsureSuccessStatusCode();
            if (EhHtml(resposta)) throw new AtualizacaoException("O arquivo de versão no Drive não está público.");

            // Lê no máximo 64 KB: o manifesto é pequeno e não vale confiar no tamanho que o servidor diz.
            await using var fluxo = await resposta.Content.ReadAsStreamAsync(ct);
            using var memoria = new MemoryStream();
            var buffer = new byte[8192];
            int lidos;
            while ((lidos = await fluxo.ReadAsync(buffer, ct)) > 0)
            {
                memoria.Write(buffer, 0, lidos);
                if (memoria.Length > LimiteManifesto) throw new AtualizacaoException("O arquivo de versão no Drive é inválido.");
            }
            corpo = memoria.ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            throw new AtualizacaoException(SemRede ? "Sem conexão com a internet." : "Não foi possível consultar o Drive agora. Tente de novo.");
        }

        var versao = Interpretar(corpo);
        Preferences.Default.Set(FonteDaAtualizacao.ChaveUltimaBusca, DateTime.UtcNow.ToString("O"));
        return versao.Codigo > CodigoInstalado ? versao : null;
    }

    private static int CodigoInstalado => int.TryParse(AppInfo.Current.BuildString, out int c) ? c : 0;

    private static bool SemRede => Connectivity.Current.NetworkAccess != NetworkAccess.Internet;

    private static bool EhHtml(HttpResponseMessage r) =>
        r.Content.Headers.ContentType?.MediaType?.Equals("text/html", StringComparison.OrdinalIgnoreCase) == true;

    private static NovaVersao Interpretar(byte[] corpo)
    {
        const string invalido = "O arquivo de versão no Drive está com defeito.";
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object) throw new AtualizacaoException(invalido);

            string versao = Texto(raiz, "versao");
            string apk = Texto(raiz, "apk");
            string sha = Texto(raiz, "sha256");
            string notas = Texto(raiz, "notas");
            if (!raiz.TryGetProperty("codigo", out var c) || !c.TryGetInt32(out int codigo) || codigo <= 0) throw new AtualizacaoException(invalido);
            if (!raiz.TryGetProperty("tamanho", out var t) || !t.TryGetInt64(out long tamanho)) throw new AtualizacaoException(invalido);

            if (versao.Length == 0 || versao.Length > 20
                || !FonteDaAtualizacao.IdValido(apk)
                || !PadraoSha().IsMatch(sha)
                || tamanho < TamanhoMinimo || tamanho > TamanhoMaximo)
                throw new AtualizacaoException(invalido);

            if (notas.Length > 1000) notas = notas[..1000];
            return new NovaVersao(versao, codigo, apk, sha.ToLowerInvariant(), tamanho, notas);
        }
        catch (JsonException)
        {
            throw new AtualizacaoException(invalido);
        }
    }

    private static string Texto(JsonElement raiz, string nome) =>
        raiz.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";

    /// <summary>Baixa o APK para o cache, confere tamanho e SHA-256 e devolve o caminho.</summary>
    public static async Task<string> BaixarAsync(NovaVersao v, IProgress<double> progresso, CancellationToken ct)
    {
        Directory.CreateDirectory(PastaCache);
        string destino = Path.Combine(PastaCache, $"PDFStudio-{v.Codigo}.apk");
        string parcial = destino + ".parcial";
        try
        {
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var resposta = await http.GetAsync(FonteDaAtualizacao.UrlDoApk(v.ApkId), HttpCompletionOption.ResponseHeadersRead, ct);
            resposta.EnsureSuccessStatusCode();
            if (EhHtml(resposta)) throw new AtualizacaoException("O APK no Drive não está público.");

            using var sha = SHA256.Create();
            long total = 0;
            await using (var origem = await resposta.Content.ReadAsStreamAsync(ct))
            await using (var saida = new FileStream(parcial, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                while (true)
                {
                    // Sem dados por 60 s = conexão parada.
                    using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    limite.CancelAfter(TimeSpan.FromSeconds(60));
                    int lidos = await origem.ReadAsync(buffer, limite.Token);
                    if (lidos == 0) break;
                    total += lidos;
                    if (total > v.Tamanho) throw new AtualizacaoException(Diferente);
                    sha.TransformBlock(buffer, 0, lidos, null, 0);
                    await saida.WriteAsync(buffer.AsMemory(0, lidos), ct);
                    progresso.Report((double)total / v.Tamanho);
                }
            }
            sha.TransformFinalBlock([], 0, 0);

            string calculado = Convert.ToHexString(sha.Hash!);
            if (total != v.Tamanho || !calculado.Equals(v.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new AtualizacaoException(Diferente);

            File.Move(parcial, destino, overwrite: true);
            return destino;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            Apagar(parcial);
            throw new AtualizacaoException("A conexão ficou parada. Tente de novo.");
        }
        catch (HttpRequestException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Apagar(parcial);
            throw new AtualizacaoException(SemRede ? "Sem conexão com a internet." : "Não foi possível baixar a atualização agora. Tente de novo.");
        }
        catch
        {
            Apagar(parcial); // inclui cancelamento pela pessoa
            throw;
        }
    }

    private const string Diferente = "O arquivo baixado veio diferente do esperado. Tente de novo.";

    private static void Apagar(string arquivo)
    {
        try { File.Delete(arquivo); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Abre o instalador do Android. Devolve false se antes é preciso permitir a instalação por este app.</summary>
    public static async Task<bool> InstalarAsync(string apk)
    {
#if ANDROID
        var contexto = Android.App.Application.Context;
        if (!contexto.PackageManager!.CanRequestPackageInstalls())
        {
            var configuracao = new Android.Content.Intent(Android.Provider.Settings.ActionManageUnknownAppSources,
                Android.Net.Uri.Parse("package:" + contexto.PackageName));
            configuracao.AddFlags(Android.Content.ActivityFlags.NewTask);
            contexto.StartActivity(configuracao);
            return false;
        }
        await Launcher.Default.OpenAsync(new OpenFileRequest { File = new ReadOnlyFile(apk, "application/vnd.android.package-archive") });
        return true;
#else
        await Task.CompletedTask;
        return false;
#endif
    }

    /// <summary>Apaga o que sobrou de downloads anteriores (chamar ao iniciar o app).</summary>
    public static void LimparAntigos()
    {
        try { if (Directory.Exists(PastaCache)) Directory.Delete(PastaCache, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>Erro com mensagem já escrita para quem usa o app.</summary>
public sealed class AtualizacaoException(string mensagem) : Exception(mensagem);
