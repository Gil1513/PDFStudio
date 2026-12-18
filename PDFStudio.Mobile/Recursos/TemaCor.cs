namespace PDFStudio.Mobile.Recursos;

/// <summary>Cores do tema para quem monta telas em código (nas telas XAML use {t:Tema Chave}).</summary>
internal static class TemaCor
{
    /// <summary>Liga a propriedade de cor à chave do tema (Texto, Superficie…): troca sozinha entre claro e escuro.</summary>
    public static void Aplicar(BindableObject alvo, BindableProperty propriedade, string chave)
    {
        var recursos = Application.Current?.Resources ?? throw new InvalidOperationException("Recursos do aplicativo ainda não existem.");
        alvo.SetAppThemeColor(propriedade, (Color)recursos[chave + "Claro"], (Color)recursos[chave + "Escuro"]);
    }
}
