namespace PDFStudio.Mobile.Services;

/// <summary>
/// Altura do teclado na tela (dp) que passa do fim do conteúdo da página. No Android 15+ a janela não encolhe mais
/// com o teclado, então as folhas inferiores sobem por esta medida.
/// </summary>
public static class KeyboardInsets
{
    private static double _altura;

    public static event Action<double>? Changed;

    public static double Height
    {
        get => _altura;
        set
        {
            if (Math.Abs(_altura - value) < 0.5) return;
            _altura = value;
            Changed?.Invoke(value);
        }
    }
}
