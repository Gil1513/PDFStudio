using PDFStudio.Core;
using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Lote;

/// <summary>Opções da ação → andamento por arquivo com Cancelar → tela de resultado. Reaproveita a tela de ferramenta de Converter (<see cref="FolhaConversao"/>).</summary>
internal static class LoteExecucao
{
    /// <summary>Andamento do Lote: o Core avisa a cada arquivo e a barra anda de arquivo em arquivo.</summary>
    private sealed class Andamento(FolhaConversao folha) : IProgress<BatchProgress>
    {
        public void Report(BatchProgress p)
        {
            double fracao = p.Total == 0 ? 0 : p.Done / (double)p.Total;
            string detalhe = p.CurrentFile.Length == 0 ? "" : $"Arquivo {Math.Min(p.Done + 1, p.Total)} de {p.Total}: {Path.GetFileName(p.CurrentFile)}";
            folha.Andar(fracao, detalhe);
        }
    }

    public static async Task AbrirAsync(Page origem, AcaoLote acao, IReadOnlyList<Entrada> entradas)
    {
        var folha = new FolhaConversao(acao.Titulo);
        var opcoes = acao.Montar(entradas);

        var tela = new VerticalStackLayout { Spacing = 8 };
        string arquivos = entradas.Count == 1 ? "1 arquivo" : $"{entradas.Count} arquivos";
        tela.Add(Montagem.Legenda($"{arquivos}. Os originais não mudam: o resultado fica numa pasta de trabalho e depois você escolhe onde guardar."));
        tela.Add(opcoes.Visual);
        Entry? sufixo = null;
        if (acao.Sufixo is not null)
        {
            var (campo, entrada) = Controles.Campo("Acrescentar ao nome", acao.Sufixo, null);
            sufixo = entrada;
            tela.Add(campo);
            tela.Add(Montagem.Legenda("Por exemplo, \"contrato.pdf\" vira \"contrato" + (acao.Sufixo.Length > 0 ? acao.Sufixo : "-novo") + acao.Extensao + "\"."));
        }

        folha.DefinirOpcoes(tela, acao.Botao, () => ExecutarAsync(origem, folha, acao, opcoes, entradas, sufixo));
        await origem.Navigation.PushModalAsync(folha);
    }

    private static async Task ExecutarAsync(Page origem, FolhaConversao folha, AcaoLote acao, Opcoes opcoes, IReadOnlyList<Entrada> entradas, Entry? sufixo)
    {
        if (opcoes.Validar() is { } erro)
        {
            await folha.DisplayAlertAsync(acao.Titulo, erro, "OK");
            return;
        }
        var rodar = opcoes.Criar();
        string pasta = Resultados.NovaPastaDeTrabalho();
        string acrescentar = (sufixo?.Text ?? "").Trim();

        folha.MostrarAndamento(acao.Andamento);
        folha.Andar(0, "");
        var ct = folha.Cancelamento;
        ResultadoLote resultado;
        try
        {
            resultado = await rodar([.. entradas.Select(e => e.Caminho)], pasta, acrescentar, new Andamento(folha), ct);
        }
        catch (OperationCanceledException)
        {
            folha.VerOpcoes();
            return;
        }
        catch (Exception ex)
        {
            folha.MostrarErro("Não foi possível concluir o lote", Falhas.Mensagem(ex, acao.Titulo.ToLowerInvariant()));
            return;
        }

        bool parou = ct.IsCancellationRequested;
        if (parou && resultado.Itens.Count == 0)
        {
            folha.VerOpcoes();
            return;
        }
        await folha.FecharAsync();
        await LoteResultadoPage.AbrirAsync(origem, acao, resultado, pasta, entradas.Count, parou);
    }
}
