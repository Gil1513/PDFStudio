using Microsoft.Maui.Controls.Shapes;
using PDFStudio.Core;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Assinar;

/// <summary>"Assinaturas" (⋮): quem assinou, quando, se a assinatura vale e se o documento mudou depois — os mesmos textos da tela do PC (<see cref="SignatureReview"/>).</summary>
internal static class ListaAssinaturas
{
    public static async Task AbrirAsync(IViewerHost host)
    {
        IReadOnlyList<SignatureDetails> assinaturas;
        try
        {
            assinaturas = await Task.Run(() => DocumentPropertiesService.Read(host.CurrentFile).Signatures);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Ui.Mensagem(host, "Não foi possível ler as assinaturas", "O arquivo não pôde ser lido.");
            return;
        }
        var relatorios = await AvaliarAsync(assinaturas);
        MostrarLista(host, assinaturas, relatorios);
    }

    /// <summary>A conferência monta a cadeia do certificado, o que no Android é lento: nunca na thread da tela (deu "o app não está respondendo").</summary>
    private static Task<Dictionary<SignatureDetails, SignatureReport>> AvaliarAsync(IReadOnlyList<SignatureDetails> assinaturas) => Task.Run(() =>
    {
        var r = new Dictionary<SignatureDetails, SignatureReport>();
        foreach (var s in assinaturas)
            r[s] = SignatureReview.Evaluate(s, Certificados.Confiavel(s.Certificate?.Sha256));
        return r;
    });

    private static void MostrarLista(IViewerHost host, IReadOnlyList<SignatureDetails> assinaturas, Dictionary<SignatureDetails, SignatureReport> relatorios)
    {
        var pilha = new VerticalStackLayout { Spacing = 6 };
        pilha.Add(Ui.Puxador());
        pilha.Add(Ui.Titulo("Assinaturas"));
        if (assinaturas.Count == 0)
        {
            pilha.Add(Ui.Corpo("Este PDF não tem assinaturas digitais."));
            pilha.Add(Ui.BotaoPrimario("Assinar com certificado", async (_, _) => await FluxoAssinar.AbrirAsync(host)));
        }
        else
        {
            if (host.HasChanges)
                pilha.Add(Ui.Aviso("Você alterou este documento e ainda não salvou. Alterar um PDF assinado tira a validade da assinatura de quem assinou antes; o documento assinado de origem continua intacto no original."));
            else
                pilha.Add(Ui.Aviso("Este PDF está assinado. Ao editar, a assinatura atual sai. Depois você pode assinar de novo.", "info"));
            foreach (var s in assinaturas)
            {
                var sig = s;
                var relatorio = relatorios[sig];
                pilha.Add(Cartao(sig, relatorio, () => { MostrarDetalhe(host, assinaturas, relatorios, sig); return Task.CompletedTask; }));
            }
        }
        pilha.Add(Ui.BotaoSecundario("Fechar", (_, _) => host.ShowSheet(null)));
        host.ShowSheet(pilha);
    }

    private static (string Texto, string Cor) Selo(SignatureStatus s) => s switch
    {
        SignatureStatus.Valid or SignatureStatus.ValidWithChanges => ("Válida", "#2E7D32"),
        SignatureStatus.Invalid => ("Inválida", "#C62828"),
        _ => ("Desconhecida", "#B45309"),
    };

    private static View Cartao(SignatureDetails sig, SignatureReport relatorio, Func<Task> aoTocar)
    {
        var (selo, cor) = Selo(relatorio.Status);
        var etiqueta = new Border
        {
            Padding = new Thickness(10, 4), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 12 }, BackgroundColor = Color.FromArgb(cor),
            VerticalOptions = LayoutOptions.Center,
            Content = new Label { Text = selo, FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = Colors.White },
        };
        var titulo = new Label { Text = sig.Signer ?? "(desconhecido)", FontSize = 16, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.TailTruncation };
        TemaCor.Aplicar(titulo, Label.TextColorProperty, "Texto");
        string quando = sig.SignedAt is { } d ? $"Assinado em {d:dd/MM/yyyy HH:mm}" : "Data não informada";
        string onde = sig.PageNumber is { } p ? $"Página {p}" : "Invisível";
        var textos = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center, Children = { titulo, Ui.Legenda($"{quando} · {onde}") } };
        var ic = new Controls.Icone { Nome = "escudo", VerticalOptions = LayoutOptions.Center };
        TemaCor.Aplicar(ic, Controls.Icone.CorProperty, "Texto");
        var grade = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 12, MinimumHeightRequest = 64, Padding = new Thickness(0, 6), BackgroundColor = Colors.Transparent,
        };
        grade.Add(ic);
        grade.Add(textos, 1);
        grade.Add(etiqueta, 2);
        SemanticProperties.SetDescription(grade, $"Assinado por {sig.Signer ?? "desconhecido"}. {quando}. Assinatura {selo.ToLowerInvariant()}.");
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await aoTocar();
        grade.GestureRecognizers.Add(toque);
        return grade;
    }

    private static void MostrarDetalhe(IViewerHost host, IReadOnlyList<SignatureDetails> todas, Dictionary<SignatureDetails, SignatureReport> relatorios, SignatureDetails sig)
    {
        var cert = sig.Certificate;
        bool confia = Certificados.Confiavel(cert?.Sha256);
        var relatorio = relatorios[sig];
        var (selo, cor) = Selo(relatorio.Status);

        var pilha = new VerticalStackLayout { Spacing = 6 };
        pilha.Add(Ui.Puxador());
        var titulo = Ui.Titulo(relatorio.Headline);
        titulo.TextColor = Color.FromArgb(cor);
        pilha.Add(titulo);
        pilha.Add(Ui.Legenda(sig.PageNumber is { } n ? $"Campo \"{sig.FieldName}\", na página {n}" : $"Campo \"{sig.FieldName}\" (assinatura invisível)"));
        foreach (string linha in relatorio.Summary) pilha.Add(Ui.Corpo(linha));

        pilha.Add(Ui.Rotulo("Assinatura"));
        pilha.Add(Par("Assinado por", sig.Signer ?? cert?.Name ?? "(desconhecido)"));
        pilha.Add(Par("Motivo", sig.Reason ?? "Não informado"));
        pilha.Add(Par("Data", sig.SignedAt is { } at ? at.ToString("dd/MM/yyyy HH:mm:ss") : "Não informada"));
        pilha.Add(Par("Local", sig.Location ?? "Não informado"));

        if (cert is not null)
        {
            pilha.Add(Ui.Rotulo("Certificado"));
            pilha.Add(Par("Nome", cert.Name));
            if (cert.Email is { } e) pilha.Add(Par("E-mail", e));
            if (cert.Organization is { } o) pilha.Add(Par("Organização", o));
            pilha.Add(Par("Emitido por", cert.IsSelfSigned ? $"{cert.IssuerName} (autoassinado: a própria pessoa)" : cert.IssuerName));
            pilha.Add(Par("Válido", $"de {cert.NotBefore:dd/MM/yyyy HH:mm} até {cert.NotAfter:dd/MM/yyyy HH:mm}"));
            pilha.Add(Par("Confiança", cert.IsTrustedBySystem ? "Autoridade certificadora confiável do aparelho" : confia ? "Marcado como confiável por você" : "Não confiável (ainda)"));
            pilha.Add(Par("SHA-256", Agrupar(cert.Sha256)));
            if (!cert.IsTrustedBySystem)
            {
                pilha.Add(Ui.Legenda("\"Confiar\" vale só neste aparelho, dentro do PDF Studio. Só confie se você conhece quem assinou."));
                pilha.Add(Ui.BotaoSecundario(confia ? "Deixar de confiar" : "Confiar neste certificado", async (_, _) =>
                {
                    Certificados.DefinirConfianca(cert.Sha256, !confia);
                    var novos = await AvaliarAsync(todas);
                    MostrarDetalhe(host, todas, novos, sig);
                }));
            }
        }
        pilha.Add(Ui.BotaoSecundario("Voltar à lista", (_, _) => MostrarLista(host, todas, relatorios)));
        host.ShowSheet(pilha);
    }

    private static View Par(string rotulo, string valor)
    {
        var l = new Label { Text = rotulo, FontSize = 13 };
        TemaCor.Aplicar(l, Label.TextColorProperty, "TextoSuave");
        var v = new Label { Text = valor, FontSize = 15, LineBreakMode = LineBreakMode.WordWrap };
        TemaCor.Aplicar(v, Label.TextColorProperty, "Texto");
        return new VerticalStackLayout { Spacing = 0, Children = { l, v } };
    }

    private static string Agrupar(string hex) => string.Join(' ', Enumerable.Range(0, hex.Length / 2).Select(i => hex.Substring(i * 2, 2)));

}
