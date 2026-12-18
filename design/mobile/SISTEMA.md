# PDF Studio Mobile — sistema visual

Telas de referência: `telas.html` (abrir no navegador; botão "Tema escuro" alterna os dois temas).
Quem implementa em MAUI copia **estes tokens** para `Resources/Styles/Colors.xaml` com as chaves indicadas — nunca cor solta na tela.

## Ideia

**O documento ocupa a tela; as ferramentas sobem até o polegar.**
No PC as ferramentas ficam em faixas e menus em volta da página. No celular a página é a tela inteira e tudo que é ação mora
embaixo, onde o polegar alcança: uma **barra de modos** (Ler · Comentar · Editar · Assinar · Organizar) que troca a
**bandeja de ferramentas** logo acima dela. Ousadia só aí: a bandeja muda de conteúdo por modo, o resto do app é sóbrio.

```
┌──────────────────────────┐
│ ‹  contrato.pdf    🔍  ⋮ │  barra superior: some ao rolar a página
│                          │
│   ┌──────────────────┐   │
│   │                  │   │
│   │      página      │   │  página em tela cheia, rola na vertical,
│   │                  │   │  pinça para zoom
│   └──────────────────┘   │
│                 ( 3 / 5 )│  pílula de página: toque = ir para página
│ ↶ ↷  [ bandeja do modo ] │  desfazer/refazer + ferramentas do modo
│ Ler Coment Editar Assin Org│  barra de modos
└──────────────────────────┘
```

## Cores

Mesma família do app do PC (`PDFStudio/App.xaml`): ardósia azulada + azul de ação. O banco da skill sugeriu verde-azulado
com laranja; foi descartado para os dois apps parecerem o mesmo produto.

| Token | Claro | Escuro | Chave MAUI | Uso |
|---|---|---|---|---|
| fundo | `#F4F6FA` | `#1A1D29` | `Fundo` | fundo das telas (= `ShellBackground` do PC) |
| superfície | `#FFFFFF` | `#232737` | `Superficie` | barras, folhas, listas |
| superfície elevada | `#EEF1F7` | `#2B3043` | `SuperficieElevada` | bandeja, campos, item pressionado |
| borda | `#DDE2EC` | `#363C52` | `Borda` | divisórias (= `ToolCardBorder` do PC) |
| texto | `#1A1D29` | `#E8EBF2` | `Texto` | texto principal |
| texto suave | `#5B6275` | `#A3AAC0` | `TextoSuave` | legendas, metadados (contraste ≥ 4,5:1 nos dois temas) |
| ação | `#2F6FEB` | `#79A6FF` | `Acao` | botão principal, modo ativo, foco |
| sobre ação | `#FFFFFF` | `#0E1530` | `SobreAcao` | texto/ícone em cima da cor de ação |
| ação suave | `#E3ECFD` | `#24345C` | `AcaoSuave` | fundo do modo/ferramenta ativa |
| perigo | `#C8372D` | `#FF8A80` | `Perigo` | excluir, remover, tarja |
| sucesso | `#1E8E4E` | `#6FD39A` | `Sucesso` | assinatura válida |
| alerta | `#B26A00` | `#FFB74D` | `Alerta` | assinatura desconhecida, avisos |
| estrela | `#E0A11B` | `#F5B83D` | `Estrela` | favoritos (= PC) |
| fundo da página | `#C9CED9` | `#11131B` | `FundoDocumento` | atrás das páginas no visualizador |

Cores de marcação (iguais às do PC, para o PDF sair igual): amarelo `#FFE066`, verde `#8CE99A`, azul `#74C0FC`,
rosa `#F783AC`, laranja `#FFA94D`, vermelho `#FF6B6B` (caneta/formas usam a versão forte: `#E03131`, `#1C7ED6`, `#2F9E44`, `#000000`).

## Tipo

Fonte do sistema (**Roboto** no Android): o app parece nativo e não aumenta o tamanho. Escala:

| Papel | Tamanho / peso | Chave MAUI |
|---|---|---|
| Título da tela | 22 / 600 | `TituloTela` |
| Título de seção | 16 / 600 | `TituloSecao` |
| Corpo | 16 / 400, entrelinha 1,5 | `Corpo` |
| Legenda | 13 / 400, `TextoSuave` | `Legenda` |
| Rótulo de ferramenta | 12 / 500 | `RotuloFerramenta` |

Sem caixa alta, sem fonte mono em rótulos.

## Medidas

- Alvo de toque **48 dp** no mínimo, **8 dp** entre alvos. Ícone 24 dp.
- Espaçamento: 4 · 8 · 12 · 16 · 24 · 32.
- Raio: 12 (cartões, folhas), 8 (campos, chips), círculo (botões de ícone, pílula de página).
- Barra superior 56 dp; bandeja 64 dp; barra de modos 72 dp (ícone + rótulo). Respeitar as áreas seguras (gestos do Android).
- Sombra só na folha inferior e no botão "Abrir PDF"; o resto separa por cor/borda.

## Ícones

Um só estilo: traço de 2 px, cantos arredondados (desenho do Lucide, licença ISC — gratuita). Em MAUI: SVG convertido
pelo próprio MAUI (`Resources/Images/*.svg`). Nunca emoji como ícone.

## Movimento

- Bandeja trocando de modo: desliza 8 dp + opacidade, 150 ms.
- Folha inferior: sobe 250 ms; fecha arrastando para baixo ou tocando fora.
- Respeitar "remover animações" do Android (sem animação quando ligado).

## Padrões de toque (no lugar do mouse e teclado do PC)

| No PC | No celular |
|---|---|
| Botão direito | Toque longo → menu de contexto (mesmas opções) |
| Arrastar com mouse | Arrastar com o dedo; seleção de texto com alças |
| Shift (manter proporção) | Botão "Proporção" na folha da forma |
| Ctrl+Z / Ctrl+Y | Botões ↶ ↷ sempre visíveis no visualizador |
| Delete | Botão "Excluir" na folha do item selecionado |
| Esc | Botão voltar do Android fecha folha → tira seleção → sai do modo |
| Diálogos grandes | Tela cheia com "Cancelar" e ação principal no topo |
| Mensagens (InfoBar) | Aviso curto embaixo (some em 4 s, como no PC); erro fica até fechar |

## Textos

Voz ativa, ação no botão ("Assinar documento", "Remover realce"), mesmos nomes do app do PC.
Erro diz o que houve e o que fazer, sem pedir desculpas. Tela vazia convida a agir ("Abra um PDF para começar").
