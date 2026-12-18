using System.Globalization;

namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>Textos amigáveis para datas e tamanhos.</summary>
public static class Formatacao
{
    private static readonly string[] Meses = ["jan.", "fev.", "mar.", "abr.", "mai.", "jun.", "jul.", "ago.", "set.", "out.", "nov.", "dez."];

    public static string Quando(DateTime data, DateTime? agora = null)
    {
        var hoje = (agora ?? DateTime.Now).Date;
        if (data.Date == hoje) return "Hoje, " + data.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (data.Date == hoje.AddDays(-1)) return "Ontem";
        string mes = Meses[data.Month - 1];
        return data.Year == hoje.Year ? $"{data.Day} de {mes}" : $"{data.Day} de {mes} de {data.Year}";
    }

    public static string Tamanho(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{Math.Round(bytes / 1024.0):0} KB";
        return (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " MB";
    }
}
