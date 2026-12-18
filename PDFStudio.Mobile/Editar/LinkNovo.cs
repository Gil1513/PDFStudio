using PDFStudio.Core;

namespace PDFStudio.Mobile.Editar;

// Link (PdfAnnotations.AddLink): escolher a área e o destino (endereço da web ou página do documento).
internal sealed partial class SessaoEditar
{
    public async Task AdicionarLinkAsync()
    {
        var e = await EscolherArea("Arraste para marcar a área do link.");
        if (e is not { } escolha) return;

        bool paraPagina = false;
        var endereco = Pecas.Campo("", "Endereço da web ou e-mail (ex.: site.com)", "Endereço da web", Keyboard.Url);
        var numero = Pecas.Campo("", $"Número da página (1 a {_host.PageCount})", "Página deste documento", Keyboard.Numeric);
        numero.IsVisible = false;
        var erro = Pecas.Erro();
        var tipo = PecasSeletor.Seletor<bool>([("Endereço da web", false), ("Página deste documento", true)], false, v =>
        {
            paraPagina = v; endereco.IsVisible = !v; numero.IsVisible = v; erro.IsVisible = false;
        });

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Pecas.Puxador());
        pilha.Add(Pecas.Titulo("Criar link"));
        pilha.Add(Pecas.Legenda("Para onde o link leva?"));
        pilha.Add(tipo);
        pilha.Add(endereco);
        pilha.Add(numero);
        pilha.Add(erro);
        pilha.Add(Pecas.DoisBotoes(Pecas.BotaoSecundario("Cancelar", Fechar), Pecas.BotaoPrimario("Criar link", async () =>
        {
            LinkTarget alvo;
            if (paraPagina)
            {
                if (!int.TryParse((numero.Text ?? "").Trim(), out int n) || n < 1 || n > _host.PageCount)
                { erro.Text = $"Digite um número de página de 1 a {_host.PageCount}."; erro.IsVisible = true; return; }
                alvo = LinkTarget.ToPage(n - 1);
            }
            else
            {
                string? url = PdfAnnotations.NormalizeUrl(endereco.Text);
                if (url is null) { erro.Text = "Endereço inválido. Use um site (https://…) ou um e-mail."; erro.IsVisible = true; return; }
                alvo = LinkTarget.ToUrl(url);
            }
            Fechar();
            var a = escolha.Area; int pag = escolha.Pagina;
            if (await Aplicar((i, o) => PdfAnnotations.AddLink(i, pag, a.X, a.Y, a.Width, a.Height, alvo, o), "Criar link"))
                _host.ShowMessage("Link criado. Tocar nele no modo Ler ainda não abre nada nesta versão.");
        })));
        _host.ShowSheet(pilha, null);
        endereco.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () => endereco.Focus());
    }
}
