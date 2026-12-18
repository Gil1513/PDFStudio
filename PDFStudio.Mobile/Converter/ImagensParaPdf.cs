using PDFStudio.Core;
using PDFStudio.Mobile.Controls;
using PDFStudio.Mobile.Services;

namespace PDFStudio.Mobile.Converter;

/// <summary>
/// Fotos em PDF: escolher da galeria (várias) e/ou tirar com a câmera, reordenar e tirar da lista, tamanho de página e margem;
/// cria com <see cref="ImagesToPdf.Create"/>, guarda na biblioteca e abre.
/// </summary>
public static class ImagensParaPdf
{
    private static readonly (string Titulo, ImagePageSize Valor)[] Tamanhos =
        [("Tamanho da foto", ImagePageSize.SameAsImage), ("A4", ImagePageSize.A4), ("Carta", ImagePageSize.Letter)];

    private static readonly (string Titulo, ImageMargin Valor)[] Margens =
        [("Sem margem", ImageMargin.None), ("Pequena (1 cm)", ImageMargin.Small), ("Grande (2 cm)", ImageMargin.Large)];

    /// <summary>Abre a tela de "Fotos em PDF". Com <paramref name="camera"/>, já abre a câmera ao entrar (o "Escanear com a câmera" do Início).</summary>
    public static async Task CriarDeImagensAsync(Page origem, bool camera)
    {
        var folha = new FolhaConversao("Fotos em PDF");
        string pasta = Resultados.NovaPastaDeTrabalho();
        var lista = new ListaFotos(folha, pasta);

        var tamanho = new GrupoEscolha([.. Tamanhos.Select(t => (t.Titulo, (string?)null))], 1);
        var margem = new GrupoEscolha([.. Margens.Select(m => (m.Titulo, (string?)null))], 0);
        var nome = new Entry { Text = $"Fotos-{DateTime.Now:yyyyMMdd-HHmm}", HeightRequest = 48, ReturnType = ReturnType.Done, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
        Montagem.Tema(nome, Entry.TextColorProperty, "Texto");
        Montagem.Tema(nome, Entry.PlaceholderColorProperty, "TextoSuave");
        SemanticProperties.SetDescription(nome, "Nome do PDF");

        var galeria = Montagem.Botao("Da galeria", false);
        var foto = Montagem.Botao("Tirar foto", false);
        galeria.Clicked += async (_, _) => await lista.DaGaleriaAsync();
        foto.Clicked += async (_, _) => await lista.DaCameraAsync();
        var botoes = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8 };
        botoes.Add(galeria);
        botoes.Add(foto, 1);

        var opcoes = new VerticalStackLayout { Spacing = 8 };
        opcoes.Add(Montagem.Legenda("Cada foto vira uma página, na ordem da lista. Use as setas para mudar a ordem."));
        opcoes.Add(botoes);
        opcoes.Add(lista);
        opcoes.Add(Montagem.Rotulo("Tamanho da página"));
        opcoes.Add(tamanho);
        opcoes.Add(Montagem.Rotulo("Margem"));
        opcoes.Add(margem);
        opcoes.Add(Montagem.Rotulo("Nome do PDF"));
        opcoes.Add(new Border { StrokeThickness = 1, Padding = new Thickness(12, 0), StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) }, Content = nome }.ComTema());

        folha.DefinirOpcoes(opcoes, "Criar PDF", () => CriarAsync(folha, lista, Tamanhos[tamanho.Selecionado].Valor, Margens[margem.Selecionado].Valor, nome.Text));
        lista.AoMudar = () => folha.AcaoHabilitada = lista.Quantidade > 0;
        folha.AcaoHabilitada = false;
        folha.AoFechar(() => { lista.Dispensar(); return Task.CompletedTask; });
        if (camera) folha.Loaded += async (_, _) => { if (lista.Quantidade == 0) await lista.DaCameraAsync(); };
        await origem.Navigation.PushModalAsync(folha);
    }

    private static Border ComTema(this Border borda)
    {
        Montagem.Tema(borda, Border.BackgroundColorProperty, "Superficie");
        Montagem.Tema(borda, Border.StrokeProperty, "Borda");
        return borda;
    }

    private static async Task CriarAsync(FolhaConversao folha, ListaFotos lista, ImagePageSize tamanho, ImageMargin margem, string? nomeDigitado)
    {
        if (lista.Quantidade == 0)
        {
            await folha.DisplayAlertAsync("Fotos em PDF", "Escolha ao menos uma foto.", "OK");
            return;
        }
        string nome = Resultados.NomeSeguro(string.IsNullOrWhiteSpace(nomeDigitado) ? "Fotos" : nomeDigitado.Trim());
        if (!nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) nome += ".pdf";
        string saida = Path.Combine(Resultados.NovaPastaDeTrabalho(), nome);
        string[] imagens = lista.Caminhos();

        folha.MostrarAndamento("Criando o PDF…");
        var ct = folha.Cancelamento;
        string caminho;
        try
        {
            var relato = new Relato(ct, f => folha.Andar(f), imagens.Length);
            await Task.Run(() => ImagesToPdf.Create(imagens, tamanho, margem, saida, relato), ct);
            caminho = await Resultados.GuardarNaBibliotecaAsync(saida, nome);
        }
        catch (OperationCanceledException)
        {
            folha.VerOpcoes();
            return;
        }
        catch (Exception ex)
        {
            folha.MostrarErro("Não foi possível criar o PDF", Falhas.Mensagem(ex, "criar o PDF"));
            return;
        }
        await folha.FecharAsync();
        await Navegacao.AbrirVisualizadorAsync(caminho);
    }

    private sealed class Foto(string caminho, int numero)
    {
        public string Caminho { get; } = caminho;
        public int Numero { get; } = numero;
        public byte[]? Miniatura { get; set; }
    }

    /// <summary>A lista de fotos escolhidas, com miniatura, setas para reordenar e botão de tirar.</summary>
    private sealed class ListaFotos : VerticalStackLayout
    {
        private readonly FolhaConversao _folha;
        private readonly string _pasta;
        private readonly List<Foto> _fotos = [];
        private int _contador;
        private bool _fechada;

        public Action? AoMudar { get; set; }

        public int Quantidade => _fotos.Count;

        public string[] Caminhos() => [.. _fotos.Select(f => f.Caminho)];

        public ListaFotos(FolhaConversao folha, string pasta)
        {
            _folha = folha;
            _pasta = pasta;
            Spacing = 8;
            Desenhar();
        }

        public void Dispensar() => _fechada = true;

        public async Task DaGaleriaAsync()
        {
            try
            {
                var escolhidas = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions { Title = "Escolha as fotos", SelectionLimit = 0 });
                if (escolhidas is null) return;
                foreach (var arquivo in escolhidas) await AdicionarAsync(arquivo.OpenReadAsync, arquivo.FileName);
            }
            catch (Exception ex)
            {
                await _folha.DisplayAlertAsync("Não foi possível abrir a galeria", Falhas.Mensagem(ex, "abrir a galeria"), "OK");
            }
        }

        public async Task DaCameraAsync()
        {
            try
            {
                if (!CameraAndroid.Disponivel())
                {
                    await _folha.DisplayAlertAsync("Câmera", "Este aparelho não tem um app de câmera para tirar a foto.", "OK");
                    return;
                }
                if (await CameraAndroid.TirarFotoAsync() is { } tirada)
                {
                    await AdicionarAsync(async () => File.OpenRead(tirada), Path.GetFileName(tirada));
                    File.Delete(tirada);
                }
            }
            catch (Exception ex)
            {
                await _folha.DisplayAlertAsync("Não foi possível usar a câmera", Falhas.Mensagem(ex, "usar a câmera"), "OK");
            }
        }

        private async Task AdicionarAsync(Func<Task<Stream>> abrir, string nomeOriginal)
        {
            string? caminho = await Task.Run(async () =>
            {
                await using var origem = await abrir();
                return await ImportarAsync(origem, _pasta, ++_contador);
            });
            if (caminho is null)
            {
                await _folha.DisplayAlertAsync("Foto ignorada", $"Não foi possível ler \"{nomeOriginal}\".", "OK");
                return;
            }
            var foto = new Foto(caminho, _contador);
            _fotos.Add(foto);
            Desenhar();
            AoMudar?.Invoke();
            foto.Miniatura = await Task.Run(() => ImagensAndroid.Miniatura(caminho, 160));
            if (!_fechada) Desenhar();
        }

        /// <summary>Copia a foto para a pasta de trabalho. PNG e JPG entram como estão; outros formatos (HEIC, WebP...) viram JPG.</summary>
        private static async Task<string?> ImportarAsync(Stream origem, string pasta, int numero)
        {
            using var memoria = new MemoryStream();
            await origem.CopyToAsync(memoria);
            byte[] dados = memoria.ToArray();
            string? extensao = dados.Length > 4 && dados[0] == 0xFF && dados[1] == 0xD8 ? ".jpg"
                : dados.Length > 8 && dados[0] == 0x89 && dados[1] == 0x50 && dados[2] == 0x4E && dados[3] == 0x47 ? ".png"
                : null;
            string destino = Path.Combine(pasta, $"foto-{numero:000}{extensao ?? ".bin"}");
            await File.WriteAllBytesAsync(destino, dados);
            if (extensao is not null) return destino;
            try
            {
                string jpg = Path.ChangeExtension(destino, ".jpg");
                ImagensAndroid.ParaJpeg(destino, jpg);
                File.Delete(destino);
                return jpg;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"PDFStudio: formato de foto não aceito: {ex.Message}");
                File.Delete(destino);
                return null;
            }
        }

        private void Desenhar()
        {
            Clear();
            if (_fotos.Count == 0)
            {
                var vazio = Montagem.Legenda("Nenhuma foto ainda. Escolha da galeria ou tire uma foto.");
                vazio.HorizontalTextAlignment = TextAlignment.Center;
                vazio.Margin = new Thickness(0, 16);
                Add(vazio);
                return;
            }
            var linhas = new List<View>();
            for (int i = 0; i < _fotos.Count; i++) linhas.Add(Linha(i));
            Add(Montagem.Cartao(linhas));
            Add(Montagem.Legenda(_fotos.Count == 1 ? "1 foto" : $"{_fotos.Count} fotos"));
        }

        private View Linha(int indice)
        {
            var foto = _fotos[indice];
            var imagem = new Image { WidthRequest = 56, HeightRequest = 56, Aspect = Aspect.AspectFill, VerticalOptions = LayoutOptions.Center };
            if (foto.Miniatura is { } png) imagem.Source = ImageSource.FromStream(() => new MemoryStream(png));
            var moldura = new Border
            {
                StrokeThickness = 1, WidthRequest = 56, HeightRequest = 56, Padding = 0, VerticalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(8) }, Content = imagem,
            };
            Montagem.Tema(moldura, Border.BackgroundColorProperty, "SuperficieElevada");
            Montagem.Tema(moldura, Border.StrokeProperty, "Borda");

            var titulo = new Label { Text = $"Página {indice + 1}", Style = Montagem.Estilo("Corpo"), VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
            Montagem.Tema(titulo, Label.TextColorProperty, "Texto");

            var grade = new Grid
            {
                Padding = new Thickness(12, 4, 4, 4), ColumnSpacing = 8, MinimumHeightRequest = 64,
                ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)],
            };
            grade.Add(moldura);
            grade.Add(titulo, 1);
            grade.Add(Botao(Montagem.Chevron(paraCima: true), "Mover para cima", indice > 0, () => Mover(indice, -1)), 2);
            grade.Add(Botao(Montagem.Chevron(paraCima: false), "Mover para baixo", indice < _fotos.Count - 1, () => Mover(indice, 1)), 3);
            grade.Add(Botao(Montagem.Ico("lixo", "Texto"), "Tirar da lista", true, () => Tirar(indice)), 4);
            return grade;
        }

        private static View Botao(View desenho, string descricao, bool ativo, Action aoTocar)
        {
            var botao = new Grid { WidthRequest = 48, HeightRequest = 48, Opacity = ativo ? 1 : 0.3, Children = { desenho } };
            SemanticProperties.SetDescription(botao, descricao);
            if (ativo)
            {
                var toque = new TapGestureRecognizer();
                toque.Tapped += (_, _) => aoTocar();
                botao.GestureRecognizers.Add(toque);
            }
            return botao;
        }

        private void Mover(int indice, int passo)
        {
            int destino = indice + passo;
            if (destino < 0 || destino >= _fotos.Count) return;
            (_fotos[indice], _fotos[destino]) = (_fotos[destino], _fotos[indice]);
            Desenhar();
        }

        private void Tirar(int indice)
        {
            File.Delete(_fotos[indice].Caminho);
            _fotos.RemoveAt(indice);
            Desenhar();
            AoMudar?.Invoke();
        }
    }
}
