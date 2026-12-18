# PDF Studio Mobile — arquitetura

> Documento do engenheiro do projeto (Opus). É a referência para quem programa (Sonnet) e para a revisão.
> Complementa o `ESTUDO-MOBILE.md` (o porquê); aqui fica o **como**.
> Escopo combinado: **Android**, **.NET MAUI**, **todas as funções do PC**, telas novas desenhadas para toque.

---

## 1. Decisões

| # | Decisão | Motivo |
|---|---|---|
| D1 | Projeto novo `PDFStudio.Mobile` (MAUI), só `net10.0-android`, `minSdk 26` (Android 8). | Cobre ~97% dos aparelhos; iOS fica fora (precisa de Mac). |
| D2 | O app referencia o `PDFStudio.Core` **direto** (ProjectReference). O Core **não** é dividido nem ganha multi-target. | O Core é `net10.0` puro. As partes só de Windows já checam `OperatingSystem.IsWindows()` e não são chamadas no celular. |
| D3 | Toda regra de PDF fica no Core. O app mobile só faz tela, toque e serviços do aparelho. | Um motor só, testado no PC (354 testes). Nada de lógica de PDF duplicada no app. |
| D4 | Fontes: localizador por **arquivos .ttf** no Core (`FileFontResolver`), usado fora do Windows. | Sem isso, qualquer texto gravado no PDF falha no Android. Neutro de plataforma ⇒ testável no PC. |
| D5 | Desenhar páginas com o `android.graphics.pdf.PdfRenderer` do sistema, atrás da interface `IPageRenderer`. | Sem pacote novo. A interface permite trocar por PDFium depois. |
| D6 | PDF com senha: o Core destrava (PDFsharp) para uma **cópia temporária** e o `PdfRenderer` desenha a cópia. | Funciona em qualquer Android (o `PdfRenderer` só aceita senha no 15+). |
| D7 | Editar = mesmo caminho do PC: `WorkingCopy` (desfazer/refazer) + funções do Core (`PdfAnnotations.Edit`, etc.) gravando na cópia de trabalho. | Mesmo comportamento e mesmos testes. |
| D8 | Comentários desenhados por cima da página com `GraphicsView` (Microsoft.Maui.Graphics); conversão de coordenadas centralizada em `PageViewport`. | Um só lugar para "ponto do PDF ⇄ pixel da tela" (rotação, zoom, rolagem). |
| D9 | Sem pacote novo sem OK do usuário. PDFsharp **travado em 6.2.4**. | Regra do projeto (licença). |
| D10 | Textos da interface em português, mesmo tom do app do PC. | Coerência. |
| D11 | Zoom: a lista de páginas rola sempre em largura de tela; pinça ou toque duplo abre o **modo zoom** de uma página (1×–4×, redesenho nítido ao soltar). | Zoom contínuo dentro de lista virtualizada não é confiável no MAUI. O mesmo `PageView` recebe a camada de comentários no M7. |

---

## 2. Estrutura

```
PDFStudio.slnx
├─ PDFStudio.Core/           motor (já existe) — só mudanças pequenas e testadas (seção 4)
├─ PDFStudio.Tests/          testes do Core (rodam no PC) — ganha testes do FileFontResolver
├─ PDFStudio/                app Windows (não muda)
└─ PDFStudio.Mobile/         app Android (novo)
   ├─ MauiProgram.cs         registra serviços (injeção de dependência do MAUI)
   ├─ App.xaml / AppShell.xaml
   ├─ Resources/             ícone, splash, cores, estilos, Fonts/ (cópia das gêmeas como MauiAsset)
   ├─ Services/              interfaces + implementações Android (seção 3)
   ├─ ViewModels/            estado das telas (CommunityToolkit.Mvvm só com OK; senão INotifyPropertyChanged à mão)
   ├─ Pages/                 telas (XAML)
   ├─ Controls/              PageView (página + camada de comentários), ZoomContainer, ThumbnailStrip
   └─ Platforms/Android/     MainActivity ("Abrir com"), AndroidManifest, implementações nativas
```

---

## 3. Serviços do aparelho (interfaces no app, implementação Android)

| Interface | Implementação Android | Substitui no PC |
|---|---|---|
| `IPageRenderer` | `PdfRenderer` → `Bitmap` → PNG em memória; cache LRU por (página, largura). | `Windows.Data.Pdf` |
| `IFileService` | MAUI `FilePicker` (abrir); `Intent.ACTION_CREATE_DOCUMENT` (salvar como); "Abrir com" via intent-filter `application/pdf`. Arquivos de conteúdo (`content://`) são copiados para o cache do app antes de abrir. | `FileBrowser`, pickers |
| `IShareService` | MAUI `Share` | "Mostrar na pasta" / `explorer.exe` |
| `IPrintService` | `PrintManager` + `PrintDocumentAdapter` escrevendo o PDF | `WindowsPrinting` |
| `ISpeechService` | MAUI `TextToSpeech`, frase por frase com `ReadAloud` do Core | `SpeechSynthesis` |
| `IOcrEngine` | Tesseract (etapa própria, depois do OK na licença) | `Windows.Media.Ocr` |
| `IImageCodec` | `Android.Graphics.Bitmap` (redimensionar, JPEG/PNG) | `Windows.Graphics.Imaging` |
| `IClipboardService` | MAUI `Clipboard` | `DataTransfer` |
| `ISettingsStore` | MAUI `Preferences` + JSON na pasta do app | `AppSettings` |

Regra: telas e ViewModels só conhecem as interfaces. Nada de `Android.*` fora de `Platforms/Android` e `Services/Android*`.

---

## 4. Mudanças no Core (etapa M0)

Todas com teste no `PDFStudio.Tests`, rodando no PC. O app Windows tem de continuar igual (os 354 testes passam).

1. **`FontLibrary.AppFontsFolder` configurável**: virar `{ get; set; }` com o mesmo valor padrão de hoje. O app mobile aponta para a pasta onde extraiu as fontes gêmeas.
2. **`FileFontResolver : IFontResolver`** (arquivo novo `FileFontResolver.cs`):
   - Lê as pastas: `FontLibrary.AppFontsFolder`, `FontLibrary.DownloadedFontsFolder` e as de `PdfFonts.ExtraFontFolders` (o Android passa `/system/fonts`).
   - Para cada `.ttf`, usa `FontFiles.InspectFile` (lê só cabeçalho + tabela `name`, poucos KB). Ignora PostScript/coleção/inválido. **A varredura não guarda bytes**: `/system/fonts` tem centenas de arquivos.
   - **Nomes do Windows**: o Core usa `new XFont("Arial", …)` direto (carimbo, caixa de texto, OCR, aparência da assinatura). Família ausente ⇒ tenta a gêmea de `FontLibrary.Twins` (Arial → Liberation Sans, mesmas larguras). Os apelidos não entram em `Families`.
   - Estilo → (negrito, itálico): "Bold", "Italic", "Bold Italic", "Oblique", pesos como "SemiBold"/"Black" contam como negrito, "Regular"/"Book"/"Medium" como normal.
   - `ResolveTypeface(família, negrito, itálico)`: variação exata; se faltar, usa a normal da família e pede simulação (como o GDI faz hoje). Família desconhecida ⇒ `null`.
   - `GetFont(face)`: bytes do arquivo (lidos sob demanda e guardados).
   - `Forget()`: varre as pastas de novo (fonte baixada/adicionada agora).
   - Seguro com várias threads (mesmo padrão de trava do `GdiFontResolver`).
3. **`PdfFonts.Ensure()`**: fora do Windows instala o `FileFontResolver`. Nova propriedade `PdfFonts.ExtraFontFolders` (lista, definida antes do primeiro `Ensure`).
4. **`FontLibrary.Register`** fora do Windows: devolve `true` se o arquivo existe (o `FileFontResolver` o acha no próximo `Refresh`), para "Adicionar fonte…" e Google Fonts funcionarem no celular.
5. **`SystemFonts.Installed()`** fora do Windows: devolve as famílias que o `FileFontResolver` encontrou.

Fora de escopo no M0: impressão, OCR, tela de arquivos (ficam no PC; o celular usa os serviços da seção 3).

---

## 5. Telas (desenho na etapa D, com a skill designer-sites-apps)

Referência visual pronta: `design/mobile/telas.html` (9 telas, claro e escuro) e `design/mobile/SISTEMA.md`
(tokens de cor com as chaves do `Colors.xaml`, tipo, medidas, padrões de toque). **Implementação segue esses dois arquivos.**

Navegação: `Shell` com barra inferior de 3 abas — **Início · Arquivos · Ferramentas** — e o **Visualizador** abrindo por cima.

| Tela | Conteúdo |
|---|---|
| Início | Abrir PDF (botão grande), recentes com miniatura, estrela, "escanear com a câmera", criar PDF em branco. |
| Visualizador | Páginas rolando na vertical, zoom com dois dedos, barra superior (voltar, nome, pesquisar, mais), barra inferior de **modos**: Ler · Comentar · Editar · Assinar · Organizar. Cada modo troca a barra de ferramentas. Desfazer/Refazer sempre à mão. Miniaturas por gaveta. |
| Comentar | Realçar/sublinhar/riscar (arrastar sobre o texto, alças de seleção), caneta, formas, seta, caixa de texto, nota, carimbos; tocar seleciona; segurar e arrastar move; folha inferior com cor/espessura/excluir. |
| Editar | Adicionar texto, imagem (galeria/câmera), link, anexo, marca d'água, cabeçalho/rodapé/numeração, fundo, editar texto existente (tocar no bloco → caixa de edição), fontes. |
| Assinar/Proteger | Assinatura digital (.pfx), criar certificado, propriedades da assinatura, senha (pôr/tirar), tarja, achatar, campo de assinatura. |
| Organizar | Grade de miniaturas: segurar e arrastar para reordenar; girar, excluir, extrair, inserir, recortar, redimensionar; juntar e dividir. |
| Ferramentas | Converter (PDF→imagem, imagem→PDF, PDF→Word), comprimir, OCR, ler em voz alta, imprimir, propriedades, marcadores, **lote**. |
| Configurações | Tema (segue o sistema), fontes baixadas, sobre/licenças. |

Atalhos de teclado e botão direito do PC viram: botões visíveis, **toque longo** (menu de contexto) e folhas inferiores.

---

## 6. Etapas (cada uma: spec do Opus → código do Sonnet → revisão do Opus → teste no emulador → commit)

| Etapa | Entrega | Como verificar |
|---|---|---|
| **M0** | Mudanças do Core (seção 4) + testes | 354 testes antigos + novos passam no PC |
| **D** | Sistema visual e telas desenhadas (skill designer) | Telas aprovadas pelo usuário |
| **M1** | Projeto `PDFStudio.Mobile`; abrir PDF (seletor e "Abrir com"), páginas rolando, zoom, senha | Abrir PDFs de teste no emulador, incluindo com senha |
| M2 | Miniaturas, ir para página, recentes, estrela, abrir na última página | Emulador |
| M3 | Fontes no aparelho (gêmeas extraídas + `/system/fonts` + Google Fonts + adicionar fonte) | Texto gravado aparece certo num leitor externo |
| M4 | Pesquisar, copiar texto, marcadores, propriedades | Emulador |
| M5 | Senha (pôr/tirar), destravar PDF protegido (mesma regra do PC) | Emulador + testes do Core |
| M6 | Organizar páginas, juntar e dividir | Emulador |
| M7 | Comentários (realce → caneta → formas → texto → nota → carimbos), mover/redimensionar/excluir/cor, desfazer | Emulador; PDF salvo abre certo no PC |
| M8 | Imagem→PDF com câmera, PDF→imagem, PDF→Word, comprimir | Emulador |
| M9 | Assinatura .pfx, criar certificado, propriedades da assinatura | Emulador (criptografia muda por plataforma: testar de verdade) |
| M10 | Compartilhar e imprimir | Emulador (impressão para "Salvar como PDF") |
| M11 | Ler em voz alta | Emulador |
| M12 | OCR (Tesseract — pedir OK da licença antes) | Emulador |
| M13 | Editar: texto, imagem, link, anexo, marca d'água, cabeçalho/rodapé, fundo | Emulador |
| M14 | Editar texto existente / Editar tudo (adaptado ao toque) | Emulador |
| M15 | Tarja, achatar, campo de assinatura | Emulador |
| M16 | Lote (todas as ações do PC) | Emulador |

---

## 7. Regras para quem programa

- Ler este documento e o spec da etapa antes de começar. Dúvida de comportamento ⇒ copiar o do app do PC (`PDFStudio/Pages/...`).
- Não mudar comportamento do Core fora do que o spec pede. Toda mudança no Core vem com teste.
- `dotnet test PDFStudio.Tests` tem de passar inteiro antes de entregar.
- Não adicionar pacote NuGet sem estar no spec.
- Não commitar: quem commita é o Opus depois da revisão.
- Mensagens de erro claras em português para o usuário (nunca a mensagem crua da exceção).
