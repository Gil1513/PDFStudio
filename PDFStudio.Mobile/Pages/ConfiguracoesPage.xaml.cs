using PDFStudio.Core;
using PDFStudio.Mobile.Recursos;
using PDFStudio.Mobile.Services.Atualizacao;

namespace PDFStudio.Mobile.Pages;

/// <summary>Configurações: tema do app, fontes e informações do app (versão e licenças).</summary>
[QueryProperty(nameof(Atualizar), "atualizar")]
public partial class ConfiguracoesPage : ContentPage
{
    private NovaVersao? _nova;
    private string? _apkBaixado;
    private CancellationTokenSource? _operacao;
    private bool _atualizarAoAparecer;

    /// <summary>"1" quando vem do aviso automático: já procura e, achando, começa o download.</summary>
    public string? Atualizar
    {
        set => _atualizarAoAparecer = value == "1";
    }

    public ConfiguracoesPage()
    {
        InitializeComponent();
        LinhaVersao.Legenda = $"Versão {AppInfo.Current.VersionString}";
        TextoVersaoInstalada.Text = $"Versão instalada: {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";
        ChaveAuto.IsToggled = Preferences.Default.Get(FonteDaAtualizacao.ChaveAutomatica, true);
        MarcarTema();
        CampoAutor.Text = Preferences.Default.Get(Comentar.SessaoComentario.ChaveAutor, "");
    }

    private void OnAutorPronto(object? sender, EventArgs e) =>
        Preferences.Default.Set(Comentar.SessaoComentario.ChaveAutor, (CampoAutor.Text ?? "").Trim());

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        MarcarTema();
        if (_atualizarAoAparecer)
        {
            _atualizarAoAparecer = false;
            _ = ProcurarAsync(baixarSeAchar: true);
        }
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

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _operacao?.Cancel();
    }

    // ---------------------------------------------------------------- atualização

    private void OnAutoAlterado(object? sender, ToggledEventArgs e) =>
        Preferences.Default.Set(FonteDaAtualizacao.ChaveAutomatica, e.Value);

    private async void OnProcurar(object? sender, EventArgs e) => await ProcurarAsync(baixarSeAchar: false);

    private void Estado(string? texto)
    {
        EstadoAtualizacao.Text = texto;
        EstadoAtualizacao.IsVisible = !string.IsNullOrEmpty(texto);
    }

    private async Task ProcurarAsync(bool baixarSeAchar)
    {
        if (_operacao is not null) return;
        if (!FonteDaAtualizacao.Configurada)
        {
            Estado("Atualizações ainda não configuradas.");
            return;
        }

        var operacao = _operacao = new CancellationTokenSource();
        BotaoProcurar.IsEnabled = false;
        CaixaNova.IsVisible = false;
        Estado("Procurando…");
        try
        {
            _nova = await Atualizador.ProcurarAsync(operacao.Token);
            _apkBaixado = null;
            if (_nova is null)
            {
                Estado("Você já tem a versão mais nova.");
                return;
            }
            Estado(null);
            TituloNova.Text = $"Versão {_nova.Versao} disponível";
            NotasNova.Text = _nova.Notas;
            NotasNova.IsVisible = _nova.Notas.Length > 0;
            BotaoBaixar.Text = "Baixar e instalar";
            CaixaNova.IsVisible = true;
        }
        catch (OperationCanceledException)
        {
            Estado(null);
            return;
        }
        catch (AtualizacaoException ex)
        {
            Estado(ex.Message);
            return;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Estado("Não foi possível procurar atualização agora. Tente de novo.");
            return;
        }
        finally
        {
            _operacao = null;
            operacao.Dispose();
            BotaoProcurar.IsEnabled = true;
        }
        if (baixarSeAchar) await BaixarEInstalarAsync();
    }

    private async void OnBaixar(object? sender, EventArgs e) => await BaixarEInstalarAsync();

    private async Task BaixarEInstalarAsync()
    {
        if (_nova is null || _operacao is not null) return;
        var operacao = _operacao = new CancellationTokenSource();
        BotaoProcurar.IsEnabled = false;
        CaixaNova.IsVisible = false;
        try
        {
            // Já baixado (voltou de permitir a instalação): só abre o instalador.
            if (_apkBaixado is null || !File.Exists(_apkBaixado))
            {
                CaixaProgresso.IsVisible = true;
                Barra.Progress = 0;
                TextoProgresso.Text = "Baixando… 0%";
                var progresso = new Progress<double>(p =>
                {
                    Barra.Progress = p;
                    TextoProgresso.Text = $"Baixando… {(int)(p * 100)}%";
                });
                _apkBaixado = await Atualizador.BaixarAsync(_nova, progresso, operacao.Token);
            }
            CaixaProgresso.IsVisible = false;

            if (await Atualizador.InstalarAsync(_apkBaixado))
            {
                Estado("O instalador do Android foi aberto. Confirme para instalar.");
                BotaoBaixar.Text = "Instalar";
            }
            else
            {
                Estado("Permita instalar apps do PDF Studio e toque de novo em Instalar.");
                BotaoBaixar.Text = "Instalar";
            }
            CaixaNova.IsVisible = true;
        }
        catch (OperationCanceledException)
        {
            CaixaProgresso.IsVisible = false;
            Estado("Download cancelado.");
            BotaoBaixar.Text = "Baixar e instalar";
            CaixaNova.IsVisible = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            CaixaProgresso.IsVisible = false;
            Estado(ex is AtualizacaoException ? ex.Message : "Não foi possível instalar a atualização agora. Tente de novo.");
            BotaoBaixar.Text = "Baixar e instalar";
            CaixaNova.IsVisible = true;
        }
        finally
        {
            _operacao = null;
            operacao.Dispose();
            BotaoProcurar.IsEnabled = true;
        }
    }

    private void OnCancelar(object? sender, EventArgs e) => _operacao?.Cancel();

    // ---------------------------------------------------------------- navegação

    private async void OnFontes(object? sender, EventArgs e) => await Navigation.PushAsync(new FontesPage());

    private async void OnLicencas(object? sender, EventArgs e) => await Navigation.PushAsync(new LicencasPage());

    private async void OnVoltar(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
