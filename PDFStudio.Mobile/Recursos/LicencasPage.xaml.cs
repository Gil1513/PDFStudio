namespace PDFStudio.Mobile.Recursos;

/// <summary>O que o PDF Studio usa de código e arte livres, com a licença de cada um.</summary>
public partial class LicencasPage : ContentPage
{
    private static readonly (string Nome, string Licenca, string Detalhe)[] Itens =
    [
        ("PDFsharp 6.2.4", "Licença MIT", "Cria e altera arquivos PDF. Copyright empira Software GmbH."),
        ("PdfPig 0.1.16", "Licença Apache 2.0", "Lê o texto e as posições das letras dos PDFs. Copyright dos autores do PdfPig."),
        ("Fontes Liberation (Sans, Serif e Mono)", "SIL Open Font License 1.1", "Usadas no lugar de Arial, Times New Roman e Courier New. Copyright Red Hat, Inc., com as fontes Arimo, Tinos e Cousine da Google."),
        ("Fonte Carlito", "SIL Open Font License 1.1", "Usada no lugar de Calibri. Copyright dos autores do projeto Carlito."),
        ("Fonte Caladea", "SIL Open Font License 1.1", "Usada no lugar de Cambria. Copyright dos autores do projeto Caladea."),
        ("Ícones Lucide", "Licença ISC", "Desenho dos ícones do app. Copyright dos colaboradores do Lucide."),
        ("Microsoft .NET MAUI e .NET", "Licença MIT", "Base do aplicativo. Copyright .NET Foundation e colaboradores."),
    ];

    public LicencasPage()
    {
        InitializeComponent();
        var linhas = new List<View>();
        foreach (var (nome, licenca, detalhe) in Itens)
        {
            var titulo = new Label { Text = nome, FontSize = 16, FontAttributes = FontAttributes.Bold };
            TemaCor.Aplicar(titulo, Label.TextColorProperty, "Texto");
            var tipo = new Label { Text = licenca, FontSize = 14 };
            TemaCor.Aplicar(tipo, Label.TextColorProperty, "Acao");
            var texto = new Label { Text = detalhe, FontSize = 13 };
            TemaCor.Aplicar(texto, Label.TextColorProperty, "TextoSuave");
            var linha = new VerticalStackLayout { Padding = new Thickness(16, 12), Spacing = 2, Children = { titulo, tipo, texto } };
            SemanticProperties.SetDescription(linha, $"{nome}. {licenca}. {detalhe}");
            linhas.Add(linha);
        }
        Conteudo.Add(Construtor.Grupo(linhas));
        var rodape = new Label { Text = "As fontes que você adiciona ou baixa têm a licença de quem as criou." , FontSize = 13, Margin = new Thickness(4, 8) };
        TemaCor.Aplicar(rodape, Label.TextColorProperty, "TextoSuave");
        Conteudo.Add(rodape);
    }

    private async void OnVoltar(object? sender, EventArgs e) => await Navigation.PopAsync();
}
