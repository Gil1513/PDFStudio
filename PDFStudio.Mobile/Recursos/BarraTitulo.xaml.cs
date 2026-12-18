namespace PDFStudio.Mobile.Recursos;

/// <summary>Barra superior das telas de Configurações e das folhas do visualizador: voltar + título.</summary>
public partial class BarraTitulo : ContentView
{
    public static readonly BindableProperty TituloProperty = BindableProperty.Create(nameof(Titulo), typeof(string), typeof(BarraTitulo), "",
        propertyChanged: (b, _, v) => ((BarraTitulo)b).TituloLabel.Text = (string)v);
    public static readonly BindableProperty ComVoltarProperty = BindableProperty.Create(nameof(ComVoltar), typeof(bool), typeof(BarraTitulo), true,
        propertyChanged: (b, _, v) => ((BarraTitulo)b).BotaoVoltar.IsVisible = (bool)v);

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public bool ComVoltar { get => (bool)GetValue(ComVoltarProperty); set => SetValue(ComVoltarProperty, value); }

    public event EventHandler? Voltar;

    public BarraTitulo() => InitializeComponent();

    private void OnVoltar(object? sender, TappedEventArgs e) => Voltar?.Invoke(this, EventArgs.Empty);
}
