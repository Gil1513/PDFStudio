# M1 — Projeto mobile + abrir e ver PDF

Spec do engenheiro (Opus) para o programador (Sonnet). Ler antes: `MOBILE-ARQUITETURA.md` (seções 1–3 e 7),
`design/mobile/SISTEMA.md` e as telas 1 e 2 de `design/mobile/telas.html`.

## Resultado esperado

No emulador `PDFStudio_Pixel` (Android 16): o app abre na tela **Início**; "Abrir PDF" mostra o seletor do Android;
o PDF escolhido abre no **Visualizador**, com as páginas rolando, a pílula "N / total", zoom com dois dedos e
toque duplo. PDF com senha pede a senha. "Abrir com" (vindo de outro app) também funciona.

## 1. Projeto

- `PDFStudio.Mobile/` a partir de `dotnet new maui`, com `<TargetFrameworks>net10.0-android</TargetFrameworks>` só
  (tire iOS/Mac/Windows), `SupportedOSPlatformVersion` 26, `ApplicationId` `io.github.gil1513.pdfstudio`,
  `ApplicationTitle` "PDF Studio", `ApplicationDisplayVersion` 0.1, `Nullable` e `ImplicitUsings` ligados.
- Caminhos do SDK no csproj, só quando existirem (outra máquina usa o padrão):
  `AndroidSdkDirectory` = `$(LOCALAPPDATA)\Android\Sdk`, `JavaSdkDirectory` = `C:\Program Files\Microsoft\jdk-17.0.21.103-hotspot`.
- `ProjectReference` para `..\PDFStudio.Core\PDFStudio.Core.csproj`. Adicionar o projeto ao `PDFStudio.slnx`.
- Fontes gêmeas: `<MauiAsset Include="..\PDFStudio.Core\Fonts\*.ttf" LogicalName="Fonts\%(Filename)%(Extension)" />`.
- Sem pacote NuGet além dos que o modelo MAUI já traz. **Não** usar CommunityToolkit (ainda sem OK).
- Ícones: extrair os `<symbol>` usados nas telas 1 e 2 de `telas.html` para `Resources/Images/ic_<nome>.svg`
  (nomes minúsculos com `_`; `stroke="#1A1D29"`, traço 2, 24×24). Cor por tema: `TintColor` do MAUI
  (`IconTintColorBehavior` não existe sem toolkit; use `Image` + troca de fonte por tema **ou** desenhe os ícones
  com `Microsoft.Maui.Controls.Shapes.Path` a partir dos mesmos dados SVG — escolha uma, justifique).
- Ícone do app e splash: simples, cor `Acao` com um "P" de documento; nada de imagem pronta da internet.

## 2. Tema

`Resources/Styles/Colors.xaml` com **todas** as chaves da tabela de cores do `SISTEMA.md`, claro e escuro via
`AppThemeBinding`. `Styles.xaml` com os estilos de tipo (`TituloTela`, `TituloSecao`, `Corpo`, `Legenda`,
`RotuloFerramenta`). Telas usam só chaves: nenhum hex solto em página.

## 3. Inicialização (`MauiProgram` / `App`)

1. Fontes (valida o M0 no aparelho): copiar os `.ttf` de `Fonts/` (MauiAsset, via `FileSystem.OpenAppPackageFileAsync`)
   para `FileSystem.AppDataDirectory/Fonts` se faltar ou o tamanho for diferente; então
   `FontLibrary.AppFontsFolder = <essa pasta>`, `PdfFonts.ExtraFontFolders.Add("/system/fonts")`, `PdfFonts.Ensure()`
   em segundo plano. Em DEBUG, logar o número de famílias (`SystemFonts.Installed().Count`) com a tag `PDFStudio`.
2. `WorkingCopy.CleanupStale()` em segundo plano (como o PC faz).
3. Registrar serviços na injeção de dependência do MAUI.

## 4. Serviços

### `IPageRenderer` (implementação `AndroidPageRenderer`)
```csharp
public interface IPageRenderer : IAsyncDisposable
{
    Task OpenAsync(string path, CancellationToken ct = default);   // arquivo local legível
    int PageCount { get; }
    SizeF PageSize(int index);                                      // em pontos PDF (1/72"), já com a rotação da página
    Task<ImageSource> RenderAsync(int index, int widthPx, CancellationToken ct = default);
}
```
- `android.graphics.pdf.PdfRenderer` sobre `ParcelFileDescriptor.Open(..., ReadOnly)`.
- O `PdfRenderer` **não aceita duas páginas abertas nem chamadas paralelas**: tudo passa por um `SemaphoreSlim(1)`.
- Tamanhos de todas as páginas lidos uma vez no `OpenAsync` (para a lista já nascer com a altura certa).
- Desenho: `Bitmap` ARGB_8888 do tamanho pedido, **preencher de branco antes** (o PdfRenderer desenha fundo
  transparente), `RENDER_MODE_FOR_DISPLAY`, comprimir em PNG num `MemoryStream`, `ImageSource.FromStream`.
  Reciclar o `Bitmap`. Largura máxima 4096 px (bitmaps maiores estouram memória).
- Cache LRU de 16 imagens por (página, largura). Cancelamento respeitado (página que saiu da tela não desenha).

### `IFileService`
- `Task<string?> PickPdfAsync()` — `FilePicker.PickAsync` só com `application/pdf`; copia o conteúdo para
  `FileSystem.CacheDirectory/abertos/<guid>/<nome original>.pdf` e devolve esse caminho. Nome original preservado
  (é o que aparece na barra). Cancelou ⇒ `null`.
- `Task<string> ImportAsync(Android.Net.Uri uri)` — mesmo destino, para o "Abrir com" (nome via
  `OpenableColumns.DisplayName`).
- Limpar `abertos/` com mais de 7 dias na inicialização.

## 5. Abrir com senha (decisão D6)

Antes de entregar o arquivo ao renderer, `PdfPasswords.Inspect(path)`:
- `None` ⇒ renderiza o arquivo.
- `OpenPassword` ⇒ folha pedindo a senha (campo de senha com rótulo, botão "Abrir", "Cancelar"); com a senha,
  `PdfPasswords.Remove(path, senha, <cópia temporária>)` e renderiza **a cópia**. Senha errada ⇒ erro junto ao
  campo ("Senha incorreta. Confira e tente de novo."), folha continua aberta. Nunca guardar a senha em disco.
- `Restricted` ⇒ tenta renderizar direto; se o `PdfRenderer` recusar, cria a cópia legível com um novo método
  público no Core **`PdfPasswords.TryWriteReadableCopy(string input, string output)`** que embrulha o
  `TryUnlockRestricted` existente (com teste no `PDFStudio.Tests`: arquivo restrito ⇒ true e saída `None`;
  arquivo com senha de abrir ⇒ false e nada gravado).
- O arquivo original nunca é alterado.

## 6. Telas

### `AppShell`
`TabBar` com **Início · Arquivos · Ferramentas** (tela 1). Arquivos e Ferramentas: estado vazio honesto
("Chega numa próxima versão.") — sem botões falsos. Visualizador é rota empurrada por cima (`viewer?path=`), sem abas.

### Início (tela 1, parte do M1)
- Barra com "PDF Studio" e Configurações (abre página vazia por enquanto: título + "Chega numa próxima versão.").
- Sem recentes ainda (M2): estado vazio — ícone, "Abra um PDF para começar", e o botão "Abrir PDF".
- Botão flutuante "Abrir PDF" (estilo `.fab` da tela 1) no canto inferior direito, acima das abas.
- Chips "Escanear" e "PDF em branco" **não** entram no M1.

### Visualizador (tela 2)
- Barra superior: voltar, nome do arquivo (uma linha, reticências), pesquisar e "mais" **ocultos** no M1.
- Lista vertical virtualizada (`CollectionView`) de páginas, largura = largura da tela − 2×12 dp, altura pela
  proporção da página, espaço 12 dp, fundo `FundoDocumento`, sombra leve na página.
  Cada item desenha quando aparece (largura em px = dp × densidade), mostra um retângulo branco antes.
- **Pílula "N / total"** (tela 2): página mais visível; toque abre "Ir para página" (campo numérico, valida 1..total,
  rola até lá).
- **Zoom (decisão D11, nova):** a lista rola sempre em largura de tela. Pinça para fora ou toque duplo numa página
  abre o **modo zoom** daquela página: `ScrollView` em duas direções com a página desenhada em alta resolução
  (escala 1×–4×; durante a pinça aplica `Scale`, ao soltar redesenha nítido na nova largura, até 4096 px). Toque
  duplo alterna 1× ⇄ 2,5×. Pinça abaixo de 1× ou o botão voltar retorna à lista na mesma página.
  Motivo: zoom contínuo em lista virtualizada não é confiável no MAUI; este caminho é estável e o mesmo controle
  de página (`PageView`) vai receber a camada de comentários no M7.
- Barra de modos (tela 2) com os 5 modos; só **Ler** habilitado no M1 (os outros com `IsEnabled=false`, opacidade 0,4).
  Bandeja do modo Ler e desfazer/refazer **não** entram no M1.
- Botão voltar do Android: fecha folha → sai do zoom → volta ao Início.
- Erros (arquivo corrompido, não é PDF): aviso claro em português, volta ao Início. Nunca a mensagem crua.

## 7. "Abrir com"
`MainActivity` com `IntentFilter` `ACTION_VIEW`, categorias `DEFAULT` e `BROWSABLE`, `DataMimeType = "application/pdf"`,
`LaunchMode = SingleTop`. Trata em `OnCreate` e `OnNewIntent`: importa com `IFileService.ImportAsync` e navega ao
Visualizador.

Gancho de teste **só em DEBUG**: extra `debug_open_path` (caminho já dentro da pasta do app) abre direto, para testar
com `adb shell am start` sem tocar na tela.

## 8. Teste (obrigatório antes de entregar)

1. `dotnet test PDFStudio.Tests` inteiro passa.
2. `dotnet build PDFStudio.Mobile -f net10.0-android` sem erro nem aviso novo de código nosso.
3. PDFs de teste gerados por você (programa descartável na pasta de rascunho que usa o Core/PDFsharp; nunca use
   documentos pessoais do usuário): (a) 12 páginas de texto; (b) páginas de tamanhos diferentes, uma em paisagem e
   uma girada 90°; (c) senha de abrir "1234"; (d) só restrições (senha de permissões); (e) arquivo que não é PDF
   com extensão .pdf.
4. Instalar no emulador ligado (`dotnet build -t:Run -f net10.0-android` ou `adb install`), copiar os PDFs para a
   pasta do app com `adb shell run-as io.github.gil1513.pdfstudio` e abrir cada um pelo gancho de DEBUG.
   Abrir também **um** pelo seletor de verdade (empurre para `/sdcard/Download` e use `adb shell uiautomator dump` +
   `adb shell input tap` para navegar).
5. Para cada caso, `adb exec-out screencap -p` salvo na pasta de rascunho; conferir: rolagem, pílula, paisagem e
   página girada com proporção certa, senha errada e certa, PDF inválido com aviso, zoom (pinça simulada não dá por
   adb — teste o toque duplo com dois `input tap` rápidos), tema escuro (`adb shell cmd uimode night yes`).
6. `adb logcat -s PDFStudio` mostra o número de famílias de fontes (> 5, já que entram as gêmeas e as do sistema).

## Entrega

Lista de arquivos, decisões tomadas onde o spec deixou margem, o que **não** conseguiu testar, os caminhos dos
screenshots, a saída final do `dotnet test` e qualquer aviso de compilação. Sem commit.
