# Onda 3 do app Android — três frentes em paralelo

Base: `main` com o commit da semente da onda 3 (o que traz `Comentar/SessaoComentario.Escolha.cs`) ou depois.
Leia antes: `MOBILE-ARQUITETURA.md`, `design/mobile/SISTEMA.md`, `design/mobile/telas.html` (telas Editar e
Assinar/Proteger), `docs/mobile/onda1.md` (as **regras comuns 1 a 11 valem iguais**) e `docs/mobile/onda2.md` (seção
"O que já existe e você deve usar" — `host.ApplyAsync`, `ViewerModes`, `Resultados`, menu ⋮).

Mudanças nas regras comuns:
- Regra 1: confira o commit da semente da onda 3 (não mais `f5bc45f`).
- Testes do Core hoje: **525 aprovados**.

Comportamento em dúvida ⇒ copie o do programa do PC (`PDFStudio/Pages/...`, citado em cada frente).
Atalhos de teclado e botão direito do PC viram botões visíveis, toque longo e folhas inferiores.

## O que já existe (novo nesta onda)

- **Escolher na página:** `await host.Comentarios.EscolherPontoAsync("Toque onde o texto deve ficar.")` e
  `await host.Comentarios.EscolherAreaAsync("Arraste para marcar a área.")` devolvem `EscolhaNaPagina?`
  (`Pagina` base 0, `Area`/`Ponto` em pontos do PDF, no sistema das funções de `PdfAnnotations`: origem no canto de cima,
  à esquerda, da página como aparece). null = a pessoa cancelou. Enquanto escolhe, uma barra no alto mostra a dica e
  "Cancelar"; dois dedos rolam. **Confira no Core** se a função que você chama usa o mesmo sistema (origem em cima ×
  embaixo, rotação da página) e converta num lugar só se não usar — teste numa página girada (página 3 de
  `a-12-paginas.pdf` está girada 90°) e numa com recorte.
- **Barra de ferramentas do modo:** `host.ShowToolbar(view)` troca a barra de modos pela sua (null devolve);
  `host.ShowSheet(view, aoFechar)` abre folha inferior; `host.ShowFloatingBar(view)`; `host.BackHandler` trata o
  "voltar". Veja como `Comentar/BarraComentar.cs` e `Comentar/Interface.cs` fazem e siga o mesmo visual.
- **Cópia de exibição:** o `PdfRenderer` do Android não desenha anotações; o visualizador mostra uma cópia achatada
  (`Comentar/CopiaDeExibicao.cs`). Hoje ela achata só comentários.
- Ordem nova no ⋮: Proteger com senha 70, Tirar a senha 71, Assinaturas 72, Anexos 45.

## Frente G — Editar (emulador `emulator-5554`)

**Arquivos da frente:** pasta nova `Editar/`, `Frentes/FrenteEditar.cs` (já criado e registrado). Referência no PC: `ViewerPage.PageContent.cs`, `ViewerPage.EditAll.cs`, `ViewerPage.Links.cs`,
`ViewerPage.Attachments.cs`, `ViewerPage.Watermark.cs`, `ViewerPage.HeaderFooter.cs`, `ViewerPage.Background.cs`,
`ViewerPage.Fonts.cs`; Core: `PdfPageContent.cs`, `PdfTextEditor.cs`, `PdfContentBlocks.cs`, `PdfAnnotations.Links.cs`,
`PdfAttachments.cs`, `PdfWatermark.cs`, `PdfHeaderFooter.cs`, `PdfBackground.cs`, `PdfBlockGuides.cs`.

1. **Modo Editar:** `ViewerModes.Add("Editar")` troca a barra de modos por uma barra de ferramentas (tela Editar de
   `telas.html`): Texto, Imagem, Editar texto, Link, e "Mais" (Marca d'água, Cabeçalho e rodapé, Fundo, Anexos),
   "Concluído" volta ao Ler.
2. **Adicionar texto** (`PdfPageContent.AddText`): escolher ponto → folha com o texto (várias linhas), fonte (lista de
   famílias do app, `CanUseFont`), tamanho, cor, negrito/itálico. Prévia do tamanho com `MeasureText`.
3. **Adicionar imagem** (`AddImage`): galeria ou câmera (reaproveite `Converter/CameraAndroid.cs` e
   `Converter/ImagensAndroid.cs` sem mudá-los; se precisar de algo novo, copie para `Editar/` e avise), depois escolher a
   área (ou um ponto, com o tamanho natural limitado à página e proporção mantida).
4. **Editar texto existente (M14):** tocar num bloco de texto (`PdfContentBlocks.Detect`) mostra o contorno dele; folha
   com o texto para trocar (`PdfTextEditor.Replace`, mantendo a fonte quando der), Excluir (`Delete`) e Mover
   (arrastar o bloco selecionado → `Move`). Mostre os contornos dos blocos da página enquanto a ferramenta está ativa
   (como as guias do PC, `PdfBlockGuides`). Mensagem clara quando a fonte do PDF não permite trocar o texto (o PC tem a
   regra — copie).
   **Pedido do usuário — igual ao programa do PC (`ViewerPage.EditAll.cs`):** o texto trocado sai com **a mesma fonte,
   tamanho, cor, negrito/itálico, linha de base e espaço entre linhas** do original (é o que `PdfTextEditor.Replace` faz
   com `fontFamily = null`; não force outra fonte). A folha de edição mostra a fonte, o tamanho e a cor detectados
   (`ContentBlock.FontFamily/FontSize/Color/Bold/Italic`) e só troca algo se a pessoa mudar ali. Se a fonte original não
   está no app: avise antes ("Esta fonte não está no app; o texto vai sair em X") com o atalho para baixá-la (item 9) e,
   depois de baixar, troque com a fonte certa. Use `TextEditResult` para avisar quando foi preciso cobrir o texto antigo
   com branco. Traga também o que o modo "Editar tudo" do PC tem e faz sentido no toque: selecionar vários blocos,
   Apagar, Copiar, Separar linhas (`SplitLines`), mover blocos (inclusive para outra página, `MoveToPage`). Confira o
   resultado com `adb pull` + `PdfContentBlocks.Detect` no PC: a fonte, o tamanho e a cor do bloco novo têm de bater
   com os do original.
5. **Link** (`AddLink`): escolher área → folha "Endereço da web" ou "Página deste documento"; `NormalizeUrl`. Tocar num
   link no modo Ler **não** abre nada nesta onda (anote no relatório se for fácil).
6. **Marca d'água, Cabeçalho e rodapé (com numeração), Fundo:** telas/folhas com as opções do PC (`WatermarkOptions`,
   `HeaderFooterOptions`, `BackgroundOptions`), intervalo de páginas (`PageRanges`), e "Remover" quando o documento já
   tem (`Count`/`Remove`).
7. **Anexos** (⋮ 45 e "Mais"): lista (`PdfAttachments.List`), Adicionar (seletor de qualquer arquivo via
   `ActivityResults` + `ACTION_OPEN_DOCUMENT`), Salvar no aparelho (`Resultados.SalvarComoAsync`), Remover. Abrir um
   anexo: só os seguros (`IsRisky` → recusar com mensagem), compartilhando-o para outro app.
8. Tudo por `host.ApplyAsync`, um passo de desfazer por ação.
9. **Fontes do documento** (pedido do usuário; ⋮ "Fontes do documento", ordem 46, e em "Mais"): como o
   `ViewerPage.Fonts.cs` do PC — listar as fontes que o PDF usa (`PdfDocumentFonts.List`, nome sem o prefixo de subconjunto
   com `StripSubset`), dizendo para cada uma se o app **tem** a fonte ou **vai usar outra** no lugar. Para cada fonte que
   falta, **oferecer baixar** do Google Fontes (`GoogleFonts.DownloadAsync`, como a tela de Fontes da Configurações já faz
   — reaproveite o jeito de baixar e registrar de `Recursos/FontesPage`, sem editar esse arquivo; depois
   `PdfFonts.Forget()`), e "Baixar todas as que faltam". Fonte que o Google Fontes não tem: dizer isso claramente e
   sugerir "Adicionar fonte" (Configurações). Sem rede: mensagem clara. Ao abrir "Editar texto" (item 4) num bloco cuja
   fonte falta, avisar com um atalho para baixá-la antes de trocar o texto.

## Frente H — Assinar e proteger (emulador `emulator-5556`)

**Arquivos da frente:** pasta nova `Assinar/`, `Frentes/FrenteAssinar.cs` (já criado e registrado), e
`Comentar/CopiaDeExibicao.cs` (passa a ser seu). Referência no PC: `SignPage.xaml(.cs)`, `ViewerPage.Password.cs`,
`ViewerPage.Redact.cs`, `ViewerPage.Flatten.cs`, `ViewerPage.SignFields.cs`; Core: `PdfSigning*.cs`,
`CertificateMaker.cs`, `SignatureReview.cs`, `SignatureRevisions.cs`, `PdfPasswords.cs`, `PdfRedaction.cs`,
`PdfFlatten.cs`, `PdfSignatureFields.cs`.

1. **Mostrar assinaturas e campos:** a cópia de exibição passa a achatar também campos de formulário e a aparência das
   assinaturas visíveis, para que apareçam na tela (só na cópia; o documento de verdade não muda). Confira com um PDF
   assinado gerado por você (assine com o Core no PC num PDF de teste) que a assinatura aparece.
2. **Modo Assinar:** `ViewerModes.Add("Assinar")` troca a barra por: Assinar, Campo de assinatura, Tarja, Achatar,
   Senha, "Concluído".
3. **Assinatura digital (M9):** escolher certificado .pfx do aparelho (seletor, copiado para a pasta do app; lembre o
   último usado em `Preferences`, nunca a senha), senha do certificado, resumo (`InspectCertificate`: nome, validade,
   emissor), motivo/local opcionais, aparência visível (escolher a área na página, ou um campo de assinatura vazio
   existente) ou invisível; `SignAsync`. Assinar **não** é um passo de desfazer comum: o resultado é um arquivo novo
   (pergunte onde salvar, ou salve por cima com o `SaveAsync` do host depois de recarregar — decida e explique). Antes de
   assinar, se houver alterações não salvas, elas entram no arquivo assinado.
   **Criptografia muda por plataforma:** teste de verdade no emulador assinar, e depois confira no PC com o Core
   (`SignatureReview`) que a assinatura é válida.
4. **Criar certificado** (`CertificateMaker.CreatePfx`): nome, e-mail, organização, senha (com `Problem` validando),
   validade; salvar o .pfx no aparelho (`Resultados.SalvarComoAsync`) e já usar.
5. **Assinaturas** (⋮ 72): lista das assinaturas com o resultado da verificação (`SignatureReview.Evaluate`), quem
   assinou, quando, se o documento mudou depois (`SignatureRevisions.Describe`). Mesmos textos do PC.
6. **Senha (M5):** Proteger com senha (⋮ 70: senha de abrir, senha de dono, permissões — `PasswordOptions`) e Tirar a
   senha (⋮ 71, aparece só se o documento abriu com senha). Pelo `host.ApplyAsync`; atenção ao que a Frente A já faz ao
   salvar um PDF que abriu com senha (`Services/Documento/DocumentoEditavel.cs`, não edite — leia e combine: se a pessoa
   tirou a senha, o salvar não pode pôr de volta; se não der sem mexer lá, descreva no relatório o que precisa).
7. **Tarja** (`PdfRedaction.Apply`): escolher áreas (várias, uma por vez, com lista e desfazer da última), cor, aviso de
   que é definitivo e tira o texto de baixo; confirmar e aplicar.
8. **Achatar** (`PdfFlatten.Apply` com as opções do PC e `Count` para dizer quantos há). **Campo de assinatura**
   (`PdfSignatureFields.Add` com área escolhida e `SuggestName`; lista e Remover).

## Frente I — Lote e PDFs com senha nas ferramentas (emulador `emulator-5558`)

**Arquivos da frente:** pasta nova `Lote/`, `Frentes/FrenteLote.cs` (já criado e registrado),
`Pages/FerramentasPage.xaml(.cs)`, e (nesta onda passam a ser seus para o item 2) `Converter/Falhas.cs` e os pontos de
`Converter/*.cs` e `Organizar/FerramentasOrganizar.cs` / `Organizar/JuntarPage.cs` que abrem um PDF escolhido.
Referência no PC: `BatchPage.xaml(.cs)`; Core: `PdfBatch*.cs`, `PdfBatchTools.cs`.

1. **Lote (M16)** — item "Lote" de Ferramentas: escolher vários PDFs (seletor com várias escolhas:
   `ACTION_OPEN_DOCUMENT` + `EXTRA_ALLOW_MULTIPLE` via `ActivityResults`), lista com remover, escolher a ação e as
   opções, rodar com progresso por arquivo e Cancelar, resultado por arquivo (ok / erro claro), e salvar todos numa pasta
   (`Resultados.SalvarNaPastaAsync`) ou guardar no app. Ações: todas as do PC que fazem sentido no celular (comprimir,
   proteger/tirar senha, marca d'água, cabeçalho/rodapé/numeração, numeração Bates, girar, recortar/tirar recorte,
   dividir, juntar, converter em Word, imagens em PDF, tirar páginas em branco, achatar, exportar formulários em CSV,
   copiar renomeando). Assinar em lote: só se `PdfBatchTools.Sign` funcionar no Android — teste; se não, anote. As que
   precisam de impressora ou do Windows: fora, e liste no relatório. Tirar páginas em branco precisa desenhar páginas:
   use um `IPageRenderer` próprio para medir (`InkRatio`).
2. **PDF com senha nas ferramentas:** hoje Comprimir/Converter/Juntar/Dividir a partir de Ferramentas recusam PDF com
   senha ("Abra-o no PDF Studio primeiro"). Faça um ajudante único (`Services/ArquivoComSenha.cs` ou parecido) que
   detecta (`PdfPasswords.Inspect`), pede a senha numa folha (mesmo texto da folha do visualizador) e devolve uma cópia
   legível (`PdfPasswords.Remove` para uma cópia temporária) — e use-o nesses fluxos e no Lote. A cópia some depois.
   Avise que o resultado sai **sem** senha.
3. **Ferramentas:** "Lote" e (se não estiver) a seção do PC que falta; OCR continua "Chega numa próxima versão."
   (depende de uma licença que o usuário ainda vai aprovar).
