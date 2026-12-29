using System.Text.RegularExpressions;

namespace PDFStudio.Mobile.Services.Atualizacao;

/// <summary>De onde vêm as atualizações: uma pasta pública do Google Drive com o manifesto (versao.json) e o APK.</summary>
public static partial class FonteDaAtualizacao
{
    /// <summary>ID do versao.json no Drive. Vazio = atualização ainda não configurada (ver docs/atualizacao.md).</summary>
    public const string ManifestoId = "1vfrIk8by8L6bU6U7dK_i7aRCPrKpwuTF";

    /// <summary>Preferência que guarda o aviso "Agora não" (código da versão recusada).</summary>
    public const string ChaveRecusada = "atualizacao_recusada";
    public const string ChaveAutomatica = "atualizacao_auto";
    public const string ChaveUltimaBusca = "atualizacao_ultima_busca";

    [GeneratedRegex("^[A-Za-z0-9_-]{10,128}$")]
    private static partial Regex PadraoId();

    /// <summary>Só deixa entrar na URL um ID que tenha o formato de ID do Drive (nada de "/", "?" ou "&amp;").</summary>
    public static bool IdValido(string? id) => id is not null && PadraoId().IsMatch(id);

    /// <summary>Há de onde buscar? Falso enquanto o dono não preencheu o ID (e não há gancho de teste).</summary>
    public static bool Configurada => UrlDoManifesto() is not null;

    /// <summary>URL do manifesto, ou null se não configurada.</summary>
    public static string? UrlDoManifesto()
    {
#if DEBUG
        // Gancho de teste: aponta para um manifesto local/de teste sem mexer no ID gravado no app.
        string teste = Preferences.Default.Get("debug_atualizacao_manifesto", "");
        if (teste.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return teste;
#endif
        return IdValido(ManifestoId) ? $"https://drive.google.com/uc?export=download&id={ManifestoId}" : null;
    }

    /// <summary>URL de download do APK; o ID já deve ter sido validado.</summary>
    public static string UrlDoApk(string id)
    {
        if (!IdValido(id)) throw new ArgumentException("ID do APK inválido.", nameof(id));
        return $"https://drive.usercontent.google.com/download?id={id}&export=download&confirm=t";
    }
}
