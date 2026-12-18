using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using PDFStudio.Core;
using PDFStudio.Dialogs;
using PDFStudio.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using WinPdfDocument = Windows.Data.Pdf.PdfDocument;

namespace PDFStudio.Pages;

/// <summary>
/// Tela do documento aberto: menu Arquivo, abas de ferramentas, miniaturas das páginas,
/// área de leitura e barra inferior com navegação e zoom.
/// </summary>
public sealed partial class ViewerPage : Page
{
    private const double PageSpacing = 16;   // igual ao StackLayout.Spacing
    private const double ContentMargin = 24; // igual ao Margin do ItemsRepeater
    private const double RenderScale = 2.0;
    private const int WrongPasswordHResult = unchecked((int)0x8007052B);
    /// <summary>O visualizador do Windows não conhece a criptografia (ex.: AES de 256 bits).</summary>
    private const int UnsupportedEncryptionHResult = unchecked((int)0x80048040);

    private WinPdfDocument? _document;
    private string? _path;
    private List<PageSlot> _slots = [];
    private bool _updatingPageBox, _updatingThumbSelection;
    private Action? _statusAction;

    /// <summary>Um botão da barra de ferramentas. Key nulo = ainda não disponível.</summary>
    private sealed record ToolCommand(string Glyph, string Label, string? Key = null, bool NeedsFile = false);

    private static readonly ToolCommand Sep = new("|", "");

    /// <summary>Categorias do trilho esquerdo e as ferramentas de cada uma, agrupadas por separadores.</summary>
    public static IReadOnlyList<ViewerCategory> Categories { get; } =
    [
        new("inicio", "\uE80F", "Início"),
        new("comentario", "\uE90A", "Comentário"),
        new("editar", "\uE70F", "Editar"),
        new("converter", "\uE8AB", "Converter"),
        new("ver", "\uE7B3", "Ver"),
        new("organizar", "\uF0E2", "Organizar"),
        new("ferramentas", "\uE90F", "Ferramentas"),
        new("formulario", "\uE8A5", "Formulário"),
        new("proteger", "\uE72E", "Proteger"),
        new("ia", "\uE945", "IA"),
    ];

    private static readonly Dictionary<string, ToolCommand[]> CategoryTools = new()
    {
        ["inicio"] =
        [
            new("\uE8E5", "Abrir", "abrir"), new("\uE792", "Salvar cópia", "salvarcopia", NeedsFile: true), Sep,
            new("\uE70F", "Editar tudo", "editartudo", NeedsFile: true), new("\uE8D2", "Adicionar texto", "adicionartexto", NeedsFile: true), new("\uE8E9", "OCR", "ocr", NeedsFile: true), new("\uE7A8", "Recortar", "recortar", NeedsFile: true), Sep,
            new("\uE8C8", "Combinar arquivos", "combinar"), new("\uE73F", "Comprimir PDF", "comprimir", NeedsFile: true), Sep,
            new("\uEE56", "Assinar", "assinar", NeedsFile: true),
        ],
        ["comentario"] =
        [
            new("\uE7C2", "Mover comentários", "movercomentario", NeedsFile: true), Sep,
            new("\uE7E6", "Realçar", "realcar", NeedsFile: true), new("\uE8DC", "Sublinhar", "sublinhar", NeedsFile: true), new("\uEDE0", "Riscar", "riscar", NeedsFile: true), Sep,
            new("\uE8D2", "Caixa de texto", "texto", NeedsFile: true), new("\uE70B", "Nota", "nota", NeedsFile: true), Sep,
            new("\uE7AD", "Linha", "linha", NeedsFile: true), new("\uE72A", "Seta", "seta", NeedsFile: true), new("\uE739", "Retângulo", "retangulo", NeedsFile: true), new("\uEA3A", "Oval", "oval", NeedsFile: true), new("\uEE56", "Desenho livre", "desenho", NeedsFile: true), Sep,
            new("\uE8EC", "Carimbo", "carimbo", NeedsFile: true),
        ],
        ["editar"] =
        [
            new("\uE70F", "Editar tudo", "editartudo", NeedsFile: true), new("\uE8D2", "Adicionar texto", "adicionartexto", NeedsFile: true), new("\uEB9F", "Imagem", "imagem", NeedsFile: true), new("\uE71B", "Link", "link", NeedsFile: true), new("\uE8D3", "Fontes", "fontes"), Sep,
            new("\uE790", "Marca d'água", "marcadagua", NeedsFile: true), new("\uE8EF", "Número de página", "numeropagina", NeedsFile: true), new("\uE8A5", "Cabeçalho e rodapé", "cabecalho", NeedsFile: true), new("\uE771", "Fundo", "fundo", NeedsFile: true),
        ],
        ["converter"] =
        [
            new("\uE8A5", "Para Word", "paraword", NeedsFile: true),new("\uEB9F", "Para imagem", "paraimagem", NeedsFile: true), new("\uE8C4", "Para texto"), Sep,
            new("\uE91B", "Imagem para PDF", "imagemparapdf"), new("\uE8E9", "OCR", "ocr", NeedsFile: true),
        ],
        ["ver"] =
        [
            new("\uE9A6", "Ajustar à largura", "fitwidth", NeedsFile: true), new("\uE7F4", "Página inteira", "fitpage", NeedsFile: true),
            new("\uE8B3", "Tamanho real", "actualsize", NeedsFile: true), new("\uECC6", "R\u00E9gua", "regua", NeedsFile: true), Sep,
            new("\uE8A9", "Miniaturas", "miniaturas", NeedsFile: true), new("\uE740", "Tela cheia", "telacheia"), Sep,
            new("\uE767", "Ler em voz alta", "lervoz", NeedsFile: true),
        ],
        ["organizar"] =
        [
            new("\uF0E2", "Organizar páginas", "organizar", NeedsFile: true), Sep,
            new("\uE710", "Inserir", "inserir", NeedsFile: true), new("\uE8C8", "Copiar p\u00E1ginas", "copiarpaginas", NeedsFile: true), new("\uEDE1", "Extrair", "extrair", NeedsFile: true), new("\uE74D", "Excluir", "excluir", NeedsFile: true), new("\uE7A8", "Recortar", "recortar", NeedsFile: true), new("\uE740", "Redimensionar", "redimensionar", NeedsFile: true), Sep,
            new("\uE8C6", "Dividir", "dividir"), new("\uE8C8", "Combinar", "combinar"),
        ],
        ["ferramentas"] =
        [
            new("\uE8E9", "OCR", "ocr", NeedsFile: true), new("\uE73F", "Comprimir", "comprimir", NeedsFile: true), Sep,
            new("\uE8C8", "Combinar", "combinar"), new("\uE8C6", "Dividir", "dividir"), Sep,
            new("\uE8B9", "PDFs em lote", "lote"),new("\uE749", "Impressão em lote", "loteimprimir"), new("\uE767", "Ler em voz alta", "lervoz", NeedsFile: true),
        ],
        ["formulario"] =
        [
            new("\uE70B", "Preencher"), Sep,
            new("\uE8D2", "Campo de texto"), new("\uE73A", "Caixa de seleção"), new("\uECCB", "Botão de opção"), new("\uE8EF", "Lista"), Sep,
            new("\uE81E", "Achatar", "achatar", NeedsFile: true),
        ],
        ["proteger"] =
        [
            new("\uEE56", "Assinar digitalmente", "assinar", NeedsFile: true),
            new("\uE946", "Propriedades da assinatura", "verassinaturas", NeedsFile: true),
            new("\uE8AC", "Campo de assinatura", "campoassinatura", NeedsFile: true), Sep,
            new("\uE72E", "Colocar senha", "colocarsenha", NeedsFile: true), new("\uE785", "Remover senha", "removersenha", NeedsFile: true), Sep,
            new("\uE7B3", "Redigir", "redigir", NeedsFile: true), new("\uE81E", "Achatar", "achatar", NeedsFile: true),
        ],
        ["ia"] =
        [
            new("\uE8C1", "Traduzir PDF"), new("\uE8BD", "Resumir"), new("\uE9D5", "Revisar contrato"),
        ],
    };

    public ViewerPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required; // mantém o PDF aberto ao ir para outra tela
        CategoryList.ItemsSource = Categories;
        CategoryList.SelectedIndex = 0;
        InitCommentOptions();
        InitCommentsPanel();
        PreviewKeyDown += CopyKey_PreviewKeyDown;
        PreviewKeyDown += BlockKey_PreviewKeyDown;
        PreviewKeyDown += CommentKey_PreviewKeyDown;
        _statusTimer.Tick += (_, _) => { _statusTimer.Stop(); StatusBar.IsOpen = false; };
    }

    /// <summary>Fecha sozinho os avisos passageiros (ex.: "Texto copiado") depois de alguns segundos.</summary>
    private readonly DispatcherTimer _statusTimer = new();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is string path && !string.IsNullOrEmpty(path) && !string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
            await OpenAsync(path);
        // Vindo de um cartão da tela inicial (ex.: "Comprimir PDF"): abre o arquivo e já executa a ferramenta.
        if (e.Parameter is ViewerRequest request)
        {
            if (!string.Equals(request.Path, _path, StringComparison.OrdinalIgnoreCase)) await OpenAsync(request.Path);
            else await ReloadIfChangedAsync();
            if (string.Equals(request.Path, _path, StringComparison.OrdinalIgnoreCase)) await RunHomeCommandAsync(request.Command);
        }
        else await ReloadIfChangedAsync();
    }

    /// <summary>
    /// Data e tamanho do arquivo aberto quando se saiu do visualizador (ex.: para Organizar páginas).
    /// null = não havia arquivo, ou havia alterações não salvas (nesse caso não se recarrega nada).
    /// </summary>
    private (DateTime, long)? _stampWhenLeft;

    private static (DateTime, long)? FileStamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? (info.LastWriteTimeUtc, info.Length) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Outra tela (Organizar, Assinar…) pode ter gravado por cima do arquivo aberto: ao voltar, mostra a
    /// versão nova em vez das páginas antigas guardadas na memória.
    /// </summary>
    private async Task ReloadIfChangedAsync()
    {
        var before = _stampWhenLeft;
        _stampWhenLeft = null;
        if (before is null || _path is not { } path || HasUnsavedChanges) return;
        var now = FileStamp(path);
        if (now is null || now == before) return;
        string? password = _password;
        await OpenAsync(path, password);
    }

    // =====================================================================
    // Abrir
    // =====================================================================

    /// <summary>Abre um PDF e prepara as páginas (a renderização ocorre sob demanda).</summary>
    /// <param name="knownPassword">Senha já conhecida (ex.: acabou de ser colocada); se faltar, o app pergunta.</param>
    /// <param name="startPage">Página (base 0) em que abrir; sem ela, volta à última página vista.</param>
    public async Task OpenAsync(string path, string? knownPassword = null, int? startPage = null)
    {
        // Trocar de arquivo descarta a cópia de trabalho: pergunta antes se houver alterações.
        if (!await ConfirmDiscardAsync()) return;
        SetTool(null, keepPendingInk: false);
        bool hadEdits = _work is not null;
        DiscardWork();

        LoadingBar.Visibility = Visibility.Visible;
        StatusBar.IsOpen = false;
        bool opened = false;
        try
        {
            WinPdfDocument? doc;
            string? password = string.IsNullOrEmpty(knownPassword) ? null : knownPassword;
            try
            {
                doc = await PdfRenderer.LoadAsync(path, password);
            }
            catch (Exception ex) when (ex.HResult == WrongPasswordHResult)
            {
                password = await AskPasswordAsync(Path.GetFileName(path));
                if (password is null) return;
                doc = await PdfRenderer.LoadAsync(path, password);
            }

            _document = doc;
            _password = string.IsNullOrEmpty(password) ? null : password;
            _path = path;
            _rememberPage = false; // até voltar à página guardada, a rolagem não deve sobrescrevê-la
            int resumePage = startPage is { } start ? start + 1 : App.Recent.LastPageOf(path);
            int generation = ++_openGeneration;
            App.Recent.Add(path);
            _slots = PdfRenderer.CreateSlots(doc);
            PagesRepeater.ItemsSource = _slots;
            ThumbnailList.ItemsSource = _slots;

            PageCountText.Text = $"de {_slots.Count}";
            PageNumberBox.Maximum = Math.Max(1, _slots.Count);
            App.MainWindow!.SetSubtitle(Path.GetFileName(path));
            SetPageBox(1);
            SetDocumentState(true);
            UpdateEditState();

            // Ajusta à largura depois que o layout estiver pronto (o ScrollViewer acabou de ficar visível)
            // e volta à página em que o arquivo estava da última vez.
            Scroller.ChangeView(0, 0, null, true);
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => OpenAtPage(generation, resumePage - 1));
            opened = true;
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Não foi possível abrir o PDF", ex.HResult switch
            {
                WrongPasswordHResult => "Senha incorreta.",
                UnsupportedEncryptionHResult => "Este PDF usa uma criptografia (provavelmente AES de 256 bits) que o visualizador do Windows ainda não abre.",
                _ => ex.Message,
            });
        }
        finally
        {
            LoadingBar.Visibility = Visibility.Collapsed;
        }
        // Não abriu (senha cancelada, arquivo estragado): o arquivo anterior continua aberto, mas as
        // alterações dele foram descartadas; a tela volta a mostrar a versão gravada.
        if (!opened && hadEdits && _path is not null)
        {
            await RefreshDocumentAsync();
            UpdateEditState();
        }
    }

    /// <summary>Nome do arquivo aberto (para a barra de título).</summary>
    public string? FileName => _path is null ? null : Path.GetFileName(_path) + (HasUnsavedChanges ? " • não salvo" : "");

    private void SetDocumentState(bool open)
    {
        EmptyState.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Scroller.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        QuickSaveCopyButton.IsEnabled = QuickPrintButton.IsEnabled = QuickPropertiesButton.IsEnabled = QuickFolderButton.IsEnabled = SignaturesButton.IsEnabled = open;
        PageNav.IsHitTestVisible = open;
        PageNav.Opacity = open ? 1 : 0.5;
        if (!open)
        {
            PageCountText.Text = "0";
            ThumbnailsToggle.IsChecked = false;
            CommentsToggle.IsChecked = false;
            AttachmentsToggle.IsChecked = false;
            SearchToggle.IsChecked = false;
            BookmarksToggle.IsChecked = false;
            SidePanelColumn.Width = new GridLength(0);
            App.MainWindow!.SetSubtitle("Visualizar");
        }
        BuildToolbar(SelectedCategory);
    }

    private async Task<string?> AskPasswordAsync(string fileName)
    {
        // Aberto pela linha de comando, o arquivo chega antes de a página estar na tela: espera para mostrar o diálogo.
        if (XamlRoot is null)
        {
            var loaded = new TaskCompletionSource();
            RoutedEventHandler? handler = null;
            handler = (_, _) => { Loaded -= handler; loaded.TrySetResult(); };
            Loaded += handler;
            await loaded.Task;
        }
        var box = new PasswordBox { PlaceholderText = "Senha" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, "Senha");
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.Settings.Theme,
            Title = "PDF protegido por senha",
            Content = new StackPanel
            {
                Spacing = 12,
                Children = { new TextBlock { Text = $"Digite a senha para abrir \"{fileName}\".", TextWrapping = TextWrapping.Wrap }, box },
            },
            PrimaryButtonText = "Abrir",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? box.Password : null;
    }

    // =====================================================================
    // Faixa de ferramentas (abas)
    // =====================================================================

    private string SelectedCategory => (CategoryList.SelectedItem as ViewerCategory)?.Key ?? "inicio";

    private void CategoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Trocar de aba desliga a ferramenta que não é dela (ex.: "Editar tudo" não fica ligado escondido
        // enquanto o usuário usa "Ajustar à largura" na aba Ver).
        if (_tool is not null && !CategoryTools[SelectedCategory].Any(c => c.Key == _tool.Key))
        {
            SetTool(null); // já remonta a barra
            return;
        }
        BuildToolbar(SelectedCategory);
    }

    private void BuildToolbar(string category)
    {
        ToolbarPanel.Children.Clear();
        foreach (var cmd in CategoryTools[category])
        {
            if (ReferenceEquals(cmd, Sep))
            {
                ToolbarPanel.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
                {
                    Width = 1,
                    Height = 20,
                    Margin = new Thickness(6, 0, 6, 0),
                    Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(70, 128, 128, 128)),
                });
                continue;
            }

            bool available = cmd.Key is not null;
            var button = new Button
            {
                Style = (Style)Resources["ToolbarButtonStyle"],
                Tag = cmd,
                IsEnabled = !cmd.NeedsFile || _path is not null,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Opacity = available ? 1 : 0.45,
                    Children =
                    {
                        new FontIcon { Glyph = cmd.Glyph, FontSize = 16 },
                        new TextBlock { Text = cmd.Label, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            };
            if (cmd.Key is not null && cmd.Key == _tool?.Key)
            {
                // Ferramenta de comentário ativa fica destacada.
                button.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"];
                button.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
                button.BorderThickness = new Thickness(1);
            }
            ToolTipService.SetToolTip(button, available ? cmd.Label : $"{cmd.Label} (em breve)");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, cmd.Label);
            button.Click += ToolButton_Click;
            ToolbarPanel.Children.Add(button);
        }
    }

    private async void ToolButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not ToolCommand cmd) return;
        if (cmd.Key is null)
        {
            ShowStatus(InfoBarSeverity.Informational, $"{cmd.Label}: em breve", "Esta ferramenta chega nas próximas etapas do PDF Studio.");
            return;
        }
        await RunCommandAsync(cmd.Key);
    }

    /// <summary>
    /// Cartão da tela inicial: mostra a aba do visualizador onde a ferramenta mora e, quando ela é uma ação
    /// só, já a executa. (Chave do cartão → aba, comando.)
    /// </summary>
    private static readonly Dictionary<string, (string Tab, string? Command)> HomeCommands = new()
    {
        ["editar"] = ("editar", "editartudo"),
        ["comentar"] = ("comentario", null),
        ["marcadagua"] = ("editar", "marcadagua"),
        ["cabecalho"] = ("editar", "cabecalho"),
        ["paginas"] = ("organizar", null),
        ["imagens"] = ("converter", "paraimagem"),
        ["formulario"] = ("formulario", null),
        ["senha"] = ("proteger", null),
        ["redigir"] = ("proteger", "redigir"),
        ["achatar"] = ("proteger", "achatar"),
    };

    private async Task RunHomeCommandAsync(string key)
    {
        if (!HomeCommands.TryGetValue(key, out var target))
        {
            await RunCommandAsync(key);
            return;
        }
        if (Categories.FirstOrDefault(c => c.Key == target.Tab) is { } tab) CategoryList.SelectedItem = tab;
        // Ferramenta de desenho já ligada fica ligada (RunCommandAsync alternaria e a desligaria).
        if (target.Command is { } command && !(CommentTools.ContainsKey(command) && _tool?.Key == command))
            await RunCommandAsync(command);
    }

    private async Task RunCommandAsync(string key)
    {
        // Ferramentas de comentário: liga/desliga o modo de desenho.
        if (CommentTools.ContainsKey(key))
        {
            // Imagem: primeiro escolhe o arquivo; sem arquivo, a ferramenta não liga.
            if (key == "imagem" && _tool?.Key != key && !await ChooseImageAsync()) return;
            SetTool(_tool?.Key == key ? null : key);
            return;
        }
        // Organizar e Assinar abrem outra tela com o arquivo salvo: precisam das alterações salvas. (Excluir,
        // extrair, inserir, recortar e redimensionar trabalham sobre o que está na tela, com Desfazer; Etapa 7.10.)
        if (key is "organizar" or "assinar" && !await EnsureSavedAsync()) return;

        switch (key)
        {
            case "abrir": await PickAndOpenAsync(); break;
            case "salvarcopia": await SaveCopyAsync(); break;
            case "zoomin": SetZoom(Scroller.ZoomFactor * 1.25f); break;
            case "zoomout": SetZoom(Scroller.ZoomFactor / 1.25f); break;
            case "fitwidth": FitWidth(false); break;
            case "fitpage": FitPage(); break;
            case "actualsize": SetZoom(1f); break;
            case "miniaturas":
                ThumbnailsToggle.IsChecked = ThumbnailsToggle.IsChecked != true;
                UpdateSidePanel();
                break;
            case "propriedades": await ShowPropertiesAsync(); break;
            case "verassinaturas": Signatures_Click(this, new RoutedEventArgs()); break;
            case "fontes": await ShowFontsAsync(); break;
            case "paraimagem": await ExportImagesAsync(); break;
            case "comprimir": await CompressAsync(); break;
            case "paraword": await ConvertToWordAsync(); break;
            case "lervoz": await ReadAloudAsync(); break;
            case "converter": ShowConverterTab(); break;
            case "ocr": await OcrAsync(); break;
            case "imagemparapdf":
                // Cria o PDF a partir de imagens e abre (OpenAsync pergunta antes se há alterações não salvas).
                if (await Dialogs.ImagesToPdfDialog.RunAsync(XamlRoot) is { } created) await OpenAsync(created);
                break;
            case "telacheia": ToggleFullScreen(); break;
            case "regua": ToggleRuler(); break;
            case "excluir": await DeletePagesAsync(); break;
            case "extrair": await ExtractPagesAsync(); break;
            case "inserir": await InsertPagesAsync(); break;
            case "copiarpaginas": await CopyPagesAsync(); break;
            case "recortar": await CropPagesAsync(); break;
            case "redimensionar": await ResizePagesAsync(); break;
            case "marcadagua": await WatermarkAsync(); break;
            case "colocarsenha": await ProtectAsync(); break;
            case "removersenha": await RemovePasswordAsync(); break;
            case "achatar": await FlattenAsync(); break;
            case "numeropagina": await HeaderFooterAsync(true); break;
            case "cabecalho": await HeaderFooterAsync(false); break;
            case "fundo": await BackgroundAsync(); break;
            // Ferramentas que trabalham com o arquivo aberto recebem o caminho dele.
            case "organizar" or "assinar" or "lote": App.MainWindow!.OpenTool(key, _path); break;
            case "loteimprimir": App.MainWindow!.OpenTool("lote", new BatchRequest(_path, "imprimir")); break;
            default: App.MainWindow!.OpenTool(key); break;
        }
    }

    // =====================================================================
    // Menu Arquivo
    // =====================================================================

    private void FileMenu_Opening(object sender, object e)
    {
        bool open = _path is not null;
        SaveCopyMenuItem.IsEnabled = PrintMenuItem.IsEnabled = PropertiesMenuItem.IsEnabled = ShowInFolderMenuItem.IsEnabled = open;

        RecentSubMenu.Items.Clear();
        var recent = App.Recent.Entries.Where(r => File.Exists(r.Path)).Take(10).ToList();
        if (recent.Count == 0)
            RecentSubMenu.Items.Add(new MenuFlyoutItem { Text = "Nenhum arquivo recente", IsEnabled = false });
        foreach (var entry in recent)
        {
            var item = new MenuFlyoutItem { Text = Path.GetFileName(entry.Path), Tag = entry.Path };
            ToolTipService.SetToolTip(item, entry.Path);
            item.Click += async (s, _) => await OpenAsync((string)((FrameworkElement)s).Tag);
            RecentSubMenu.Items.Add(item);
        }
    }

    private async void Open_Click(object sender, RoutedEventArgs e) => await PickAndOpenAsync();

    private async Task PickAndOpenAsync()
    {
        string? path = await FilePickers.PickPdfAsync();
        if (path is not null) await OpenAsync(path);
    }

    private async void SaveCopy_Click(object sender, RoutedEventArgs e) => await SaveCopyAsync();

    /// <summary>Grava uma cópia idêntica do arquivo em outro lugar.</summary>
    private async Task SaveCopyAsync()
    {
        if (_path is null) return;
        string? output = await FilePickers.SavePdfAsync(Path.GetFileNameWithoutExtension(_path) + " - cópia");
        if (output is null) return;
        if (string.Equals(Path.GetFullPath(output), Path.GetFullPath(_path), StringComparison.OrdinalIgnoreCase))
        {
            ShowStatus(InfoBarSeverity.Warning, "Escolha outro nome", "A cópia não pode ter o mesmo nome e pasta do arquivo aberto.");
            return;
        }
        try
        {
            string source = DisplayPath!; // inclui as alterações ainda não salvas
            await Task.Run(() => File.Copy(source, output, overwrite: true));
            ShowStatus(InfoBarSeverity.Success, "Cópia salva", output, "Abrir a cópia", async () => await OpenAsync(output));
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Não foi possível salvar a cópia", ex.Message);
        }
    }

    private void MenuTool_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string key) return;
        App.MainWindow!.OpenTool(key, key is "organizar" or "assinar" ? _path : null);
    }

    private async void Properties_Click(object sender, RoutedEventArgs e) => await ShowPropertiesAsync();

    /// <summary>Propriedades das assinaturas digitais do arquivo (validade, quem assinou, certificado).</summary>
    private async void Signatures_Click(object sender, RoutedEventArgs e)
    {
        if (_path is null || !await EnsureSavedAsync()) return;
        string path = _path;
        try
        {
            var signatures = (await Task.Run(() => DocumentPropertiesService.Read(path))).Signatures;
            if (signatures.Count == 0)
            {
                ShowStatus(InfoBarSeverity.Informational, "Sem assinaturas", "Este documento não tem assinaturas digitais. Para assinar, use Proteger → Assinar.");
                return;
            }
            var dialog = new SignaturePropertiesDialog(signatures,
                recheckOnline: async () => (await Task.Run(() => DocumentPropertiesService.Read(path, checkRevocationOnline: true))).Signatures)
            { XamlRoot = XamlRoot, RequestedTheme = App.Settings.Theme };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Não foi possível ler as assinaturas", ex.Message);
        }
    }

    private async Task ShowPropertiesAsync()
    {
        if (_path is null || !await EnsureSavedAsync()) return;
        string path = _path;
        try
        {
            var props = await Task.Run(() => DocumentPropertiesService.Read(path));
            var dialog = new DocumentPropertiesDialog(props) { XamlRoot = XamlRoot, RequestedTheme = App.Settings.Theme };
            await dialog.ShowAsync();
            if (dialog.Saved)
            {
                await OpenAsync(path); // recarrega com as propriedades novas
            }
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Não foi possível ler as propriedades", ex.Message);
        }
    }

    private void ShowInFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_path is not null)
            Explorer.ShowFile(_path);
    }

    private async void CloseFile_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmDiscardAsync()) return;
        SetTool(null, keepPendingInk: false);
        DiscardWork();
        _document = null;
        _path = null;
        _slots = [];
        PagesRepeater.ItemsSource = null;
        ThumbnailList.ItemsSource = null;
        StatusBar.IsOpen = false;
        SetDocumentState(false);
        App.MainWindow!.GoHome();
    }

    private void GoHome_Click(object sender, RoutedEventArgs e) => App.MainWindow!.GoHome();

    private void Soon_Click(object sender, RoutedEventArgs e)
    {
        string name = (sender as FrameworkElement)?.Tag as string ?? "Esta função";
        ShowStatus(InfoBarSeverity.Informational, $"{name}: em breve", "Esta função chega nas próximas etapas do PDF Studio.");
    }

    // ---------- Atalhos ----------

    private async void Accel_Open(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await PickAndOpenAsync(); }
    private void Accel_Search(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; OpenSearch(); }
    private void Accel_SearchNext(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; StepHit(+1); }
    private void Accel_SearchPrev(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; StepHit(-1); }
    private async void Accel_Properties(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await ShowPropertiesAsync(); }
    private async void Accel_SaveCopy(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; await SaveCopyAsync(); }
    private void Accel_ZoomIn(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; if (_path is not null) SetZoom(Scroller.ZoomFactor * 1.25f); }
    private void Accel_ZoomOut(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; if (_path is not null) SetZoom(Scroller.ZoomFactor / 1.25f); }
    private void Accel_FitWidth(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; FitWidth(false); }

    // =====================================================================
    // Renderização sob demanda
    // =====================================================================

    private async void PagesRepeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (_document is null || args.Index >= _slots.Count) return;
        ShowSearchMarks(args.Element, args.Index); // a página reaproveitada recebe os destaques da pesquisa dela
        ShowReadMarks(args.Element, args.Index);   // e o da frase que está sendo lida em voz alta
        var slot = _slots[args.Index];
        if (slot.Image is not null || slot.IsRendering) return;

        var doc = _document;
        slot.IsRendering = true;
        try
        {
            var image = await PdfRenderer.RenderAsync(doc, slot.Index, RenderScale);
            if (doc == _document) slot.Image = image; // ignora se outro PDF foi aberto no meio
        }
        catch
        {
            // Página com erro fica em branco; o restante do documento continua utilizável.
        }
        finally
        {
            slot.IsRendering = false;
        }
    }

    private void PagesRepeater_ElementClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
    {
        // Libera a imagem quando a página sai da área visível.
        int index = sender.GetElementIndex(args.Element);
        if (index >= 0 && index < _slots.Count) _slots[index].Image = null;
        if (index == _copyPage) ClearCopySelection(); // o elemento vai ser reaproveitado por outra página
    }

    // =====================================================================
    // Miniaturas
    // =====================================================================

    private void ThumbnailsToggle_Click(object sender, RoutedEventArgs e)
    {
        if (ThumbnailsToggle.IsChecked == true) CommentsToggle.IsChecked = AttachmentsToggle.IsChecked = SearchToggle.IsChecked = BookmarksToggle.IsChecked = false; // um painel por vez
        UpdateSidePanel();
    }

    private void ClosePanel_Click(object sender, RoutedEventArgs e)
    {
        ThumbnailsToggle.IsChecked = false;
        CommentsToggle.IsChecked = false;
        AttachmentsToggle.IsChecked = false;
        SearchToggle.IsChecked = false;
        BookmarksToggle.IsChecked = false;
        UpdateSidePanel();
    }

    /// <summary>Mostra o painel lateral escolhido no trilho (miniaturas ou comentários), ou o esconde.</summary>
    private void UpdateSidePanel()
    {
        if (_path is null) { ThumbnailsToggle.IsChecked = false; CommentsToggle.IsChecked = false; AttachmentsToggle.IsChecked = false; SearchToggle.IsChecked = false; BookmarksToggle.IsChecked = false; }
        bool thumbs = ThumbnailsToggle.IsChecked == true, comments = CommentsToggle.IsChecked == true;
        bool attachments = AttachmentsToggle.IsChecked == true && !comments;
        bool search = SearchToggle.IsChecked == true && !comments && !attachments;
        bool bookmarks = BookmarksToggle.IsChecked == true && !comments && !attachments && !search;
        SidePanelColumn.Width = new GridLength(comments || attachments || search || bookmarks ? 300 : thumbs ? 196 : 0);
        SidePanelTitle.Text = comments ? "Comentários" : attachments ? "Anexos" : search ? "Pesquisar" : bookmarks ? "Marcadores" : "Páginas";
        ThumbnailList.Visibility = comments || attachments || search || bookmarks ? Visibility.Collapsed : Visibility.Visible;
        BookmarksPanel.Visibility = bookmarks ? Visibility.Visible : Visibility.Collapsed;
        if (bookmarks) _ = RefreshBookmarksAsync();
        CommentsPanel.Visibility = comments ? Visibility.Visible : Visibility.Collapsed;
        AttachmentsPanel.Visibility = attachments ? Visibility.Visible : Visibility.Collapsed;
        SearchPanel.Visibility = search ? Visibility.Visible : Visibility.Collapsed;
        SearchPanelChanged(search);
        if (attachments) _ = RefreshAttachmentListAsync();
        if (thumbs) SyncThumbnailSelection((int)Math.Max(1, PageNumberBox.Value) - 1);
        if (comments) _ = RefreshCommentListAsync();
    }

    private async void ThumbnailList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not PageSlot slot || slot.ThumbnailRequested || _document is null) return;
        slot.ThumbnailRequested = true;
        var doc = _document;
        try
        {
            var image = await PdfRenderer.RenderAsync(doc, slot.Index, ThumbnailScale(slot));
            if (doc == _document) slot.Thumbnail = image;
        }
        catch
        {
            slot.ThumbnailRequested = false;
        }
    }

    private void ThumbnailList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PageSlot slot) GoToPage(slot.Index);
    }

    private void SyncThumbnailSelection(int index)
    {
        if (SidePanelColumn.Width.Value == 0 || index < 0 || index >= _slots.Count) return;
        _updatingThumbSelection = true;
        ThumbnailList.SelectedIndex = index;
        ThumbnailList.ScrollIntoView(_slots[index]);
        _updatingThumbSelection = false;
    }

    // =====================================================================
    // Zoom
    // =====================================================================

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(Scroller.ZoomFactor * 1.25f);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(Scroller.ZoomFactor / 1.25f);
    private void FitWidth_Click(object sender, RoutedEventArgs e) => FitWidth(false);
    private void FitPage_Click(object sender, RoutedEventArgs e) => FitPage();

    /// <summary>
    /// Ao abrir: ajusta à largura já na página guardada. Se a rolagem ainda não alcançou a página (o layout
    /// das páginas ainda estava sendo montado), tenta de novo algumas vezes.
    /// </summary>
    /// <summary>Contador de aberturas: uma volta-à-página de uma abertura antiga não mexe na atual.</summary>
    private int _openGeneration;

    private void OpenAtPage(int generation, int index, int attempt = 0)
    {
        if (generation != _openGeneration || _slots.Count == 0) return;
        if (Scroller.ViewportWidth <= 0 && attempt < 10)
        {
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => OpenAtPage(generation, index, attempt + 1));
            return;
        }
        index = Math.Clamp(index, 0, _slots.Count - 1);
        double widest = _slots.Max(s => s.Width) + 2 * ContentMargin + 2;
        // Sem largura da tela ainda (janela minimizada, por exemplo): mantém o zoom atual em vez do mínimo.
        float zoom = Scroller.ViewportWidth > 0
            ? Math.Clamp((float)(Scroller.ViewportWidth / widest), Scroller.MinZoomFactor, Scroller.MaxZoomFactor)
            : Scroller.ZoomFactor;
        double target = index == 0 ? 0 : Math.Max(0, (PageTop(index) - PageSpacing) * zoom);
        Scroller.ChangeView(null, target, zoom, true);
        UpdateZoomDisplay(zoom);
        SetPageBox(index + 1);
        SyncThumbnailSelection(index);
        if (index > 0 && Math.Abs(Scroller.VerticalOffset - target) > 4 && attempt < 10)
        {
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => OpenAtPage(generation, index, attempt + 1));
            return;
        }
        // Terminou: depois que a tela assentar, acerta o número da página pela posição real.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (generation != _openGeneration || _slots.Count == 0) return;
            _rememberPage = true;
            int page = PageAtCenter();
            SetPageBox(page);
            SyncThumbnailSelection(page - 1);
        });
    }

    private void FitWidth(bool disableAnimation)
    {
        if (_slots.Count == 0 || Scroller.ViewportWidth <= 0) return;
        double widest = _slots.Max(s => s.Width) + 2 * ContentMargin + 2;
        SetZoom((float)(Scroller.ViewportWidth / widest), disableAnimation);
    }

    /// <summary>Zoom para a página atual caber inteira na tela.</summary>
    private void FitPage()
    {
        if (_slots.Count == 0 || Scroller.ViewportWidth <= 0) return;
        int index = Math.Clamp((int)PageNumberBox.Value - 1, 0, _slots.Count - 1);
        var slot = _slots[index];
        float zoom = (float)Math.Min(Scroller.ViewportWidth / (slot.Width + 2 * ContentMargin + 2),
                                     Scroller.ViewportHeight / (slot.Height + 2 * PageSpacing + 2));
        zoom = Math.Clamp(zoom, Scroller.MinZoomFactor, Scroller.MaxZoomFactor);
        Scroller.ChangeView(null, Math.Max(0, (PageTop(index) - PageSpacing) * zoom), zoom, true);
        UpdateZoomDisplay(zoom);
    }

    private void SetZoom(float zoom, bool disableAnimation = false)
    {
        zoom = Math.Clamp(zoom, Scroller.MinZoomFactor, Scroller.MaxZoomFactor);
        // Mantém parado o ponto do documento que está no meio da tela. (Só trocar o zoom deixaria a rolagem no
        // mesmo número de pixels, e a página "subia" para outra parte do documento.)
        float old = Math.Max(0.01f, Scroller.ZoomFactor);
        double centerX = (Scroller.HorizontalOffset + Scroller.ViewportWidth / 2) / old;
        double centerY = (Scroller.VerticalOffset + Scroller.ViewportHeight / 2) / old;
        double x = Math.Max(0, centerX * zoom - Scroller.ViewportWidth / 2);
        double y = Math.Max(0, centerY * zoom - Scroller.ViewportHeight / 2);
        Scroller.ChangeView(x, y, zoom, disableAnimation);
        UpdateZoomDisplay(zoom);
    }

    private void UpdateZoomDisplay(float zoom) => ZoomText.Text = $"{Math.Round(zoom * 100)}%";

    private void ZoomPreset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string tag && int.TryParse(tag, out int percent)) SetZoom(percent / 100f);
    }

    // =====================================================================
    // Tela cheia
    // =====================================================================

    private void ToggleFullScreen_Click(object sender, RoutedEventArgs e) => ToggleFullScreen();

    private static void ToggleFullScreen()
    {
        var window = App.MainWindow!.AppWindow;
        window.SetPresenter(window.Presenter.Kind == Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen
            ? Microsoft.UI.Windowing.AppWindowPresenterKind.Overlapped
            : Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen);
    }

    private void Accel_FullScreen(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a) { a.Handled = true; ToggleFullScreen(); }

    private void Accel_ExitFullScreen(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs a)
    {
        if (_textEditor is not null) // Esc na caixa de texto: conclui o texto (a ferramenta continua ativa)
        {
            a.Handled = true;
            _ = FinishTextEditorAsync(commit: true);
            return;
        }
        if (_moveSel is not null) // Esc primeiro tira a seleção do comentário (a ferramenta continua)
        {
            a.Handled = true;
            ClearCommentSelection();
            return;
        }
        if (_tool is not null) // Esc primeiro sai da ferramenta de comentário
        {
            a.Handled = true;
            SetTool(null);
            return;
        }
        var window = App.MainWindow!.AppWindow;
        if (window.Presenter.Kind != Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen) return;
        a.Handled = true;
        window.SetPresenter(Microsoft.UI.Windowing.AppWindowPresenterKind.Overlapped);
    }

    // =====================================================================
    // Página atual e navegação
    // =====================================================================

    /// <summary>Posição vertical (sem zoom) do topo de cada página.</summary>
    private double PageTop(int index)
    {
        double y = ContentMargin;
        for (int i = 0; i < index; i++) y += _slots[i].Height + 2 + PageSpacing; // +2 = borda
        return y;
    }

    private void Scroller_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        UpdateZoomDisplay(Scroller.ZoomFactor);
        // Enquanto o arquivo volta à página guardada, avisos atrasados da rolagem inicial (ainda no topo)
        // trocariam o número da página para 1: ignora até terminar (OpenAtPage acerta o número no fim).
        if (_slots.Count == 0 || !_rememberPage) return;

        int current = PageAtCenter();
        if ((int)PageNumberBox.Value != current)
        {
            SetPageBox(current);
            if (!e.IsIntermediate) SyncThumbnailSelection(current - 1);
        }
        // Guarda a página do arquivo quando a rolagem para (para abrir nela da próxima vez).
        if (!e.IsIntermediate && _rememberPage && _path is not null) App.Recent.SetLastPage(_path, current);
    }

    /// <summary>A página atual é a que ocupa o centro da tela (começa em 1).</summary>
    private int PageAtCenter()
    {
        double center = (Scroller.VerticalOffset + Scroller.ViewportHeight / 2) / Scroller.ZoomFactor;
        double y = ContentMargin;
        for (int i = 0; i < _slots.Count; i++)
        {
            y += _slots[i].Height + 2 + PageSpacing;
            if (center < y) return i + 1;
        }
        return _slots.Count;
    }

    private void SetPageBox(int page)
    {
        _updatingPageBox = true;
        PageNumberBox.Value = page;
        _updatingPageBox = false;
    }

    private void PageNumberBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_updatingPageBox || _slots.Count == 0 || double.IsNaN(args.NewValue)) return;
        GoToPage(Math.Clamp((int)args.NewValue, 1, _slots.Count) - 1);
    }

    private void GoToPage(int index)
    {
        if (_slots.Count == 0) return;
        index = Math.Clamp(index, 0, _slots.Count - 1);
        Scroller.ChangeView(null, PageTop(index) * Scroller.ZoomFactor, null);
        SetPageBox(index + 1);
        if (!_updatingThumbSelection) SyncThumbnailSelection(index);
    }

    /// <summary>false enquanto o arquivo está abrindo (a rolagem inicial não deve trocar a página guardada).</summary>
    private bool _rememberPage;

    private int CurrentIndex => Math.Clamp((int)PageNumberBox.Value - 1, 0, Math.Max(0, _slots.Count - 1));
    private void PrevPage_Click(object sender, RoutedEventArgs e) => GoToPage(CurrentIndex - 1);
    private void NextPage_Click(object sender, RoutedEventArgs e) => GoToPage(CurrentIndex + 1);

    // =====================================================================
    // Arrastar e soltar / mensagens
    // =====================================================================

    private void Page_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = "Abrir PDF";
        }
    }

    private async void Page_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var items = await e.DataView.GetStorageItemsAsync();
        var pdf = items.OfType<StorageFile>().FirstOrDefault(f => f.FileType.Equals(".pdf", StringComparison.OrdinalIgnoreCase));
        if (pdf is not null) await OpenAsync(pdf.Path);
        else ShowStatus(InfoBarSeverity.Warning, "Arquivo não suportado", "Solte um arquivo .pdf.");
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message, string? actionText = null, Action? action = null)
    {
        StatusBar.Severity = severity;
        StatusBar.Title = title;
        StatusBar.Message = message;
        _statusAction = action;
        StatusAction.Content = actionText;
        StatusAction.Visibility = action is null ? Visibility.Collapsed : Visibility.Visible;
        // Reabre do zero: uma segunda cópia logo em seguida reaparece e dá o retorno de que copiou de novo.
        _statusTimer.Stop();
        StatusBar.IsOpen = false;
        StatusBar.IsOpen = true;
        // Sucesso e informação (sem botão de ação) somem sozinhos; erros e avisos ficam até a pessoa fechar.
        if (action is null && severity is InfoBarSeverity.Success or InfoBarSeverity.Informational)
        {
            _statusTimer.Interval = TimeSpan.FromSeconds(4);
            _statusTimer.Start();
        }
    }

    private void StatusAction_Click(object sender, RoutedEventArgs e) => _statusAction?.Invoke();
}

/// <summary>Uma categoria do trilho esquerdo do visualizador.</summary>
public sealed class ViewerCategory(string key, string glyph, string label)
{
    public string Key { get; } = key;
    public string Glyph { get; } = glyph;
    public string Label { get; } = label;
    public override string ToString() => Label;
}
