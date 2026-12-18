using System.Text.Json;

namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>
/// De onde veio cada cópia local (o content:// do seletor ou do "Abrir com"), guardado em origens.json para sobreviver
/// ao fechamento do app. É isso que deixa o "Salvar" gravar de volta no arquivo original depois de abrir o app de novo.
/// </summary>
internal static class OrigensStore
{
    private static readonly object _trava = new();
    private static Dictionary<string, string>? _mapa;

    private static string Arquivo => Path.Combine(FileSystem.AppDataDirectory, "origens.json");

    private static Dictionary<string, string> Mapa
    {
        get
        {
            if (_mapa is not null) return _mapa;
            try
            {
                if (File.Exists(Arquivo))
                    _mapa = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Arquivo));
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
            return _mapa ??= new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    public static string? Obter(string caminhoLocal)
    {
        lock (_trava) return Mapa.TryGetValue(caminhoLocal, out var uri) ? uri : null;
    }

    /// <summary>A cópia local que já veio deste mesmo endereço (para não duplicar o arquivo ao abrir de novo), se ainda existe.</summary>
    public static string? CopiaDe(string uri)
    {
        lock (_trava)
            return Mapa.Where(p => p.Value == uri && File.Exists(p.Key)).Select(p => p.Key).FirstOrDefault();
    }

    public static void Definir(string caminhoLocal, string uri)
    {
        lock (_trava)
        {
            Mapa[caminhoLocal] = uri;
            Gravar();
        }
    }

    public static string? Remover(string caminhoLocal)
    {
        lock (_trava)
        {
            if (!Mapa.Remove(caminhoLocal, out var uri)) return null;
            Gravar();
            return uri;
        }
    }

    /// <summary>Esquece as origens de cópias que não existem mais. Devolve os endereços esquecidos.</summary>
    public static List<string> Podar()
    {
        lock (_trava)
        {
            var sumidos = Mapa.Keys.Where(k => !File.Exists(k)).ToList();
            var uris = new List<string>();
            foreach (string k in sumidos) { uris.Add(Mapa[k]); Mapa.Remove(k); }
            if (sumidos.Count > 0) Gravar();
            return uris;
        }
    }

    public static bool AlguemUsa(string uri)
    {
        lock (_trava) return Mapa.Values.Contains(uri);
    }

    private static void Gravar()
    {
        try
        {
            string temp = Arquivo + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Mapa));
            File.Move(temp, Arquivo, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
