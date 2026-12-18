using Android.App;
using Android.Content;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// Abre uma tela do sistema (ex.: ACTION_OPEN_DOCUMENT, ACTION_CREATE_DOCUMENT) e espera a resposta, sem que cada parte
/// do app precise mexer na MainActivity. A MainActivity entrega as respostas em <see cref="Deliver"/>.
/// </summary>
public static class ActivityResults
{
    private static int _proximo = 7100;
    private static readonly Dictionary<int, TaskCompletionSource<(Result Code, Intent? Data)>> _esperando = [];

    /// <summary>Abre a tela e devolve o resultado (Result.Ok com os dados, ou Result.Canceled).</summary>
    public static Task<(Result Code, Intent? Data)> StartAsync(Intent intent)
    {
        var atividade = Platform.CurrentActivity ?? throw new InvalidOperationException("O app não está na tela.");
        var espera = new TaskCompletionSource<(Result, Intent?)>(TaskCreationOptions.RunContinuationsAsynchronously);
        int codigo;
        lock (_esperando)
        {
            codigo = _proximo++;
            if (_proximo > 7999) _proximo = 7100;
            _esperando[codigo] = espera;
        }
        try
        {
            atividade.StartActivityForResult(intent, codigo);
        }
        catch
        {
            lock (_esperando) _esperando.Remove(codigo);
            throw;
        }
        return espera.Task;
    }

    /// <summary>Chamado pela MainActivity. Devolve false se o pedido não é daqui.</summary>
    internal static bool Deliver(int requestCode, Result resultCode, Intent? data)
    {
        TaskCompletionSource<(Result, Intent?)>? espera;
        lock (_esperando)
        {
            if (!_esperando.Remove(requestCode, out espera)) return false;
        }
        espera.TrySetResult((resultCode, data));
        return true;
    }
}
