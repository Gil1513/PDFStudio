using PDFStudio.Core;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>"Criar meu certificado": formulário numa folha; gera um .pfx autoassinado com <see cref="CertificateMaker"/>, guarda no app e oferece uma cópia fora dele.</summary>
internal static class CriarCertificado
{
    private static readonly int[] Validades = [1, 3, 5, 10];

    /// <summary>Devolve o .pfx criado (cópia guardada no app) e a senha digitada, ou null se a pessoa cancelou.</summary>
    public static async Task<(string Pfx, string Senha)?> AbrirAsync(IViewerHost host, string nomeSugerido)
    {
        var tcs = new TaskCompletionSource<(string, string)?>(TaskCreationOptions.RunContinuationsAsynchronously);
        int anos = 3;
        var nome = Ui.Campo("Nome de quem assina", "Seu nome, como vai aparecer na assinatura", nomeSugerido, teclado: Keyboard.Text);
        var email = Ui.Campo("E-mail (opcional)", "E-mail (opcional)", teclado: Keyboard.Email);
        var org = Ui.Campo("Organização (opcional)", "Organização (opcional)", teclado: Keyboard.Text);
        var senha = Ui.Campo("Senha do certificado", $"Senha (pelo menos {CertificateMaker.MinPasswordLength} caracteres)", senha: true);
        var repita = Ui.Campo("Repita a senha", "Repita a senha", senha: true);
        var erro = Ui.Erro();
        var anosLinha = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };

        void MontarAnos()
        {
            anosLinha.Clear();
            foreach (int a in Validades)
            {
                int ano = a;
                var o = Opcao($"{a} {(a == 1 ? "ano" : "anos")}", a == anos, () => { anos = ano; MontarAnos(); });
                o.Margin = new Thickness(0, 0, 8, 8);
                anosLinha.Add(o);
            }
        }
        MontarAnos();

        Button criar = null!;
        criar = Ui.BotaoPrimario("Criar", async (_, _) => await CriarAsync());
        var cancelar = Ui.BotaoSecundario("Cancelar", (_, _) => { tcs.TrySetResult(null); host.ShowSheet(null); });

        async Task CriarAsync()
        {
            erro.IsVisible = false;
            var id = new CertificateIdentity((nome.Text ?? "").Trim(), Vazio(email.Text), Vazio(org.Text));
            string s = senha.Text ?? "";
            string? problema = CertificateMaker.Problem(id, s, anos);
            if (problema is null && s != (repita.Text ?? "")) problema = "As duas senhas não são iguais.";
            if (problema is not null) { erro.Text = problema; erro.IsVisible = true; return; }

            criar.IsEnabled = false;
            criar.Text = "Criando…";
            string? pfxApp = null;
            try
            {
                string pasta = Resultados.NovaPastaDeTrabalho();
                string arquivo = Resultados.NomeSeguro(id.Name) + ".pfx";
                string temp = Path.Combine(pasta, arquivo);
                await Task.Run(() => CertificateMaker.CreatePfx(id, s, anos, temp));
                pfxApp = Certificados.Guardar(temp, arquivo);
                await MostrarCriadoAsync(host, temp, arquivo);
                tcs.TrySetResult((pfxApp, s));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                erro.Text = ex is ArgumentException ? ex.Message : "Não foi possível criar o certificado neste aparelho. Tente de novo.";
                erro.IsVisible = true;
                criar.IsEnabled = true;
                criar.Text = "Criar";
            }
        }

        var pilha = new VerticalStackLayout { Spacing = 8 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Criar meu certificado"));
        pilha.Add(Ui.Legenda("Certificado próprio (autoassinado): os leitores de PDF mostram o seu nome, mas a identidade aparece como \"desconhecida\" até quem recebe confiar nele. Não substitui um certificado ICP-Brasil quando a lei exige um."));
        pilha.Add(nome);
        pilha.Add(email);
        pilha.Add(org);
        pilha.Add(Ui.Rotulo("Validade"));
        pilha.Add(anosLinha);
        pilha.Add(senha);
        pilha.Add(repita);
        pilha.Add(Ui.Legenda("A senha protege o arquivo do certificado: guarde-a, sem ela o certificado não pode ser usado. O PDF Studio não guarda a senha."));
        pilha.Add(erro);
        pilha.Add(Ui.Botoes(cancelar, criar));
        host.ShowSheet(pilha, () => tcs.TrySetResult(null));
        return await tcs.Task;
    }

    /// <summary>"Certificado criado": o que fazer para não perdê-lo. Fecha quando a pessoa toca em "Usar para assinar".</summary>
    private static Task MostrarCriadoAsync(IViewerHost host, string temp, string nomeArquivo)
    {
        var fim = new TaskCompletionSource();
        var pilha = new VerticalStackLayout { Spacing = 10 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Certificado criado"));
        pilha.Add(Ui.Corpo("O certificado ficou guardado no PDF Studio e já está escolhido para assinar."));
        pilha.Add(Ui.Aviso("Salve também uma cópia do arquivo fora do app (por exemplo na pasta Documentos). Se o app for desinstalado, o certificado se perde. " +
                           "E guarde a senha: não há como recuperá-la.", "alerta"));
        pilha.Add(Ui.BotaoSecundario("Salvar uma cópia do arquivo .pfx", async (_, _) =>
        {
            try
            {
                string? nome = await Resultados.SalvarComoAsync(temp, nomeArquivo, "application/x-pkcs12");
                if (nome is not null) host.ShowMessage($"Salvo em {nome}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                host.ShowMessage("Não foi possível salvar neste lugar.");
            }
        }));
        pilha.Add(Ui.BotaoPrimario("Usar para assinar", (_, _) => { fim.TrySetResult(); host.ShowSheet(null); }));
        host.ShowSheet(pilha, () => fim.TrySetResult());
        return fim.Task;
    }

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static View Opcao(string texto, bool escolhida, Action aoTocar)
    {
        var rotulo = new Label { Text = texto, FontSize = 14, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
        Recursos.TemaCor.Aplicar(rotulo, Label.TextColorProperty, escolhida ? "Acao" : "Texto");
        var caixa = new Border { HeightRequest = 48, MinimumWidthRequest = 48, Padding = new Thickness(14, 0), StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 }, Content = rotulo };
        Recursos.TemaCor.Aplicar(caixa, Border.BackgroundColorProperty, escolhida ? "AcaoSuave" : "SuperficieElevada");
        SemanticProperties.SetDescription(caixa, escolhida ? $"{texto}, escolhida" : texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => aoTocar();
        caixa.GestureRecognizers.Add(toque);
        return caixa;
    }
}
