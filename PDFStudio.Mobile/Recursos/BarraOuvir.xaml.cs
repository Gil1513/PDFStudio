namespace PDFStudio.Mobile.Recursos;

/// <summary>A barra de controle da leitura em voz alta (fica no painel acima da barra de modos do visualizador).</summary>
public partial class BarraOuvir : ContentView
{
    public event EventHandler? Anterior, Proximo, TocarPausar, Parar;

    public BarraOuvir() => InitializeComponent();

    /// <summary>Atualiza o que a barra mostra: "Página 2 de 6", o começo do trecho e se está tocando.</summary>
    public void Mostrar(string pagina, string trecho, bool tocando)
    {
        PaginaLabel.Text = pagina;
        TrechoLabel.Text = trecho;
        Simbolo.Tipo = tocando ? TipoSimbolo.Pausar : TipoSimbolo.Tocar;
        SemanticProperties.SetDescription(Simbolo.Parent as BindableObject ?? this, tocando ? "Pausar" : "Continuar a ouvir");
    }

    private void OnAnterior(object? sender, TappedEventArgs e) => Anterior?.Invoke(this, EventArgs.Empty);
    private void OnProximo(object? sender, TappedEventArgs e) => Proximo?.Invoke(this, EventArgs.Empty);
    private void OnTocarPausar(object? sender, TappedEventArgs e) => TocarPausar?.Invoke(this, EventArgs.Empty);
    private void OnParar(object? sender, TappedEventArgs e) => Parar?.Invoke(this, EventArgs.Empty);
}
