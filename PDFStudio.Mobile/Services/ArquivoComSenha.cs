using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Recursos;

namespace PDFStudio.Mobile.Services;

/// <summary>
/// PDF com senha nas ferramentas (Comprimir, Converter, Juntar, Dividir e Lote): detecta a senha, pede-a numa folha com o mesmo texto da
/// folha do visualizador e devolve uma cópia legível, sem senha, numa pasta temporária (a pasta de trabalho do cache, que o app apaga
/// depois de uma hora). O arquivo original nunca muda e a senha só vive na memória, enquanto a folha está aberta.
/// </summary>
internal static class ArquivoComSenha
{
    /// <summary>Texto para quem escolhe o resultado: o que sai das ferramentas não tem a senha do original.</summary>
    public const string AvisoSemSenha = "O resultado sai sem senha.";

    /// <summary>
    /// Devolve um caminho que as ferramentas sabem ler: o próprio <paramref name="caminho"/> se o PDF abre sem senha, ou uma cópia sem
    /// senha (com o mesmo nome) depois de a pessoa digitar a senha certa. Devolve null se ela cancelou.
    /// Lança se o arquivo não é um PDF legível.
    /// </summary>
    public static async Task<string?> PrepararAsync(Page origem, string caminho, string? nome = null)
    {
        PasswordState estado = await Task.Run(() => PdfPasswords.Inspect(caminho));
        if (estado != PasswordState.OpenPassword) return caminho;

        nome ??= Path.GetFileName(caminho);
        var folha = new FolhaSenha(nome, caminho);
        await origem.Navigation.PushModalAsync(folha);
        return await folha.Resultado;
    }

    /// <summary>A mesma folha de senha do visualizador, em tela cheia por cima de quem pediu o PDF.</summary>
    private sealed class FolhaSenha : ContentPage
    {
        private readonly string _caminho;
        private readonly string _nome;
        private readonly Entry _campo;
        private readonly Label _erro;
        private readonly Button _abrir;
        private readonly TaskCompletionSource<string?> _fim = new();
        private bool _trabalhando;

        public Task<string?> Resultado => _fim.Task;

        public FolhaSenha(string nome, string caminho)
        {
            _nome = nome;
            _caminho = caminho;
            Shell.SetNavBarIsVisible(this, false);

            var barra = new BarraTitulo { Titulo = "Este PDF tem senha" };
            barra.Voltar += async (_, _) => await FecharAsync(null);

            var pilha = new VerticalStackLayout { Spacing = 12, Padding = new Thickness(16, 16, 16, 24) };
            pilha.Add(Texto(nome, 15, "Texto", FontAttributes.Bold));
            pilha.Add(Texto("Digite a senha para abrir o documento. Ela não é guardada.", 14, "TextoSuave"));
            pilha.Add(Texto(AvisoSemSenha + " O arquivo original não muda.", 14, "TextoSuave"));
            pilha.Add(Texto("Senha", 13, "Texto", FontAttributes.Bold));

            _campo = new Entry { IsPassword = true, ReturnType = ReturnType.Done, HeightRequest = 48, FontSize = 16 };
            TemaCor.Aplicar(_campo, Entry.TextColorProperty, "Texto");
            TemaCor.Aplicar(_campo, VisualElement.BackgroundColorProperty, "SuperficieElevada");
            _campo.Placeholder = "Senha do PDF"; // Campo de senha: sem SemanticProperties.Description, que no Android junta o texto digitado à descrição e faria o leitor de tela falar a senha. A dica (Placeholder) já diz o que é o campo.
            TemaCor.Aplicar(_campo, Entry.PlaceholderColorProperty, "TextoSuave");
            _campo.TextChanged += (_, _) => _erro!.IsVisible = false;
            _campo.Completed += async (_, _) => await ConfirmarAsync();
            pilha.Add(_campo);

            _erro = Texto("", 14, "Perigo");
            _erro.IsVisible = false;
            pilha.Add(_erro);

            var cancelar = Botao("Cancelar", false);
            cancelar.Clicked += async (_, _) => await FecharAsync(null);
            _abrir = Botao("Abrir", true);
            _abrir.Clicked += async (_, _) => await ConfirmarAsync();
            var botoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8 };
            botoes.Add(cancelar, 0);
            botoes.Add(_abrir, 1);
            pilha.Add(botoes);

            var raiz = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)] };
            raiz.Add(barra, 0, 0);
            raiz.Add(new ScrollView { Content = pilha }, 0, 1);
            Content = raiz;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _campo.Focus();
        }

        protected override bool OnBackButtonPressed()
        {
            if (!_trabalhando) _ = FecharAsync(null);
            return true;
        }

        private async Task ConfirmarAsync()
        {
            if (_trabalhando) return;
            string senha = _campo.Text ?? "";
            if (senha.Length == 0)
            {
                Erro("Digite a senha do PDF.");
                return;
            }
            _trabalhando = true;
            _abrir.IsEnabled = false;
            try
            {
                string copia;
                try
                {
                    copia = await Task.Run(() =>
                    {
                        string temporaria = DocumentPreparer.Unlock(_caminho, senha);
                        // O resultado das ferramentas leva o nome do arquivo: a cópia ganha o nome de quem a pessoa escolheu.
                        string destino = Path.Combine(Resultados.NovaPastaDeTrabalho(), Resultados.NomeSeguro(_nome));
                        File.Move(temporaria, destino, overwrite: true);
                        return destino;
                    });
                }
                catch (PdfPasswordException)
                {
                    Erro("Senha incorreta. Confira e tente de novo.");
                    return;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    Erro("Não foi possível abrir este PDF. O arquivo pode estar danificado.");
                    return;
                }
                _campo.Text = ""; // a senha não fica na tela
                _trabalhando = false;
                await FecharAsync(copia);
            }
            finally
            {
                _trabalhando = false;
                _abrir.IsEnabled = true;
            }
        }

        private void Erro(string texto)
        {
            _erro.Text = texto;
            _erro.IsVisible = true;
            _campo.Focus();
        }

        private async Task FecharAsync(string? resultado)
        {
            if (_trabalhando) return;
            _campo.Text = "";
            // Só entrega o resultado depois que a folha saiu: quem chamou abre outra tela em seguida.
            try { await Navigation.PopModalAsync(); } catch (InvalidOperationException) { }
            _fim.TrySetResult(resultado);
        }

        private static Label Texto(string texto, double tamanho, string cor, FontAttributes atributos = FontAttributes.None)
        {
            var label = new Label { Text = texto, FontSize = tamanho, FontAttributes = atributos, LineBreakMode = LineBreakMode.WordWrap };
            TemaCor.Aplicar(label, Label.TextColorProperty, cor);
            return label;
        }

        private static Button Botao(string texto, bool primario)
        {
            var botao = new Button { Text = texto, Style = (Style)Application.Current!.Resources[primario ? "BotaoPrimario" : "BotaoSecundario"] };
            SemanticProperties.SetDescription(botao, texto);
            return botao;
        }
    }
}
