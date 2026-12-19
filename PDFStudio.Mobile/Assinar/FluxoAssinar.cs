using Microsoft.Maui.Graphics;
using PDFStudio.Core;
using PDFStudio.Mobile.Comentar;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>
/// Assinatura digital (M9). O resultado é um <b>arquivo novo</b>: assinar não entra no desfazer/refazer, porque qualquer alteração
/// feita depois (por qualquer ferramenta) reescreve o arquivo e invalidaria a assinatura sem ninguém perceber. O que está aberto
/// (inclusive alterações ainda não salvas) é assinado e o documento aberto continua como estava; a pessoa salva o assinado
/// onde quiser ou o abre.
/// </summary>
internal sealed class FluxoAssinar
{
    private enum Aparencia { Invisivel, NaPagina, EmCampo }

    private readonly IViewerHost _host;
    private string? _pfx;
    private CertificateSummary? _cert;
    private Aparencia _aparencia = Aparencia.Invisivel;
    private List<SignatureField> _campos = [];
    private string? _campo;
    private EscolhaNaPagina? _area;
    private bool _ocupado;

    private readonly VerticalStackLayout _raiz = new() { Spacing = 8 };
    private readonly ContentView _certificado = new();
    private readonly ContentView _resumo = new();
    private readonly ContentView _opcoesAparencia = new();
    private readonly Entry _senha = Ui.Campo("Senha do certificado", "Senha do certificado", senha: true);
    private readonly Entry _motivo = Ui.Campo("Motivo (opcional)", "Motivo (opcional)", teclado: Keyboard.Text);
    private readonly Entry _local = Ui.Campo("Local (opcional)", "Local (opcional)", teclado: Keyboard.Text);
    private readonly Label _erro = Ui.Erro();
    private readonly Button _assinar;

    private FluxoAssinar(IViewerHost host)
    {
        _host = host;
        _pfx = Certificados.Ultimo;
        _assinar = Ui.BotaoPrimario("Assinar", async (_, _) => await AssinarAsync());
        _senha.TextChanged += (_, _) => { _cert = null; _resumo.Content = null; _erro.IsVisible = false; };
    }

    public static async Task AbrirAsync(IViewerHost host)
    {
        var fluxo = new FluxoAssinar(host);
        try
        {
            fluxo._campos = await Task.Run(() => PdfSignatureFields.List(host.CurrentFile).Where(f => !f.Signed).ToList());
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        if (fluxo._campos.Count > 0)
        {
            fluxo._aparencia = Aparencia.EmCampo;
            fluxo._campo = fluxo._campos[0].Name;
        }
        bool jaAssinado = false;
        try { jaAssinado = await Task.Run(() => PdfSigning.HasSignatures(host.CurrentFile)); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        fluxo.Montar(jaAssinado);
        fluxo.Mostrar();
    }

    // ------------------------------------------------------------------ a folha

    private void Mostrar() => _host.ShowSheet(_raiz, null);

    private void Montar(bool jaAssinado)
    {
        _raiz.Add(Ui.Puxador());
        _raiz.Add(Ui.Titulo("Assinar com certificado"));
        _raiz.Add(Ui.Legenda(_host.HasChanges
            ? "O que você alterou e ainda não salvou entra no arquivo assinado. O documento aberto continua como está; a assinatura vai para um arquivo novo."
            : "A assinatura vai para um arquivo novo; o documento aberto continua como está."));
        if (jaAssinado)
            _raiz.Add(Ui.Aviso("Este PDF já tem assinatura. A nova vai no fim do arquivo e as anteriores continuam valendo, desde que o documento não tenha sido alterado."));

        _raiz.Add(Ui.Rotulo("Certificado"));
        _raiz.Add(_certificado);
        _raiz.Add(_senha);
        _raiz.Add(_resumo);

        _raiz.Add(Ui.Rotulo("Aparência"));
        _raiz.Add(_opcoesAparencia);

        _raiz.Add(Ui.Rotulo("Detalhes"));
        _raiz.Add(_motivo);
        _raiz.Add(_local);
        _raiz.Add(_erro);
        _raiz.Add(Ui.Botoes(Ui.BotaoSecundario("Cancelar", (_, _) => _host.ShowSheet(null)), _assinar));

        AtualizarCertificado();
        AtualizarAparencia();
    }

    private void AtualizarCertificado()
    {
        var pilha = new VerticalStackLayout { Spacing = 0 };
        if (_pfx is null)
        {
            pilha.Add(Ui.Linha("assinar", "Escolher o certificado", "Arquivo .pfx ou .p12 do aparelho", EscolherCertificadoAsync));
        }
        else
        {
            pilha.Add(Ui.Linha("escudo", Path.GetFileName(_pfx), "Toque para escolher outro arquivo", EscolherCertificadoAsync));
        }
        pilha.Add(Ui.Linha("certificado", "Criar meu certificado", "Gera um certificado próprio para assinar", CriarAsync));
        if (_pfx is not null)
            pilha.Add(Ui.Linha("lixo", "Esquecer este certificado", "Apaga a cópia guardada no app", () =>
            {
                Certificados.Esquecer();
                _pfx = null;
                _cert = null;
                _resumo.Content = null;
                _senha.Text = "";
                AtualizarCertificado();
                return Task.CompletedTask;
            }, perigo: true, seta: false));
        _certificado.Content = pilha;
        _senha.IsVisible = _pfx is not null;
    }

    private async Task EscolherCertificadoAsync()
    {
        string? novo;
        try
        {
            _host.ShowSheet(null);
            novo = await Certificados.EscolherAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _host.ShowMessage("Não foi possível ler esse arquivo.");
            novo = null;
        }
        if (novo is not null)
        {
            _pfx = novo;
            _cert = null;
            _resumo.Content = null;
            _senha.Text = "";
            AtualizarCertificado();
        }
        Mostrar();
        if (novo is not null) _senha.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), () => _senha.Focus());
    }

    private async Task CriarAsync()
    {
        string sugestao = "";
        try { sugestao = Preferences.Default.Get(SessaoComentario.ChaveAutor, ""); } catch (Exception) { }
        var feito = await CriarCertificado.AbrirAsync(_host, sugestao);
        if (feito is { } f)
        {
            _pfx = f.Pfx;
            _senha.Text = f.Senha;
            _cert = null;
            AtualizarCertificado();
            await ConferirAsync();
        }
        Mostrar();
    }

    private void AtualizarAparencia()
    {
        var pilha = new VerticalStackLayout { Spacing = 0 };
        pilha.Add(Ui.Opcao("Invisível", "Só nos dados do arquivo: os leitores de PDF mostram quem assinou, mas nada aparece na página.",
            _aparencia == Aparencia.Invisivel, () => { _aparencia = Aparencia.Invisivel; AtualizarAparencia(); }));
        pilha.Add(Ui.Opcao("Visível na página", "Um carimbo com o nome e a data no lugar que você marcar.",
            _aparencia == Aparencia.NaPagina, () => { _aparencia = Aparencia.NaPagina; AtualizarAparencia(); }));
        if (_aparencia == Aparencia.NaPagina)
        {
            string legenda = _area is { } a
                ? $"Página {a.Pagina + 1}, {a.Area.Width / 72 * 2.54:0.#} × {a.Area.Height / 72 * 2.54:0.#} cm. Toque para marcar de novo."
                : "Toque e arraste o dedo sobre a página.";
            var linha = Ui.Linha("campo", _area is null ? "Marcar onde assinar" : "Local marcado", legenda, MarcarAreaAsync);
            linha.Margin = new Thickness(36, 0, 0, 0);
            pilha.Add(linha);
        }
        foreach (var campo in _campos)
        {
            string nome = campo.Name;
            pilha.Add(Ui.Opcao($"No campo \"{nome}\"", $"Campo de assinatura vazio da página {campo.Page + 1}.",
                _aparencia == Aparencia.EmCampo && _campo == nome, () => { _aparencia = Aparencia.EmCampo; _campo = nome; AtualizarAparencia(); }));
        }
        _opcoesAparencia.Content = pilha;
    }

    private async Task MarcarAreaAsync()
    {
        _host.ShowSheet(null);
        EscolhaNaPagina? e = await _host.Comentarios.EscolherAreaAsync("Arraste para marcar onde a assinatura vai ficar.");
        if (e is { } r) _area = r;
        AtualizarAparencia();
        Mostrar();
    }

    // ------------------------------------------------------------------ conferir e assinar

    private async Task<bool> ConferirAsync()
    {
        if (_pfx is null) return false;
        string pfx = _pfx, senha = _senha.Text ?? "";
        try
        {
            _cert = await Task.Run(() => PdfSigning.InspectCertificate(pfx, senha));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _cert = null;
            _resumo.Content = null;
            Falhar(ex is InvalidOperationException ? ex.Message : "Não foi possível abrir o certificado. Confira se o arquivo é um .pfx ou .p12 e se a senha está certa.");
            return false;
        }
        var linhas = new VerticalStackLayout { Spacing = 2 };
        linhas.Add(Ui.Corpo(_cert.Name));
        linhas.Add(Ui.Legenda($"Emitido por: {_cert.Issuer}"));
        linhas.Add(Ui.Legenda($"Válido de {_cert.NotBefore:dd/MM/yyyy} até {_cert.NotAfter:dd/MM/yyyy}"));
        if (!_cert.HasPrivateKey)
            linhas.Add(Ui.Aviso("Este arquivo não contém a chave privada e não pode ser usado para assinar."));
        else if (!_cert.IsValidNow)
            linhas.Add(Ui.Aviso("O certificado está fora do prazo de validade; a assinatura será considerada inválida pelos leitores de PDF."));
        var caixa = new Border { Padding = new Thickness(12, 10), StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, Content = linhas };
        TemaCor.Aplicar(caixa, Border.BackgroundColorProperty, "SuperficieElevada");
        _resumo.Content = caixa;
        return _cert.HasPrivateKey;
    }

    private void Falhar(string texto)
    {
        _erro.Text = texto;
        _erro.IsVisible = true;
    }

    private async Task AssinarAsync()
    {
        if (_ocupado) return;
        _erro.IsVisible = false;
        if (_pfx is null) { Falhar("Escolha o certificado (ou crie o seu)."); return; }
        if (_aparencia == Aparencia.NaPagina && _area is null) { Falhar("Marque na página onde a assinatura vai ficar."); return; }
        if (_aparencia == Aparencia.EmCampo && _campo is null) { Falhar("Escolha o campo de assinatura."); return; }

        _ocupado = true;
        _assinar.IsEnabled = false;
        _assinar.Text = "Assinando…";
        try
        {
            if (_cert is null && !await ConferirAsync()) return;
            if (_cert is { HasPrivateKey: false }) return;

            string pfx = _pfx, senha = _senha.Text ?? "";
            string entrada = _host.CurrentFile;
            string pasta = Resultados.NovaPastaDeTrabalho();
            string baseNome = Path.GetFileNameWithoutExtension(_host.DisplayName);
            string nomeSaida = Resultados.NomeSeguro(baseNome + "-assinado.pdf");
            string saida = Path.Combine(pasta, nomeSaida);
            var aparencia = _aparencia;
            string? campo = _aparencia == Aparencia.EmCampo ? _campo : null;
            var area = _area;
            string? motivo = Vazio(_motivo.Text), local = Vazio(_local.Text);
            SizeF tamanho = area is { } ar && ar.Pagina < _host.PageCount ? _host.PageSize(ar.Pagina) : default;

            CertificateSummary assinou;
            try
            {
                assinou = await Task.Run(async () =>
                {
                    string origem = entrada;
                    int pagina = 1;
                    if (aparencia == Aparencia.NaPagina && area is { } e)
                    {
                        // O Core assina dentro de um campo: cria um campo vazio na área marcada e assina nele (o campo some, a assinatura fica no lugar).
                        var r = Ajustar(e.Area, tamanho);
                        string temp = Path.Combine(pasta, "campo.pdf");
                        campo = PdfSignatureFields.SuggestName(origem);
                        PdfSignatureFields.Add(origem, e.Pagina, r.X, r.Y, r.Width, r.Height, campo, temp);
                        origem = temp;
                        pagina = e.Pagina + 1;
                    }
                    return await PdfSigning.SignAsync(new SignatureRequest
                    {
                        InputPath = origem,
                        OutputPath = saida,
                        PfxPath = pfx,
                        PfxPassword = senha,
                        Visible = aparencia != Aparencia.Invisivel,
                        PageNumber = pagina,
                        FieldName = campo,
                        Reason = motivo,
                        Location = local,
                    });
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                Falhar(Traduzir(ex));
                return;
            }

            // Confere o que acabou de ser gravado (também prova que o arquivo abre).
            string resumoConferencia = "";
            try
            {
                resumoConferencia = await Task.Run(() =>
                {
                    var assinaturas = DocumentPropertiesService.Read(saida).Signatures;
                    var ultima = assinaturas.LastOrDefault(s => s.Signer == assinou.Name) ?? assinaturas.LastOrDefault();
                    return ultima is null ? "" : SignatureReview.Evaluate(ultima, trustedByUser: false).Headline;
                });
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }

            MostrarResultado(saida, nomeSaida, assinou, resumoConferencia, aparencia, campo);
        }
        finally
        {
            _ocupado = false;
            _assinar.IsEnabled = true;
            _assinar.Text = "Assinar";
        }
    }

    /// <summary>Carimbo pequeno demais não cabe o texto: cresce até o mínimo e fica dentro da página.</summary>
    private static RectF Ajustar(RectF area, SizeF pagina)
    {
        float w = Math.Max(area.Width, 150), h = Math.Max(area.Height, 48);
        if (pagina.Width > 0) w = Math.Min(w, pagina.Width);
        if (pagina.Height > 0) h = Math.Min(h, pagina.Height);
        float x = Math.Max(0, pagina.Width > 0 ? Math.Min(area.X, pagina.Width - w) : area.X);
        float y = Math.Max(0, pagina.Height > 0 ? Math.Min(area.Y, pagina.Height - h) : area.Y);
        return new RectF(x, y, w, h);
    }

    private static string Traduzir(Exception ex)
    {
        string m = ex.Message;
        if (m.Contains("owner password", StringComparison.OrdinalIgnoreCase) || m.Contains("protegido por senha", StringComparison.OrdinalIgnoreCase))
            return "Este PDF tem proteção contra alterações e não pode ser assinado aqui. Tire a proteção antes (Assinar, Senha).";
        if (ex is ArgumentException or InvalidOperationException) return m;
        if (ex is System.Net.Http.HttpRequestException) return "Não foi possível contatar o servidor de carimbo de tempo.";
        return "Não foi possível assinar. O documento aberto não foi alterado.";
    }

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // ------------------------------------------------------------------ depois de assinar

    private void MostrarResultado(string arquivo, string nome, CertificateSummary cert, string conferencia, Aparencia aparencia, string? campo)
    {
        var pilha = new VerticalStackLayout { Spacing = 10 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Documento assinado"));
        string onde = aparencia switch
        {
            Aparencia.Invisivel => "assinatura invisível",
            Aparencia.NaPagina => "assinatura visível na página",
            _ => $"no campo \"{campo}\"",
        };
        pilha.Add(Ui.Corpo($"Assinado por {cert.Name} ({onde})."));
        if (conferencia.Length > 0) pilha.Add(Ui.Legenda($"Conferência: {conferencia} Como o certificado é próprio, os leitores mostram a identidade como desconhecida até quem recebe confiar nele."));
        pilha.Add(Ui.Legenda($"É um arquivo novo: {nome}. O documento que está aberto não mudou. Se você alterar o arquivo assinado depois, a assinatura deixa de valer."));
        if (PdfPasswords.IsEncrypted(_host.OriginalPath))
            pilha.Add(Ui.Aviso("O arquivo assinado sai sem senha de abertura (mexer nele de novo para protegê-lo invalidaria a assinatura)."));
        pilha.Add(Ui.BotaoPrimario("Abrir o documento assinado", async (_, _) => await Ui.AbrirNovoAsync(_host, arquivo, nome)));
        pilha.Add(Ui.BotaoSecundario("Salvar no aparelho", async (_, _) =>
        {
            try
            {
                string? salvo = await Resultados.SalvarComoAsync(arquivo, nome, "application/pdf");
                if (salvo is not null) _host.ShowMessage($"Salvo em {salvo}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                _host.ShowMessage("Não foi possível salvar neste lugar.");
            }
        }));
        pilha.Add(Ui.BotaoSecundario("Fechar", (_, _) => _host.ShowSheet(null)));
        _host.ShowSheet(pilha, null);
    }
}
