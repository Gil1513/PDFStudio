namespace PDFStudio.Mobile.Comentar;

/// <summary>As ferramentas da barra do modo Comentar. <see cref="Ler"/> é o visualizador sem ferramenta (só rolar e copiar texto).</summary>
public enum Ferramenta { Ler, Selecionar, Realcar, Sublinhar, Riscar, Caneta, Forma, Texto, Nota, Carimbo }

public enum TipoForma { Retangulo, Oval, Linha, Seta }

internal static class FerramentaInfo
{
    /// <summary>Com estas, um dedo desenha e dois dedos rolam; nas outras, um dedo rola e o toque curto age.</summary>
    public static bool Desenha(this Ferramenta f) => f is Ferramenta.Realcar or Ferramenta.Sublinhar or Ferramenta.Riscar or Ferramenta.Caneta or Ferramenta.Forma;

    public static bool MarcaTexto(this Ferramenta f) => f is Ferramenta.Realcar or Ferramenta.Sublinhar or Ferramenta.Riscar;

    public static string Nome(this Ferramenta f) => f switch
    {
        Ferramenta.Selecionar => "Selecionar",
        Ferramenta.Realcar => "Realçar",
        Ferramenta.Sublinhar => "Sublinhar",
        Ferramenta.Riscar => "Riscar",
        Ferramenta.Caneta => "Caneta",
        Ferramenta.Forma => "Formas",
        Ferramenta.Texto => "Texto",
        Ferramenta.Nota => "Nota",
        Ferramenta.Carimbo => "Carimbo",
        _ => "Ler",
    };

    public static string Icone(this Ferramenta f) => f switch
    {
        Ferramenta.Realcar => "realce",
        Ferramenta.Sublinhar => "sublinhar",
        Ferramenta.Riscar => "riscar",
        Ferramenta.Caneta => "caneta",
        Ferramenta.Forma => "formas",
        Ferramenta.Texto => "texto",
        Ferramenta.Nota => "nota",
        Ferramenta.Carimbo => "carimbo",
        _ => "",
    };

    /// <summary>Dica curta mostrada ao escolher a ferramenta.</summary>
    public static string Dica(this Ferramenta f) => f switch
    {
        Ferramenta.Selecionar => "Toque num comentário para selecionar. Segure para mais opções.",
        Ferramenta.Realcar => "Arraste o dedo sobre o texto para realçar. Dois dedos rolam a página.",
        Ferramenta.Sublinhar => "Arraste o dedo sobre o texto para sublinhar. Dois dedos rolam a página.",
        Ferramenta.Riscar => "Arraste o dedo sobre o texto para riscar. Dois dedos rolam a página.",
        Ferramenta.Caneta => "Desenhe com o dedo. Dois dedos rolam a página.",
        Ferramenta.Forma => "Arraste na página para desenhar a forma. Dois dedos rolam a página.",
        Ferramenta.Texto => "Toque na página onde o texto deve ficar.",
        Ferramenta.Nota => "Toque na página onde a nota deve ficar.",
        Ferramenta.Carimbo => "Toque na página onde o carimbo deve ficar.",
        _ => "",
    };
}
