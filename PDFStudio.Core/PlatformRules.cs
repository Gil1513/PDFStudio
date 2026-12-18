using System.Security.Cryptography.X509Certificates;

namespace PDFStudio.Core;

/// <summary>Regras que mudam de sistema para sistema (maiúsculas em nomes de arquivo, chaves de certificado).</summary>
internal static class PlatformRules
{
    /// <summary>Windows, macOS e iOS não diferenciam maiúsculas em nomes de arquivo; Linux e Android diferenciam.</summary>
    internal static bool PathsIgnoreCase(bool windows, bool apple) => windows || apple;

    internal static StringComparison PathComparison =>
        PathsIgnoreCase(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || OperatingSystem.IsMacCatalyst())
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    internal static StringComparer PathComparer =>
        PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Os dois caminhos apontam para o mesmo arquivo (comparação pelo caminho completo).</summary>
    internal static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), PathComparison);

    /// <summary>Procura por extensão sem diferenciar maiúsculas em qualquer sistema ("*.TTF" também).</summary>
    internal static IEnumerable<string> EnumerateByExtension(string folder, string pattern) =>
        Directory.EnumerateFiles(folder, pattern, new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive });

    /// <summary>
    /// Como abrir o .pfx. EphemeralKeySet (a chave não vai para o disco) não existe no macOS/iOS (lança
    /// PlatformNotSupportedException); no Android o .NET aceita a opção (só recusa PersistKeySet) e a chave fica na memória do mesmo jeito. Nos que não aceitam usa-se o padrão.
    /// </summary>
    internal static X509KeyStorageFlags KeyFlags() =>
        KeyFlags(OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsAndroid());

    internal static X509KeyStorageFlags KeyFlags(bool ephemeralSupported) =>
        ephemeralSupported ? X509KeyStorageFlags.EphemeralKeySet : X509KeyStorageFlags.DefaultKeySet;
}
