using PDFStudio.Core;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Pages;

/// <summary>Configurações: tema do app, fontes e informações do app (versão e licenças).</summary>
public partial class ConfiguracoesPage : ContentPage
{
    public ConfiguracoesPage()
    {
        InitializeComponent();
        LinhaVersao.Legenda = $"Versão {AppInfo.Current.VersionString}";
        MarcarTema();
        CampoAutor.Text = Preferences.Default.Get(Comentar.SessaoComentario.ChaveAutor, "");
    }

    private void OnAutorPronto(object? sender, EventArgs e) =>
        Preferences.Default.Set(Comentar.SessaoComentario.ChaveAutor, (CampoAutor.Text ?? "").Trim());

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        MarcarTema();
        try
        {
            int familias = await Task.Run(() => SystemFonts.Installed().Count);
            LinhaFontes.Legenda = familias == 1 ? "1 família disponível" : $"{familias} famílias disponíveis";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            LinhaFontes.Legenda = "Toque para ver as fontes";
        }
    }

    // ---------------------------------------------------------------- tema

    private void OnTemaAuto(object? sender, TappedEventArgs e) => EscolherTema(Tema.Automatico);
    private void OnTemaClaro(object? sender, TappedEventArgs e) => EscolherTema(Tema.Claro);
    private void OnTemaEscuro(object? sender, TappedEventArgs e) => EscolherTema(Tema.Escuro);

    private void EscolherTema(string tema)
    {
        Tema.Definir(tema);
        MarcarTema();
    }

    /// <summary>Destaca a opção de tema em uso (fundo de ação suave e texto de ação) e deixa as outras neutras.</summary>
    private void MarcarTema()
    {
        string atual = Tema.Atual;
        (Border Caixa, Label Texto, string Valor, string Nome)[] opcoes =
        [
            (TemaAuto, TemaAutoTexto, Tema.Automatico, "automático"),
            (TemaClaro, TemaClaroTexto, Tema.Claro, "claro"),
            (TemaEscuro, TemaEscuroTexto, Tema.Escuro, "escuro"),
        ];
        foreach (var (caixa, texto, valor, nome) in opcoes)
        {
            bool marcado = valor == atual;
            TemaCor.Aplicar(caixa, Border.BackgroundColorProperty, marcado ? "AcaoSuave" : "SuperficieElevada");
            TemaCor.Aplicar(texto, Label.TextColorProperty, marcado ? "Acao" : "Texto");
            texto.FontAttributes = marcado ? FontAttributes.Bold : FontAttributes.None;
            SemanticProperties.SetDescription(caixa, marcado ? $"Tema {nome}, selecionado" : $"Tema {nome}");
        }
    }

    // ---------------------------------------------------------------- navegação

    private async void OnFontes(object? sender, EventArgs e) => await Navigation.PushAsync(new FontesPage());

    private async void OnLicencas(object? sender, EventArgs e) => await Navigation.PushAsync(new LicencasPage());

    private async void OnVoltar(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
