# Modo Lotus — mouse, cortes e refinamento (09/12/2026)

Pedido do José: a navegação do Modo Lotus com o mouse estava travada e os cliques não respondiam de primeira (com o controle tudo funcionava). Algumas partes apareciam cortadas, como o anel de foco dos chips do Descobrir. Ele pediu também uma análise geral de fluidez e polimento para a próxima versão.

Tudo foi medido no PC do José (RTX 5060, monitor 1920×1080 a 75 Hz), no Lotus de teste (`--dev-instance`, Debug). O Lotus instalado não foi tocado.

## 1. O que causava o "mouse travado"

O motivo estava no código: o mouse fazia o papel do controle.

- Passar o mouse sobre um jogo dava **foco** a ele (`Focus(FocusState.Pointer)` no `PointerEntered`).
- O foco, por sua vez:
  - **rolava a página** para centralizar o jogo (`StartBringIntoView`);
  - aumentava o jogo em 8%;
  - trocava a legenda e carregava o fundo do jogo.
- Assim, só de mexer o mouse, a fileira deslizava por baixo do cursor. O cursor caía em outro jogo, que pegava o foco e rolava de novo. O alvo mudava de lugar entre apertar e soltar o botão.
- Resultado no teste: cliques que não faziam nada e um clique que abriu o jogo errado.
- Também não havia como **voltar** só com o mouse: as dicas do rodapé ("B Voltar") não eram clicáveis.

Nenhuma camada invisível estava por cima do conteúdo. O universo, a arte, os véus, a abertura e a camada escura das janelas já eram `IsHitTestVisible=False` ou ficavam fechados.

## 2. O que mudou

**Mouse** (`BigScreenView.Pointer.cs` e `Kit.Focusable`):

- **Modo ponteiro.** Quando o mouse se move de verdade, o item sob ele acende (mesmo anel, brilho e elevação do controle) **sem receber o foco**.
  - Nada rola sob o cursor e nada muda de lugar entre apertar e soltar.
  - O clique não tira o foco do lugar (`AllowFocusOnInteraction=false`).
- **Legenda e fundo seguem o mouse só depois de 220 ms parado** sobre o item. Passar por cima não carrega imagem nenhuma.
- **De volta ao controle.** O primeiro toque do controle ou de uma tecla leva o foco para o último item apontado, e a navegação continua dali.
- **Conteúdo que se mexe sozinho** sob o cursor parado não rouba o foco do controle.
- **Cursor de mão** nos itens, nas abas e nas dicas. As abas clareiam ao passar o mouse.
- **Dicas do rodapé clicáveis:** B volta, X e Y fazem a ação delas, LB troca de aba e ≡ abre as opções.
- **Botão "voltar" do mouse (X1)** funciona como o B.
- **Roda do mouse** rola de lado as fileiras horizontais (jogos, linha do tempo, chips, cartões e imagens). As páginas verticais continuam com a rolagem suave do próprio Windows.

**Partes cortadas.**

- Uma função única, `Shelf()`, monta toda fileira horizontal com espaço para o anel, o brilho e a elevação (no mínimo 18 px nas pontas).
- Estão nela os chips do Descobrir, da Biblioteca e do Diário, a fileira de jogos e a linha do tempo do Início, e os cartões das páginas de jogo, loja e diário.
- Os chips da Biblioteca e do Diário antes nem rolavam: com muitas lojas, sumiam na borda.

**Fundo do GTA V Enhanced.**

- A `ArtStage` guardava como "mostrado" um caminho que tinha falhado. Se nenhuma imagem do jogo carregava, a arte do jogo anterior ficava na tela, e a mesma imagem nunca era tentada de novo.
- Agora, nesse caso, a arte antiga sai e o jogo pode tentar de novo depois. A falha fica registrada no log.
- Conferido: a loja do GTA V mostra a arte dele mesmo depois de abrir outro jogo.
- As imagens do GTA V respondem normalmente hoje (HTTP 200), então a falha original deve ter sido temporária.

**Memória.**

- As capas eram decodificadas com o dobro do tamanho desenhado. Agora usam o tamanho real da tela, mais 10% para a elevação.
- As páginas escondidas liberam as imagens na hora, não só ao sair do Modo Lotus.

## 3. Números antes e depois

**Cliques com o mouse.** O teste roda com mouse de verdade (movimento + clique) em abas, chips, jogos, linha do tempo e "Voltar", e confere no registro do app se a ação certa rodou.

| | Antes | Depois |
|---|---|---|
| Cliques que funcionaram | 25 de 27 (voltar só pelo teclado) | **59 de 59** (só mouse, incluindo 22 "Voltar") |
| Clique abrindo o item errado | 1 | 0 |
| Clique rápido (30 ms parado antes de clicar) | não medido | **59 de 59** |
| Voltar só com o mouse | impossível | funciona |

**Fluidez da tela.** São quadros do Lotus acima de 33 ms em 20 s, em dois testes por página: controle (setas a cada 170 ms) e mouse varrendo a tela. A medição é sem administrador (`CompositionTarget.Rendering`) e o mediano fica em 13,7 ms, ou seja, 75 Hz cravados.

| Página | Antes: controle / mouse | Depois: controle / mouse |
|---|---|---|
| Início | 0 / 1 | 0 / 1 |
| Biblioteca | 0 / 2 | 1 / 0 |
| Descobrir (100 jogos) | 5 (pior 54 ms) / 1 | 5 (pior 57 ms) / 0 |
| Diário | 2 (pior 53 ms) / 0 | 2 (pior 46 ms) / 1 |

A fluidez já era boa e continua igual. O único ponto com travadas de ~50 ms é o Descobrir com o controle (ver item 1 da lista abaixo).

**Memória do Lotus de teste.** Sessão nova, visitando Início → Biblioteca → Descobrir → Diário → Início, com 8 s em cada página.

| | Antes | Depois |
|---|---|---|
| Ao abrir | 365 MB | 362 MB |
| Quanto o Descobrir somou | +222 MB | **+111 MB** |
| No fim da volta | 601 MB | **487 MB** |

**Outros custos:**

- O fundo com imagens do jogo carrega uma imagem por vez, na largura da tela (cerca de 8 MB por camada, 2 camadas).
- Entre uma troca e outra (7 s), nada roda na linha da interface.
- O fundo só anda com o Lotus na frente, sem jogo aberto e com animações permitidas.

## 4. Refinamentos para a próxima versão (por prioridade)

**Rápidos (pouco código, efeito visível):**

1. **Descobrir sem reconstruir tudo.** Cada mudança na lista (carregar, "Mostrar mais") remonta os 100 jogos. Acrescentar só os novos deve tirar as travadas de ~50 ms do Descobrir.
2. **"Conferindo o PC…" na página da loja.** O cartão de dificuldade usa o texto de conferir o PC, que confunde numa loja. Tempo para zerar fica vazio enquanto carrega. Usar "Carregando…" nos dois.
3. **Bordas das fileiras horizontais.** O último cartão é cortado seco na borda direita. Um degradê de 40 px na borda mostra que dá para rolar.
4. **Texto pequeno de baixo contraste.** As legendas em `Faint` (#9C8694, 14 px), como "Os jogos que você jogou por último", ficam abaixo do contraste recomendado para TV. Trocar por `Muted` ou aumentar para 15–16 px.
5. **Selos pequenos das capas (12 px).** Ficam difíceis de ler no sofá. Usar 13–14 px.
6. **Esconder o cursor** depois de 3 s sem mexer o mouse enquanto o controle está em uso.

**Maiores:**

7. **Listas virtualizadas** (ItemsRepeater) no Descobrir, na Biblioteca e no Diário: só os jogos visíveis existem de fato. Menos memória e páginas que abrem mais rápido com listas grandes.
8. **Durações de animação em três níveis** (rápida 160, média 260, entrada 420 ms). Hoje há 140/160/240/260/320/360/380/420/520/1200 ms.
9. **Estados de carregando e vazios em todas as páginas**, com o mesmo desenho (hoje só o Descobrir e a Minha lista têm).
10. **Devolver memória ao Windows ao sair do Modo Lotus.** As páginas já liberam as imagens, mas o processo só encolhe quando o Windows pede.

## 5. O que não foi verificado

- O teste mede a linha da interface do Lotus, não a placa de vídeo. Quedas só na composição do Windows não aparecem nele.
- Telas 4K ou com escala acima de 100%, toque e caneta não foram testados.
- O mouse do teste é simulado (movimentos em linha reta). O José deve confirmar com o mouse dele.
- A medição de memória é de uma volta só. Com muito uso, a memória ainda pode subir até o Windows pedir de volta.

## Correção de 09/12 (noite): o Lotus fechava sozinho

- **Causa:** o cursor de mãozinha era definido em cada botão (`ProtectedCursor` em `HandButton`/`HandGrid`). Quando uma página era reconstruída com o mouse parado em cima de um botão, o WinUI derrubava o processo (acesso inválido em `Microsoft.UI.Xaml.dll+0x93549D`, igual nos 3 despejos de memória). Acontecia até sem clicar: 1 em 3 aberturas com o cursor parado sobre a fileira.
- **Correção:** um único cursor no próprio Modo Lotus, trocado entre mão e seta ao entrar/sair de um item; a página reconstruída esquece o item apontado; nada acende elementos que saíram da tela; cada cartão sem dados recebe o seu próprio texto (o mesmo elemento em dois painéis gerava erro na loja). Por precaução, as páginas ocultas voltaram a ser limpas só ao serem reconstruídas (a economia de memória das capas continua pelo tamanho de decodificação).
- **Prova:** 5 de 5 aberturas sem fechar (antes 1 em 3); teste pesado com 321 cliques do mouse (abas durante a troca, blocos, chips, dicas do rodapé, botão lateral X1, rodinha, página reconstruída sob o cursor), sem nenhum fechamento. O teste agora nunca aperta Jogar/Continuar/Instalar/Sair e para se algum jogo abrir.
- **Desfazer perfil:** passou a desfazer só a última aplicação de perfil (guardada ao aplicar, mesmo quando nada mudou); nunca volta a uma aplicação antiga; a confirmação mostra a data do ajuste.