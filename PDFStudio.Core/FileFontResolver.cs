using PdfSharp.Fonts;

namespace PDFStudio.Core;

/// <summary>
/// Localizador de fontes por arquivo, para onde não há GDI (Android): varre pastas de .ttf, descobre família e
/// estilo de cada um (tabela "name") e entrega os bytes ao PDFsharp. Fontes PostScript (CFF), coleções e arquivos
/// estragados ficam de fora, pois o PDFsharp não consegue gravá-los.
/// </summary>
public sealed class FileFontResolver : IFontResolver
{
    private const long MaxFontBytes = 30L * 1024 * 1024; // nenhuma fonte de verdade chega perto disso

    private readonly object _gate = new();
    private readonly string[] _folders;
    private readonly Dictionary<string, byte[]> _bytes = new(); // arquivos já lidos (o caminho é o nome da face)
    private Dictionary<string, Dictionary<(bool Bold, bool Italic), string>> _families = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _names = [];

    /// <param name="folders">Pastas a varrer, em ordem de prioridade; as que não existem são ignoradas.</param>
    public FileFontResolver(IEnumerable<string> folders)
    {
        _folders = [.. folders];
        Forget();
    }

    /// <summary>Arquivos de fonte com os bytes já lidos (para os testes).</summary>
    internal int CachedCount
    {
        get { lock (_gate) return _bytes.Count; }
    }

    /// <summary>Famílias que existem de verdade (sem os apelidos Arial, Calibri…), em ordem alfabética e sem repetir.</summary>
    public IReadOnlyList<string> Families
    {
        get { lock (_gate) return _names; }
    }

    /// <summary>Varre as pastas de novo (uma fonte pode ter sido adicionada agora).</summary>
    public void Forget()
    {
        var families = new Dictionary<string, Dictionary<(bool, bool), string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in _folders)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(folder).Where(f => Path.GetExtension(f) is { } e
                    && (e.Equals(".ttf", StringComparison.OrdinalIgnoreCase) || e.Equals(".otf", StringComparison.OrdinalIgnoreCase))).OrderBy(f => f, StringComparer.Ordinal).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            foreach (var file in files)
            {
                try
                {
                    if (new FileInfo(file).Length > MaxFontBytes) continue;
                    var info = FontFiles.InspectFile(file); // só o começo do arquivo: nada de ler centenas de fontes inteiras
                    if (info.Kind != FontFileKind.TrueType) continue;
                    var (bold, italic) = ParseStyle(info.Style);
                    if (!families.TryGetValue(info.Family, out var styles)) families[info.Family] = styles = new();
                    styles.TryAdd((bold, italic), file); // a primeira ocorrência ganha
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // arquivo sumiu ou sem permissão: segue sem ele
                }
            }
        }
        lock (_gate)
        {
            _families = families;
            _names = [.. families.Keys.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)];
            // Os bytes só entram no cache quando alguém pede a fonte; aqui sai o que não vale mais.
            var keep = families.Values.SelectMany(s => s.Values).ToHashSet(StringComparer.Ordinal);
            foreach (var key in _bytes.Keys.Where(k => !keep.Contains(k)).ToList()) _bytes.Remove(key);
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        lock (_gate)
        {
            string family = familyName.Trim();
            if (!_families.TryGetValue(family, out var styles) || styles.Count == 0)
            {
                // Nomes do Windows usados pelo Core (Arial, Calibri…): vale a fonte gêmea, se o app a tem.
                if (!FontLibrary.Twins.TryGetValue(family, out var twin) || !_families.TryGetValue(twin, out styles) || styles.Count == 0) return null;
            }
            if (styles.TryGetValue((isBold, isItalic), out var exact)) return new FontResolverInfo(exact);

            // Falta a variação: usa a mais parecida e pede ao PDFsharp que simule o que faltou.
            (bool, bool)[] order = [(false, isItalic), (isBold, false), (false, false)];
            foreach (var key in order)
                if (styles.TryGetValue(key, out var file))
                    return new FontResolverInfo(file, isBold && !key.Item1, isItalic && !key.Item2);
            return new FontResolverInfo(styles.Values.First()); // só variações que não pedimos (ex.: só negrito): melhor que nada
        }
    }

    public byte[]? GetFont(string faceName)
    {
        lock (_gate)
        {
            if (_bytes.TryGetValue(faceName, out var cached)) return cached;
            if (!_families.Values.Any(s => s.ContainsValue(faceName))) return null; // só entrega o que a varredura achou
            try
            {
                return _bytes[faceName] = File.ReadAllBytes(faceName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>Estilo da fonte ("Bold Italic", "SemiBold", "Oblique"…) em (negrito, itálico).</summary>
    internal static (bool Bold, bool Italic) ParseStyle(string style)
    {
        string s = style.ToLowerInvariant();
        bool bold = s.Contains("bold") || s.Contains("black") || s.Contains("heavy"); // semibold/demibold/extrabold já contêm "bold"
        bool italic = s.Contains("italic") || s.Contains("oblique");
        return (bold, italic);
    }
}
