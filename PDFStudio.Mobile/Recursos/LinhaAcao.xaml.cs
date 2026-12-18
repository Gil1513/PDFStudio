namespace PDFStudio.Mobile.Recursos;

/// <summary>Uma linha de lista (ícone, texto, legenda e seta), no estilo das telas Ferramentas e Configurações. Toque = <see cref="Tocada"/>.</summary>
public partial class LinhaAcao : ContentView
{
    public static readonly BindableProperty IconeProperty = BindableProperty.Create(nameof(Icone), typeof(string), typeof(LinhaAcao), "",
        propertyChanged: (b, _, v) => ((LinhaAcao)b).AoMudarIcone((string)v));
    public static readonly BindableProperty TextoProperty = BindableProperty.Create(nameof(Texto), typeof(string), typeof(LinhaAcao), "",
        propertyChanged: (b, _, v) => ((LinhaAcao)b).TextoLabel.Text = (string)v);
    public static readonly BindableProperty LegendaProperty = BindableProperty.Create(nameof(Legenda), typeof(string), typeof(LinhaAcao), "",
        propertyChanged: (b, _, v) => ((LinhaAcao)b).AoMudarLegenda((string)v));
    public static readonly BindableProperty ValorProperty = BindableProperty.Create(nameof(Valor), typeof(string), typeof(LinhaAcao), "",
        propertyChanged: (b, _, v) => ((LinhaAcao)b).AoMudarValor((string)v));
    public static readonly BindableProperty ComSetaProperty = BindableProperty.Create(nameof(ComSeta), typeof(bool), typeof(LinhaAcao), false,
        propertyChanged: (b, _, v) => ((LinhaAcao)b).Seta.IsVisible = (bool)v);

    public string Icone { get => (string)GetValue(IconeProperty); set => SetValue(IconeProperty, value); }
    public string Texto { get => (string)GetValue(TextoProperty); set => SetValue(TextoProperty, value); }
    public string Legenda { get => (string)GetValue(LegendaProperty); set => SetValue(LegendaProperty, value); }
    /// <summary>Texto curto à direita (no lugar da seta), ex.: "34 MB".</summary>
    public string Valor { get => (string)GetValue(ValorProperty); set => SetValue(ValorProperty, value); }
    public bool ComSeta { get => (bool)GetValue(ComSetaProperty); set => SetValue(ComSetaProperty, value); }

    public event EventHandler? Tocada;

    public LinhaAcao()
    {
        InitializeComponent();
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => Tocada?.Invoke(this, EventArgs.Empty);
        GestureRecognizers.Add(toque);
        AoMudarIcone("");
        SemanticProperties.SetDescription(this, null);
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName is nameof(Texto) or nameof(Legenda))
            SemanticProperties.SetDescription(this, string.IsNullOrEmpty(Legenda) ? Texto : $"{Texto}. {Legenda}");
    }

    private void AoMudarIcone(string nome)
    {
        IconeEsquerda.Nome = nome;
        IconeEsquerda.IsVisible = nome.Length > 0;
    }

    private void AoMudarLegenda(string texto)
    {
        LegendaLabel.Text = texto;
        LegendaLabel.IsVisible = texto.Length > 0;
    }

    private void AoMudarValor(string texto)
    {
        ValorLabel.Text = texto;
        ValorLabel.IsVisible = texto.Length > 0;
    }
}
