using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>
/// Senha (M5): colocar e tirar. Os dois geram um <b>arquivo novo</b> a partir do que está aberto (inclusive o que ainda não foi
/// salvo) e não passam pelo desfazer: um PDF protegido não abre no leitor do Android (nem o que só tem restrições), então ele não
/// pode virar a versão que está na tela, e o "Salvar" do documento aberto devolve a senha que o documento tinha ao abrir. Por isso
/// "Tirar a senha" também vira um documento novo, sem senha, que a pessoa abre ou salva onde quiser.
/// </summary>
internal static class Senhas
{
    private static (string Caminho, DateTime Data, PasswordState Estado)? _cache;

    /// <summary>Como o documento aberto estava protegido ao ser aberto (lê o arquivo original, não a cópia sem senha).</summary>
    public static PasswordState EstadoOriginal(IViewerHost host)
    {
        try
        {
            string caminho = host.OriginalPath;
            var data = File.GetLastWriteTimeUtc(caminho);
            if (_cache is { } c && c.Caminho == caminho && c.Data == data) return c.Estado;
            var estado = PdfPasswords.Inspect(caminho);
            _cache = (caminho, data, estado);
            return estado;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return PasswordState.None;
        }
    }

    public static Task AbrirMenuAsync(IViewerHost host)
    {
        var pilha = new VerticalStackLayout { Spacing = 0 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Senha"));
        pilha.Add(Ui.Linha("cadeado", "Proteger com senha", "Cria uma cópia que pede senha para abrir", () => ProtegerAsync(host)));
        if (EstadoOriginal(host) != PasswordState.None)
            pilha.Add(Ui.Linha("cadeado", "Tirar a senha", "Cria uma cópia sem senha nem restrições", () => TirarAsync(host)));
        pilha.Add(Ui.BotaoSecundario("Fechar", (_, _) => host.ShowSheet(null)));
        host.ShowSheet(pilha);
        return Task.CompletedTask;
    }

    // ------------------------------------------------------------------ colocar senha

    public static async Task ProtegerAsync(IViewerHost host)
    {
        // O que está na tela, na versão sem senha. Se ele mesmo ainda tem proteção (só restrições), a senha de permissões é pedida.
        PasswordState estadoAtual;
        try { estadoAtual = await Task.Run(() => PdfPasswords.Inspect(host.CurrentFile)); }
        catch (Exception) { estadoAtual = PasswordState.None; }

        var atual = Ui.Campo("Senha de permissões atual", "Senha de permissões atual", senha: true);
        atual.IsVisible = estadoAtual != PasswordState.None;
        var abrir = Ui.Campo("Senha para abrir", "Senha para abrir", senha: true);
        var repita = Ui.Campo("Repita a senha", "Repita a senha", senha: true);
        var (linhaLimitar, chaveLimitar) = Ui.Interruptor("Limitar o que pode ser feito", false, "Sem a senha de permissões, quem abrir o PDF fica limitado.");
        var (lImprimir, imprimir) = Ui.Interruptor("Imprimir", true);
        var (lCopiar, copiar) = Ui.Interruptor("Copiar texto e imagens", true);
        var (lEditar, editar) = Ui.Interruptor("Editar e organizar páginas", false);
        var (lComentar, comentar) = Ui.Interruptor("Comentar e preencher formulários", true);
        var dono = Ui.Campo("Senha de permissões", "Senha de permissões (diferente da de abrir)", senha: true);
        var limites = new VerticalStackLayout
        {
            Spacing = 0, IsVisible = false, Margin = new Thickness(8, 0, 0, 0),
            Children = { lImprimir, lCopiar, lEditar, lComentar, dono, Ui.Legenda("Os leitores de PDF respeitam essas restrições, mas elas não são uma proteção total. A senha para abrir é a proteção de verdade.") },
        };
        chaveLimitar.Toggled += (_, _) => limites.IsVisible = chaveLimitar.IsToggled;
        var erro = Ui.Erro();
        var criar = Ui.BotaoPrimario("Proteger", async (_, _) =>
        {
            erro.IsVisible = false;
            bool limitar = chaveLimitar.IsToggled;
            string a = abrir.Text ?? "", r = repita.Text ?? "", d = dono.Text ?? "";
            string? problema = null;
            if (a.Length == 0 && !limitar) problema = "Digite a senha para abrir (ou ligue a opção de limitar).";
            else if (a != r) problema = "As duas senhas para abrir não são iguais.";
            else if (limitar && d.Length == 0) problema = "Digite a senha de permissões.";
            else if (limitar && a == d) problema = "A senha de permissões precisa ser diferente da senha para abrir.";
            else if (limitar && imprimir.IsToggled && copiar.IsToggled && editar.IsToggled && comentar.IsToggled) problema = "Desligue pelo menos uma permissão (ou desligue a opção de limitar).";
            if (problema is not null) { erro.Text = problema; erro.IsVisible = true; return; }

            var opcoes = limitar
                ? new PasswordOptions(a, d, imprimir.IsToggled, copiar.IsToggled, editar.IsToggled, comentar.IsToggled)
                : new PasswordOptions(a);
            host.ShowSheet(null);
            await GerarProtegidoAsync(host, opcoes, atual.IsVisible ? Vazio(atual.Text) : null);
        });

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Proteger com senha"));
        pilha.Add(Ui.Legenda("Cria uma cópia protegida (criptografia AES de 128 bits). O documento que está aberto não muda. Guarde a senha: sem ela não dá para recuperar o arquivo."));
        pilha.Add(atual);
        pilha.Add(abrir);
        pilha.Add(repita);
        pilha.Add(linhaLimitar);
        pilha.Add(limites);
        pilha.Add(erro);
        pilha.Add(Ui.Botoes(Ui.BotaoSecundario("Cancelar", (_, _) => host.ShowSheet(null)), criar));
        host.ShowSheet(pilha);
    }

    private static async Task GerarProtegidoAsync(IViewerHost host, PasswordOptions opcoes, string? senhaAtual)
    {
        string pasta = Resultados.NovaPastaDeTrabalho();
        string nome = Resultados.NomeSeguro(Path.GetFileNameWithoutExtension(host.DisplayName) + " - protegido.pdf");
        string saida = Path.Combine(pasta, nome);
        try
        {
            await Task.Run(() => PdfPasswords.Protect(host.CurrentFile, opcoes, saida, senhaAtual));
        }
        catch (Exception ex) when (ex is PdfPasswordException or ArgumentException)
        {
            Ui.Mensagem(host, "Não foi possível colocar a senha", ex.Message, "alerta");
            return;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Ui.Mensagem(host, "Não foi possível colocar a senha", "O arquivo não pôde ser protegido. O documento aberto não foi alterado.", "alerta");
            return;
        }
        string o = opcoes.OpenPassword.Length > 0 ? "Será pedida a senha para abrir." : "Abre sem senha, com as restrições escolhidas.";
        MostrarNovo(host, saida, nome, "PDF protegido criado", $"{o} É um arquivo novo; o documento aberto não mudou.", "Abrir o arquivo protegido");
    }

    // ------------------------------------------------------------------ tirar a senha

    public static Task TirarAsync(IViewerHost host)
    {
        var estado = EstadoOriginal(host);
        if (estado == PasswordState.None)
        {
            Ui.Mensagem(host, "Este PDF não tem senha", "Não há nada para tirar.", "info");
            return Task.CompletedTask;
        }
        MostrarPedidoDeSenha(host, estado, null);
        return Task.CompletedTask;
    }

    private static void MostrarPedidoDeSenha(IViewerHost host, PasswordState estado, string? problema)
    {
        var senha = Ui.Campo("Senha", estado == PasswordState.Restricted ? "Senha de permissões" : "Senha do PDF", senha: true);
        var erro = Ui.Erro(problema ?? "");
        Button tirar = null!;
        tirar = Ui.BotaoPrimario("Tirar a senha", async (_, _) =>
        {
            string s = senha.Text ?? "";
            if (s.Length == 0) { erro.Text = "Digite a senha."; erro.IsVisible = true; return; }
            tirar.IsEnabled = false;
            tirar.Text = "Verificando…";
            string pasta = Resultados.NovaPastaDeTrabalho();
            string nome = Resultados.NomeSeguro(Path.GetFileNameWithoutExtension(host.DisplayName) + " (sem senha).pdf");
            string saida = Path.Combine(pasta, nome);
            try
            {
                await Task.Run(() =>
                {
                    // Confere a senha no arquivo original; depois tira a proteção do que está aberto (com as alterações ainda não salvas).
                    string teste = Path.Combine(pasta, "teste.pdf");
                    PdfPasswords.Remove(host.OriginalPath, s, teste);
                    File.Delete(teste);
                    PdfPasswords.Remove(host.CurrentFile, s, saida);
                });
            }
            catch (PdfPasswordException ex)
            {
                MostrarPedidoDeSenha(host, estado, ex.Message);
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                MostrarPedidoDeSenha(host, estado, "Não foi possível tirar a senha deste arquivo.");
                return;
            }
            MostrarNovo(host, saida, nome, "Senha tirada", "É um arquivo novo, sem senha nem restrições. O documento aberto e o original continuam protegidos.", "Abrir o arquivo sem senha");
        });
        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Tirar a senha"));
        pilha.Add(Ui.Corpo(estado == PasswordState.Restricted
            ? "Este PDF abre sem senha, mas tem restrições. Para tirá-las, digite a senha de permissões."
            : "Digite a senha do PDF. Se ele tiver também uma senha de permissões, use essa."));
        pilha.Add(senha);
        pilha.Add(erro);
        pilha.Add(Ui.Botoes(Ui.BotaoSecundario("Cancelar", (_, _) => host.ShowSheet(null)), tirar));
        host.ShowSheet(pilha);
        senha.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () => senha.Focus());
    }

    // ------------------------------------------------------------------ resultado: arquivo novo

    private static void MostrarNovo(IViewerHost host, string arquivo, string nome, string titulo, string texto, string abrirRotulo)
    {
        var pilha = new VerticalStackLayout { Spacing = 10 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo(titulo));
        pilha.Add(Ui.Corpo(texto));
        pilha.Add(Ui.Legenda(nome));
        pilha.Add(Ui.BotaoPrimario(abrirRotulo, async (_, _) => await Ui.AbrirNovoAsync(host, arquivo, nome)));
        pilha.Add(Ui.BotaoSecundario("Salvar no aparelho", async (_, _) =>
        {
            try
            {
                string? salvo = await Resultados.SalvarComoAsync(arquivo, nome, "application/pdf");
                if (salvo is not null) host.ShowMessage($"Salvo em {salvo}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                host.ShowMessage("Não foi possível salvar neste lugar.");
            }
        }));
        pilha.Add(Ui.BotaoSecundario("Fechar", (_, _) => host.ShowSheet(null)));
        host.ShowSheet(pilha);
    }

    private static string? Vazio(string? s) => string.IsNullOrEmpty(s) ? null : s;
}
