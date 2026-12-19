using System.Runtime.CompilerServices;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Editar;

/// <summary>
/// Tudo do modo Editar num documento aberto: a barra de ferramentas, os fluxos (adicionar texto, imagem, editar texto
/// existente, link, marca d'água...) e o que foi copiado. Um objeto por visualizador; toda alteração do PDF passa por
/// <see cref="IViewerHost.ApplyAsync"/>.
/// </summary>
internal sealed partial class SessaoEditar
{
    private static readonly ConditionalWeakTable<IViewerHost, SessaoEditar> Sessoes = [];

    public static SessaoEditar De(IViewerHost host) => Sessoes.GetValue(host, h => new SessaoEditar(h));

    private readonly IViewerHost _host;

    private SessaoEditar(IViewerHost host) => _host = host;

    public bool Ativo { get; private set; }

    public async Task EntrarAsync()
    {
        if (Ativo) return;
        if (_host.Comentarios.Ativo) await _host.Comentarios.SairAsync();
        Ativo = true;
        _host.BackHandler = AoVoltar;
        _host.ShowToolbar(new BarraEditar(this));
        _host.ShowMessage("Escolha o que fazer: escrever texto, pôr imagem, mudar um texto que já existe ou criar um link.");
    }

    public Task SairAsync()
    {
        if (!Ativo) return Task.CompletedTask;
        Ativo = false;
        _host.Comentarios.CancelarEscolha();
        DesligarContornos();
        _host.BackHandler = null;
        _host.ShowSheet(null);
        _host.ShowToolbar(null);
        _selecao.Clear();
        return Task.CompletedTask;
    }

    private bool AoVoltar()
    {
        _ = SairAsync();
        return true;
    }

    /// <summary>O documento foi fechado.</summary>
    public void Reiniciar()
    {
        Ativo = false;
        _selecao.Clear();
        _copiado = null;
        _separadas.Clear();
        DesligarContornos();
    }

    // ------------------------------------------------------------------ peças comuns

    private async Task<EscolhaNaPagina?> EscolherPonto(string dica)
    {
        _host.ShowSheet(null);
        var r = await _host.Comentarios.EscolherPontoAsync(dica);
        if (Ativo) _host.BackHandler = AoVoltar;
        return r;
    }

    private async Task<EscolhaNaPagina?> EscolherArea(string dica)
    {
        _host.ShowSheet(null);
        var r = await _host.Comentarios.EscolherAreaAsync(dica);
        if (Ativo) _host.BackHandler = AoVoltar;
        return r;
    }

    /// <summary>Roda uma alteração pelo visualizador (um passo de desfazer). Devolve true se o arquivo mudou (deu certo).</summary>
    private async Task<bool> Aplicar(Action<string, string> operacao, string nome)
    {
        string antes = _host.CurrentFile;
        long marca = HoraDo(antes);
        await _host.ApplyAsync(operacao, nome);
        return !string.Equals(antes, _host.CurrentFile, StringComparison.Ordinal) || HoraDo(_host.CurrentFile) != marca;
    }

    private static long HoraDo(string arquivo)
    {
        try { return File.GetLastWriteTimeUtc(arquivo).Ticks; } catch (IOException) { return 0; }
    }

    private void Fechar() => _host.ShowSheet(null);

    private static string PastaTemporaria()
    {
        string p = Path.Combine(FileSystem.CacheDirectory, "editar", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(p);
        return p;
    }
}
