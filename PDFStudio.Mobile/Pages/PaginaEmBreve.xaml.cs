namespace PDFStudio.Mobile.Pages;

/// <summary>Tela que ainda não existe: título e o aviso honesto "Chega numa próxima versão." (sem botões falsos).</summary>
public partial class PaginaEmBreve : ContentPage
{
    public PaginaEmBreve(string titulo, bool comVoltar = false)
    {
        InitializeComponent();
        Title = titulo;
        TituloLabel.Text = titulo;
        BotaoVoltar.IsVisible = comVoltar;
        if (!comVoltar) TituloLabel.Margin = new Thickness(12, 0, 0, 0);
    }

    private async void OnVoltar(object? sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}

public sealed class ArquivosPage() : PaginaEmBreve("Arquivos");
public sealed class FerramentasPage() : PaginaEmBreve("Ferramentas");
public sealed class ConfiguracoesPage() : PaginaEmBreve("Configurações", comVoltar: true);
