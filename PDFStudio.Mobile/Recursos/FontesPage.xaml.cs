using PDFStudio.Core;

namespace PDFStudio.Mobile.Recursos;

/// <summary>Fontes do app: quantas famílias há, a lista, "Adicionar fonte" (.ttf/.otf/.zip) e download do Google Fontes.</summary>
public partial class FontesPage : ContentPage
{
    public FontesPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AtualizarAsync();
    }

    /// <summary>Lê as fontes de novo (pastas do app e do aparelho) e redesenha o resumo e as listas.</summary>
    private async Task AtualizarAsync()
    {
        var (todas, minhas) = await Task.Run(() =>
        {
            var familias = SystemFonts.Installed();
            var adicionadas = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
            string pasta = FontLibrary.DownloadedFontsFolder;
            if (Directory.Exists(pasta))
                foreach (string arquivo in Directory.EnumerateFiles(pasta))
                {
                    if (Path.GetExtension(arquivo) is not (".ttf" or ".otf" or ".TTF" or ".OTF")) continue;
                    var info = FontFiles.InspectFile(arquivo);
                    if (info.Kind == FontFileKind.TrueType) adicionadas.Add(info.Family);
                }
            return (familias, adicionadas.ToList());
        });

        Resumo.Text = (todas.Count == 1 ? "1 família disponível" : $"{todas.Count} famílias disponíveis")
            + (minhas.Count == 0 ? "" : minhas.Count == 1 ? " · 1 adicionada por você" : $" · {minhas.Count} adicionadas por você");

        Listas.Clear();
        if (minhas.Count > 0)
        {
            Listas.Add(Construtor.Rotulo("Adicionadas por você"));
            Listas.Add(Construtor.Grupo(minhas.Select(n => (View)Nome(n))));
        }
        var outras = todas.Where(n => !minhas.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
        Listas.Add(Construtor.Rotulo("Do app e do aparelho"));
        Listas.Add(Construtor.Grupo(outras.Select(n => (View)Nome(n))));
    }

    private static Label Nome(string familia)
    {
        var rotulo = new Label { Text = familia, FontSize = 16, Padding = new Thickness(16, 12), MinimumHeightRequest = 48, VerticalTextAlignment = TextAlignment.Center };
        TemaCor.Aplicar(rotulo, Label.TextColorProperty, "Texto");
        return rotulo;
    }

    // ---------------------------------------------------------------- adicionar um arquivo

    private async void OnAdicionar(object? sender, EventArgs e)
    {
        BotaoAdicionar.IsEnabled = false;
        string? temporario = null;
        try
        {
            var escolhido = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Escolher fonte (.ttf, .otf ou .zip)" });
            if (escolhido is null) return;

            string extensao = Path.GetExtension(escolhido.FileName);
            if (!FontFiles.Extensions.Contains(extensao, StringComparer.OrdinalIgnoreCase))
            {
                await DisplayAlertAsync("Adicionar fonte", $"\"{escolhido.FileName}\" não é um arquivo de fonte. Escolha um arquivo .ttf, .otf ou .zip.", "OK");
                return;
            }

            // O Core lê a fonte de um caminho: copia o que foi escolhido para uma pasta de rascunho, com o nome original.
            string pasta = Path.Combine(FileSystem.CacheDirectory, "fontes-novas", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            temporario = pasta;
            string copia = Path.Combine(pasta, Path.GetFileName(escolhido.FileName));
            await using (var origem = await escolhido.OpenReadAsync())
            await using (var saida = File.Create(copia))
                await origem.CopyToAsync(saida);

            var resultado = await Task.Run(() => FontFiles.Add(copia));
            await AtualizarAsync();

            string mensagem = resultado.Families.Count switch
            {
                0 => "Nenhuma fonte foi adicionada.",
                1 => $"Fonte \"{resultado.Families[0]}\" adicionada.",
                _ => $"{resultado.Families.Count} fontes adicionadas: {string.Join(", ", resultado.Families)}.",
            };
            if (resultado.Problems.Count > 0) mensagem += "\n\n" + string.Join("\n", resultado.Problems);
            await DisplayAlertAsync("Adicionar fonte", mensagem, "OK");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlertAsync("Adicionar fonte", "Não foi possível ler o arquivo. Confira se ele é uma fonte e tente de novo.", "OK");
        }
        finally
        {
            if (temporario is not null)
                try { Directory.Delete(temporario, recursive: true); } catch (IOException) { }
            BotaoAdicionar.IsEnabled = true;
        }
    }

    // ---------------------------------------------------------------- Google Fontes

    private async void OnBaixar(object? sender, EventArgs e)
    {
        string familia = (CampoFamilia.Text ?? "").Trim();
        if (familia.Length == 0)
        {
            await DisplayAlertAsync("Baixar fonte", "Digite o nome da família que você quer baixar, por exemplo Lato.", "OK");
            return;
        }
        BotaoBaixar.IsEnabled = false;
        Baixando.IsVisible = true;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
            var arquivos = await GoogleFonts.DownloadAsync(familia, http);
            if (arquivos.Count == 0)
            {
                await DisplayAlertAsync("Baixar fonte", $"Não encontramos \"{familia}\" no Google Fontes. Confira o nome (ele precisa ser igual ao do site).", "OK");
                return;
            }
            CampoFamilia.Text = "";
            await AtualizarAsync();
            await DisplayAlertAsync("Baixar fonte", arquivos.Count == 1 ? $"Fonte \"{familia}\" baixada." : $"Fonte \"{familia}\" baixada, com {arquivos.Count} estilos.", "OK");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            bool semRede = Connectivity.Current.NetworkAccess != NetworkAccess.Internet;
            await DisplayAlertAsync("Baixar fonte", semRede
                ? "O aparelho está sem internet. Conecte-se e tente de novo."
                : "Não foi possível baixar a fonte agora. Confira a conexão e tente de novo.", "OK");
        }
        finally
        {
            Baixando.IsVisible = false;
            BotaoBaixar.IsEnabled = true;
        }
    }

    private async void OnVoltar(object? sender, EventArgs e) => await Navigation.PopAsync();
}
