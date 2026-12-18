# Onda 2 do app Android — três frentes em paralelo

Base: `main` com o commit da semente da onda 2 (o que traz `Services/ViewerModes.cs` e `Services/Resultados.cs`) ou depois.
Leia antes: `MOBILE-ARQUITETURA.md`, `design/mobile/SISTEMA.md`, `design/mobile/telas.html` (telas Comentar e Organizar),
e `docs/mobile/onda1.md` — **as regras comuns 1 a 11 da onda 1 valem aqui iguais**, com duas mudanças:

- A regra 1 confere o commit da semente da onda 2 (não mais `f5bc45f`).
- Testes do Core hoje: **523 aprovados**.

Comportamento em dúvida ⇒ copie o do programa do PC (`PDFStudio/Pages/...`, citado em cada frente). O texto e as
mensagens da interface podem ser os mesmos do PC, adaptados ao toque.

## O que já existe e você deve usar

- **Alterar o PDF:** `host.ApplyAsync((entrada, saida) => FuncaoDoCore(entrada, ..., saida), "Nome do passo")`. Roda
  fora da tela, recarrega mantendo a página, vira um passo de desfazer/refazer, avisa sobre assinatura/restrição na
  primeira alteração e mostra o erro. **Nunca grave direto em `CurrentFile`.** Leitura (listar comentários, palavras)
  usa `host.CurrentFile`, que muda depois de cada alteração — releia depois de `ApplyAsync`.
- **Modos da barra inferior:** `ViewerModes.Add(new ViewerMode("Organizar", host => ...))` liga o botão daquele modo.
- **Arquivos criados por ferramentas:** `Resultados.NovaPastaDeTrabalho()`, `Resultados.SalvarComoAsync`,
  `Resultados.SalvarNaPastaAsync` (vários arquivos numa pasta escolhida), `Resultados.GuardarNaBibliotecaAsync`
  (PDF novo entra em Início/Arquivos; depois `Navegacao.AbrirVisualizadorAsync(caminho)` abre).
- **Escolher PDF do aparelho:** `IFileService.PickPdfAsync()` (cópia local legível; PDF com senha ainda não é
  destravado aqui — se a função do Core falhar por senha, mostre "Este PDF tem senha. Abra-o no PDF Studio primeiro.").
- **Miniaturas:** a fábrica `Func<IPageRenderer>` (injeção de dependência) cria um renderer próprio; veja como
  `Services/Biblioteca/Miniaturas.cs` faz. Feche/descarte o renderer ao sair da tela.
- Menu ⋮: `ViewerActions.Add(...)`. Ordem nesta onda: Comprimir 50, Converter em imagens 51, Converter em Word 52,
  Juntar com outro PDF 60, Dividir 61.

## Frente D — Comentar (emulador `emulator-5554`)

**Arquivos da frente:** pasta nova `Comentar/`, `Frentes/FrenteComentar.cs`, e (nesta onda passam a ser seus)
`Pages/ViewerPage.xaml(.cs)`, `Controls/PageView.cs`, `Controls/PageItem.cs`, `Controls/ZoomLayer.cs`. Pode acrescentar
membros em `IViewerHost` (sem mudar os que existem). Referência no PC: `ViewerPage.Annotations.cs`,
`ViewerPage.MoveComments.cs`, `ViewerPage.CommentsPanel.cs`, `ViewerPage.ContextMenus.cs`, `ViewerPage.Copy.cs`;
Core: `PdfAnnotations*.cs`, `PdfTextLayout.cs`.

1. **Modo Comentar:** `ViewerModes.Add("Comentar")`. Entrar troca a barra de modos por uma **barra de ferramentas**
   (tela Comentar de `telas.html`) com: Selecionar, Realçar, Sublinhar, Riscar, Caneta, Formas (retângulo, elipse,
   linha, seta), Texto, Nota, Carimbo, e "Concluído" para voltar ao modo Ler. Cor e espessura da ferramenta numa folha
   inferior (as mesmas cores do PC). A ferramenta escolhida fica marcada.
2. **Camada sobre a página (D8 da arquitetura):** um `GraphicsView` por página (e no modo zoom) que desenha o traço em
   andamento e a seleção, recebendo o toque. Toda conversão "ponto do PDF ⇄ pixel da tela" num só lugar
   (`Comentar/PageViewport.cs` ou parecido), levando em conta tamanho da página, rotação (`/Rotate`) e o recorte
   (CropBox) — confira no Core em que unidade e origem vêm as caixas. **Rolagem × desenho:** com Selecionar/Texto/Nota/
   Carimbo, um dedo rola a lista e toque curto age; com Realçar/Sublinhar/Riscar/Caneta/Formas, um dedo desenha e
   **dois dedos rolam** (ou, se isso não for confiável no Android, a ferramenta de desenho trava a rolagem e a pessoa
   rola com o modo Ler/Selecionar — explique a escolha no relatório). Teste de verdade no emulador.
3. **Realçar / Sublinhar / Riscar:** arrastar sobre o texto seleciona palavras (`PdfTextLayout`), mostra a seleção
   enquanto arrasta, e ao soltar grava com `PdfAnnotations.AddTextMarkup` (uma caixa por linha). Sem texto na página:
   aviso "Esta página não tem texto para marcar (pode ser uma imagem escaneada)."
4. **Caneta:** traços com `AddInk` (vários traços até trocar de ferramenta ou tocar "Concluído" geram um comentário só,
   como no PC — confira). **Formas/linha/seta:** arrastar desenha, soltar grava (`AddShape`/`AddLine`).
   **Texto:** tocar abre uma folha para digitar; grava com `AddTextBox`. **Nota:** tocar abre a folha; `AddNote`.
   **Carimbo:** folha com os modelos do PC (`StampDesign`), tocar na página põe o carimbo centrado ali (`AddStamp`).
   Autor = o mesmo padrão do PC (confira de onde vem).
5. **Selecionar e editar:** tocar num comentário (`PdfAnnotations.List`) seleciona (contorno e alças). Arrastar move;
   alças redimensionam (`CanMove`/`CanResize`, `MoveResize`). Folha do selecionado: cor (`SetColor`), texto
   (`SetContents`, para nota/caixa de texto), Excluir (`Delete`). Toque longo no comentário abre a mesma folha.
6. **Copiar texto (resto do M4):** no modo Ler, toque longo numa palavra seleciona; alças nas pontas estendem; botão
   "Copiar" (`Clipboard.SetTextAsync`) e aviso "Texto copiado".
7. **Lista de comentários:** item "Comentários" no ⋮ (ordem 41) — lista por página, tocar leva à página e seleciona.
8. **Tudo passa por `host.ApplyAsync`** (um passo de desfazer por comentário criado/alterado). Depois de cada
   alteração a seleção é refeita pelo índice que o Core devolver/indicar, ou some.
9. Conferir que o PDF salvo abre certo fora do app: puxe o arquivo salvo com `adb pull` e confira com o Core no PC
   (`PdfAnnotations.List`) ou abra no PDF Studio do Windows **sem fechar nem mexer no programa que estiver aberto**
   (se precisar dele, peça no relatório).

## Frente E — Organizar, juntar e dividir (emulador `emulator-5556`)

**Arquivos da frente:** pasta nova `Organizar/`, `Frentes/FrenteOrganizar.cs`. Referência no PC: `OrganizePage.xaml(.cs)`,
`MergeSplitPage.xaml(.cs)`, `ViewerPage.PageTools.cs`; Core: `PdfOperations*.cs`, `PageEdit.cs`, `PageRanges.cs`.

1. **Modo Organizar:** `ViewerModes.Add("Organizar")` abre (modal, `host.Page.Navigation.PushModalAsync`) uma tela com a
   **grade de miniaturas** (tela Organizar de `telas.html`): 2 colunas no retrato, mais em tela larga, número da página,
   rotação refletida na miniatura.
2. **Seleção:** tocar marca/desmarca; barra com "N selecionadas", Selecionar tudo, Limpar. Ações sobre a seleção:
   Girar à esquerda / à direita, Excluir (confirmação; não deixa excluir todas), Extrair (vira PDF novo → folha
   "Abrir / Salvar no aparelho"), Duplicar (`CopyPages`). Inserir: páginas em branco (tamanho como o da página vizinha ou
   da lista `BlankPageSizes`) e páginas de outro PDF (`InsertPagesFromPdf`), na posição escolhida.
   Recortar margens e Redimensionar (`CropPages`/`RemoveCrop`/`ResizePages`) com os mesmos campos do PC, em cm.
3. **Reordenar:** segurar e arrastar uma miniatura (ou setas "mover para antes/depois" se arrastar não ficar confiável —
   teste no emulador e diga no relatório). Grava com `MovePage` ou `Reorganize`.
4. Cada ação = `host.ApplyAsync(...)` (um passo de desfazer) e a grade se atualiza; desfazer/refazer também na barra
   da tela de organizar. "Concluído" fecha e o visualizador mostra o documento novo na página que estava.
5. **Juntar com outro PDF** (⋮ 60 e na tela de organizar): escolher um ou mais PDFs, ordem, e inserir no fim do atual
   (`InsertPagesFromPdf`, um passo de desfazer). **Dividir** (⋮ 61): a cada página / por intervalos ("1-3, 4-6") /
   extrair seleção; arquivos gerados na pasta de trabalho, depois "Salvar numa pasta" (`Resultados.SalvarNaPastaAsync`)
   ou "Guardar no app" (cada um na biblioteca). Nomes como o PC (`contrato (1-3).pdf` etc., confira).
6. Para a aba Ferramentas (outra frente edita a tela): deixe `public static Task JuntarArquivosAsync(Page origem)`
   (escolhe vários PDFs, ordena, `PdfOperations.Merge`, guarda na biblioteca e abre) e
   `public static Task DividirArquivoAsync(Page origem)` (escolhe um PDF e segue o fluxo de dividir) numa classe
   `Organizar/FerramentasOrganizar.cs`. O engenheiro liga os botões depois.
7. Documento grande: miniaturas carregadas sob demanda (só as visíveis), sem travar a tela.

## Frente F — Converter e comprimir (emulador `emulator-5558`)

**Arquivos da frente:** pasta nova `Converter/`, `Frentes/FrenteConverter.cs`, `Pages/FerramentasPage.xaml(.cs)`
(passa a ser sua). Pode acrescentar recursos em `Platforms/Android/` (ex.: `FileProvider` para a câmera) — e o
`AndroidManifest.xml` se precisar (permissão de câmera **só** se usar a câmera direto; prefira `MediaPicker`, que não
precisa). Referência no PC: `ViewerPage.Compress.cs`, `ViewerPage.ToImage.cs`, `ViewerPage.ToWord.cs`, a parte
"Imagens em PDF" do PC; Core: `PdfCompressor.cs`, `ImagesToPdf.cs`, `PdfToWord.cs`, `PageImages.cs`.

1. **Comprimir** (⋮ 50 e Ferramentas): níveis do Core (`CompressLevel`), mostra antes × depois ("4,2 MB → 1,1 MB,
   74% menor"). Opções: aplicar ao documento aberto (`host.ApplyAsync`, um passo de desfazer) ou salvar como novo
   arquivo. Se não ficou menor, diga isso e não troque nada.
2. **PDF → imagens** (⋮ 51 e Ferramentas): páginas (todas / atual / intervalo com `PageRanges`), PNG ou JPEG, resolução
   (`PageImages` dá os tamanhos); desenhar com um `IPageRenderer` próprio na largura pedida; nomes com
   `PageImages.FileName`; salvar: uma imagem → `SalvarComoAsync`; várias → `SalvarNaPastaAsync`; ou compartilhar.
   Barra de progresso e Cancelar.
3. **PDF → Word** (⋮ 52 e Ferramentas): `PdfToWord.Convert` com progresso; salvar com `SalvarComoAsync` (.docx) ou
   compartilhar. Avise quando a página não tem texto (como o PC faz com o resultado).
4. **Imagens → PDF** (Ferramentas, e o "Escanear com a câmera" do Início se houver — se o botão for de outro arquivo,
   deixe `public static Task CriarDeImagensAsync(Page origem, bool camera)` em `Converter/` e avise): escolher fotos da
   galeria (várias) e/ou tirar com a câmera (`MediaPicker`), lista com miniaturas para reordenar e tirar,
   tamanho da página e margem (`ImagePageSize`, `ImageMargin`), girar pela EXIF (`ExifRotation`), criar com
   `ImagesToPdf.Create`, guardar na biblioteca e abrir. No emulador a câmera é simulada — teste com ela e com a galeria
   (ponha imagens de teste com `adb push` em `/sdcard/Pictures/` e rode o media scanner).
5. **Aba Ferramentas:** ligue Comprimir, Converter (os três) e Imagens em PDF. Ferramenta que precisa de documento pede
   o PDF com `PickPdfAsync` e roda sobre a cópia (sem `host`: o resultado vira arquivo novo). Juntar/Dividir: deixe os
   botões chamando `Organizar.FerramentasOrganizar.JuntarArquivosAsync` / `DividirArquivoAsync` **só se** a classe
   existir no seu código-base; senão mantenha o aviso e anote.
6. Toda conversão roda fora da tela principal, com progresso, Cancelar quando o Core aceitar, e mensagem clara se
   falhar (nunca a mensagem crua da exceção).
