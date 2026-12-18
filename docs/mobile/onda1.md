# Onda 1 do app Android — três frentes em paralelo

Base: `main` no commit `f5bc45f` ou depois (M0, M1, Core pronto para Android, pontos de encaixe).
Leia antes: `MOBILE-ARQUITETURA.md`, `design/mobile/SISTEMA.md`, as telas em `design/mobile/telas.html`, e as convenções do
`docs/mobile/M1-spec.md` (seções de projeto, tema, ícones e plano de teste valem aqui também).

## Regras comuns (todas as frentes)

1. **Primeiro passo:** `git rebase main` na sua cópia isolada e conferir com `git log --oneline -3` que `f5bc45f`
   (ou mais novo) está na história. A cópia isolada costuma nascer de um commit antigo.
2. **Só edite os arquivos da sua frente** (tabela abaixo). Se precisar de algo num arquivo de outra frente ou num ponto
   de encaixe, **não edite**: anote no relatório o que precisa e por quê. A exceção está em cada frente.
3. **Pontos de encaixe** (não mude o que já existe; acrescentar é permitido só onde a frente diz):
   - `Services/IViewerHost.cs` — o que o visualizador oferece (arquivo, páginas, ir para página, painel, aviso).
   - `Services/ViewerActions.cs` — `ViewerActions.Add(...)` põe uma entrada no menu ⋮; `DocumentOpened`/`DocumentClosed`.
   - `Services/ActivityResults.cs` — `StartAsync(intent)` para telas do sistema (abrir/criar documento etc.).
   - `Frentes/Frente*.cs` — cada frente registra serviços, rotas e ações **só no seu arquivo**.
   - `IFileService` e `AndroidFileService` são `partial`: cada frente cria `IFileService.<Parte>.cs` e
     `AndroidFileService.<Parte>.cs` para os seus membros.
   - `Controls/IconData.cs` já tem todos os ícones de `telas.html` (nomes com `_` no lugar de `-`, ex.: `seta_dir`).
4. Sem pacote NuGet novo. PDFsharp fica em 6.2.4. Toda lógica de PDF vem do `PDFStudio.Core`; o app só chama.
   Mudança no Core só se for indispensável, pequena, com teste em `PDFStudio.Tests`, e rodando
   `dotnet test PDFStudio.Tests/PDFStudio.Tests.csproj -p:Platform=x64` (hoje: 523 aprovados).
5. Interface em português do Brasil, texto do ponto de vista de quem usa, botões dizendo o que acontece. Cores só por
   `{t:Tema Chave}` / `Colors.xaml`, estilos de `Styles.xaml`, ícones por `<c:Icone Nome="..." Cor="..."/>`, alvos de
   toque de 48 dp, nada de botão falso (o que não funciona ainda mostra "Chega numa próxima versão.").
6. Nada de documento pessoal do usuário em teste. Use os PDFs gerados do M1 (cópia em
   `C:\Users\gilma\AppData\Local\Temp\claude\341504fd233bd0d9\dfe2016e-3e9d-4914-a9df-68ab7ca4a2d0\scratchpad\m1\*.pdf`;
   o gerador está em `...\m1\gen\`) ou gere outros na sua pasta de rascunho.
7. **Cada frente tem o seu emulador** (já ligado). Compile e instale só nele:
   `dotnet build PDFStudio.Mobile/PDFStudio.Mobile.csproj -f net10.0-android -t:Install -p:AdbTarget="-s <serial>"`
   (só `ANDROID_SERIAL` não basta: compila mas não instala no emulador escolhido)
   e use `adb -s <serial> ...` em todo comando. `adb` está em `C:\Users\gilma\AppData\Local\Android\Sdk\platform-tools\adb.exe`.
   No Git Bash use `export MSYS_NO_PATHCONV=1` antes de comandos `adb` com caminhos `/data/...` ou `/sdcard/...`.
   Não desligue nem reinicie os emuladores; não mexa nos outros dois.
8. Gancho de teste já existente (só em DEBUG): `adb -s <serial> shell am start -n io.github.gil1513.pdfstudio/io.github.gil1513.pdfstudio.MainActivity --es debug_open_path <caminho dentro de /data/user/0/io.github.gil1513.pdfstudio/files/>`.
   Para pôr PDFs lá: `adb push x.pdf /data/local/tmp/` e `adb shell run-as io.github.gil1513.pdfstudio cp /data/local/tmp/x.pdf files/teste/`.
9. Verifique de verdade: build sem avisos novos do projeto Mobile, e capturas de tela no emulador de cada item, claro e
   escuro (`adb shell cmd uimode night yes|no`). Guarde as capturas na sua pasta de rascunho e cite os caminhos.
10. Ao terminar: commit **na sua branch** (dentro da cópia isolada), mensagem em português descrevendo o que mudou,
    **sem** linha Co-Authored-By e sem mencionar IA. Não faça push. Não toque no checkout principal.
11. Relatório final: o que foi feito, decisões, bugs achados, resultado de cada item com a captura, e uma seção
    "Não testado" honesta.

## Ordem do menu ⋮

Salvar 10 · Salvar uma cópia 11 · Compartilhar 20 · Imprimir 21 · Ouvir 30 · Marcadores 40 · Propriedades 90.

## Frente A — documento editável e pesquisa (emulador `emulator-5554`)

**Arquivos da frente:** `Pages/ViewerPage.xaml(.cs)`, `Controls/PageView.cs`, `Controls/PageItem.cs`,
`Controls/ZoomLayer.cs`, `Services/AndroidPageRenderer.cs`, `Services/IPageRenderer.cs`, `Services/DocumentPreparer.cs`,
pasta nova `Services/Documento/`, `IFileService.Salvar.cs`, `AndroidFileService.Salvar.cs`, `Frentes/FrenteDocumento.cs`.
Pode **acrescentar** membros em `IViewerHost` (sem mudar os que existem).

1. **Documento editável (M1.5).** Um serviço em `Services/Documento/` sobre o `WorkingCopy` do Core, criado a partir do
   arquivo legível (`CurrentFile`). Acrescente em `IViewerHost`:
   `Task ApplyAsync(Action<string,string> operation, string label)` (roda a operação do Core fora da tela principal,
   recarrega o renderer mantendo a página, mostra erro claro se falhar), `bool HasChanges`, `Task UndoAsync()`,
   `Task RedoAsync()`. É por aqui que todas as frentes futuras (comentar, organizar, editar, assinar) vão alterar o PDF.
2. **Desfazer/refazer** na barra superior (ícones `desfazer`/`refazer`), visíveis só quando há alterações, desabilitados
   quando não há o que desfazer/refazer.
3. **Salvar** (⋮ "Salvar", ordem 10) e **Salvar uma cópia** (⋮, ordem 11):
   - Salvar: se `IFileService.OriginOf(OriginalPath)` existe e aceita escrita (`ContentResolver.OpenOutputStream(uri, "wt")`),
     grava de volta lá e atualiza a cópia local; senão, cai em "Salvar uma cópia".
   - Salvar uma cópia: `ACTION_CREATE_DOCUMENT` (tipo application/pdf, nome sugerido = nome atual) via `ActivityResults`.
   - Aviso curto ao terminar ("Salvo em contrato.pdf").
   - PDF que abriu **com senha**: ao salvar, proteger de novo com a mesma senha (guardada só na memória enquanto o
     documento está aberto; use a função de senha do Core). Se não der, perguntar antes de salvar sem senha.
   - PDF **restrito** aberto pela cópia legível e PDF **assinado** (`DocumentPropertiesService.HasSignatures`): avisar na
     primeira alteração que as restrições/assinatura deixam de valer, como no programa do PC.
4. **Sair com alterações** (voltar da barra ou do Android): folha "Salvar alterações?" com Salvar / Descartar / Cancelar.
5. Para testar sem as ferramentas de edição (que vêm nas próximas ondas): uma ação **só em DEBUG** no ⋮, rotulada
   "Teste: girar página", que gira a página atual com a função do Core. Ela fica atrás de `#if DEBUG`.
6. **Pesquisar (M4):** ícone `busca` na barra superior abre um campo no lugar do título; `PdfSearch.Find` no
   `CurrentFile` em segundo plano (cancelável a cada tecla, com pequena espera); contador "3 de 17"; anterior/próximo;
   destaque dos resultados nas páginas (e no modo zoom) na cor de destaque do tema; resultado atual mais forte e
   levado à tela. Opções (diferenciar maiúsculas, palavra inteira, diferenciar acentos) num menu do campo. Confira no
   Core em que unidade e origem vêm as caixas (`SearchBox`) antes de converter para a tela; nenhum resultado →
   "Nada encontrado". Voltar do Android fecha a pesquisa primeiro.

## Frente B — Início, recentes, biblioteca e aba Arquivos (emulador `emulator-5556`)

**Arquivos da frente:** `Pages/InicioPage.xaml(.cs)`, `Pages/ArquivosPage.*` (troque a provisória por uma tela de
verdade), pasta nova `Services/Biblioteca/`, `Services/AndroidFileService.cs`, `IFileService.Biblioteca.cs`,
`AndroidFileService.Biblioteca.cs`, `Frentes/FrenteInicio.cs`. Pode mudar a assinatura de `PickPdfAsync` se precisar.

1. **Documentos que ficam:** as cópias dos arquivos abertos saem do cache (que o Android apaga) para
   `FileSystem.AppDataDirectory/documentos/<id>/<nome>.pdf`. A limpeza de início apaga só cópias que não estão nos
   recentes e têm mais de 7 dias. Remover dos recentes apaga a cópia local.
2. **Abrir do aparelho com permissão que dura:** troque o `FilePicker` por `ACTION_OPEN_DOCUMENT` (application/pdf) via
   `ActivityResults`, com `TakePersistableUriPermission` (leitura e, se concedida, escrita). Registre a origem com
   `AndroidFileService.RegistrarOrigem` **e** guarde-a (arquivo seu em `Services/Biblioteca/`) para recolocar ao abrir
   o app de novo — é isso que deixa o "Salvar" da frente A gravar de volta no arquivo original.
   O "Abrir com" também entra nos recentes.
3. **Recentes no Início** (veja a tela Início de `telas.html`): `RecentFilesStore` do Core em
   `AppDataDirectory/recentes.json`; miniatura da página 1 (um renderer próprio pela fábrica `Func<IPageRenderer>`,
   largura pequena, PNG guardado em cache por caminho+data de modificação), nome, quando foi aberto ("Hoje, 10:42",
   "Ontem", data), estrela para favoritar (favoritos primeiro), toque abre **na última página lida**, toque longo abre
   menu: Favoritar/Desfavoritar, Compartilhar (`Share.RequestAsync` com o arquivo e o nome original), Remover da lista.
   Estado vazio igual ao do M1. Arquivo que sumiu: some da lista com aviso, sem travar.
4. **Última página lida:** ouça `ViewerActions.DocumentOpened` e o `CurrentPageChanged` do documento aberto e grave
   com `SetLastPage`; ao abrir dos recentes use `Navegacao.AbrirVisualizadorAsync(caminho, ultimaPagina)`
   (o parâmetro é base 0; o Core guarda base 1). Pare de ouvir em `DocumentClosed`.
5. **Aba Arquivos:** biblioteca completa (todos os documentos do app), busca pelo nome, ordenar por nome / data /
   tamanho, o mesmo menu de toque longo, e um botão "Abrir do aparelho".

## Frente C — ações do visualizador, Configurações e Ferramentas (emulador `emulator-5558`)

**Arquivos da frente:** `Frentes/FrenteRecursos.cs`, pasta nova `Recursos/`, `Pages/ConfiguracoesPage.*`,
`Pages/FerramentasPage.*` (troque as provisórias por telas de verdade), `Platforms/Android/AndroidManifest.xml`,
recursos novos em `Platforms/Android/Resources/`.

1. **Propriedades** (⋮, ordem 90): folha ou tela com `DocumentPropertiesService.Read(host.CurrentFile)` — título,
   autor, assunto, palavras-chave, programa que criou, datas, nº de páginas, tamanho da página em cm, tamanho do
   arquivo (do `OriginalPath`), versão do PDF, proteção e assinaturas. Só leitura nesta onda.
2. **Marcadores** (⋮, ordem 40): árvore de `PdfBookmarks.List(host.CurrentFile)` com recuo por nível; tocar leva à
   página (confira no Core se `Bookmark.Page` é base 0 ou 1). Sem marcadores: "Este PDF não tem marcadores."
3. **Compartilhar** (⋮, ordem 20): `Share.RequestAsync` com `host.OriginalPath`, copiado antes para
   `cache/compartilhar/` com o nome que a pessoa conhece (`DisplayName`).
4. **Imprimir** (⋮, ordem 21): `PrintManager` do Android com um `PrintDocumentAdapter` que entrega o `CurrentFile`;
   nome do trabalho = `DisplayName`.
5. **Ouvir** (⋮, ordem 30): leitura em voz alta com `TextToSpeech` do MAUI em português, trechos de
   `ReadAloud.Chunks(PdfTextLayout.AllWords(host.CurrentFile), host.CurrentPage)`; uma barra no
   `host.ShowPanel(...)` com tocar/pausar, parar, trecho anterior/seguinte e a página; acompanha a página com
   `GoToPageAsync`; para sozinho em `DocumentClosed`. PDF sem texto: "Este PDF não tem texto para ler (pode ser
   uma imagem escaneada)."
6. **Configurações** (veja a tela em `telas.html` e as opções do programa do PC em `PDFStudio/`): tema
   Automático/Claro/Escuro (guardado em `Preferences`, aplicado na hora); fontes — quantas famílias há, lista, e
   "Adicionar fonte" (.ttf/.otf pelo seletor, copiada para a pasta de fontes do app e registrada pelo Core, depois
   `PdfFonts.Forget()`); baixar do Google Fontes se o Core já faz isso (aí acrescente a permissão INTERNET no manifesto
   e trate falta de rede com mensagem clara); Sobre (versão e licenças: PDFsharp MIT, PdfPig Apache 2.0, fontes
   Liberation/Carlito/Caladea OFL, ícones Lucide ISC). Opções do PC que não fazem sentido no Android: liste no relatório.
7. **Ferramentas** (aba): a grade de ferramentas da tela Ferramentas de `telas.html`; o que ainda não existe abre o
   aviso "Chega numa próxima versão." Ferramenta que precisa de um documento pede para escolher um PDF primeiro
   (pode usar `IFileService.PickPdfAsync`).
