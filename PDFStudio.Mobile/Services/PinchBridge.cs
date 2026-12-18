namespace PDFStudio.Mobile.Services;

/// <summary>
/// Pinça de dois dedos vinda do detector nativo da Activity. Existe porque o ScrollView nativo do modo zoom
/// toma os toques e cancela o PinchGestureRecognizer do MAUI. Só tem ouvinte com o modo zoom aberto.
/// </summary>
public static class PinchBridge
{
    /// <summary>Recebe o estado e o fator DESDE O EVENTO ANTERIOR (1 = sem mudança).</summary>
    public static Action<GestureStatus, double>? Handler { get; set; }
}
