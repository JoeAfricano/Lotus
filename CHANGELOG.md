# Histórico de versões

Todas as versões estão em [Releases](../../releases). Para atualizar, rode o instalador novo por cima do atual: seus jogos, diário, conquistas e configurações continuam como estão.

## 2.1.13-beta "Lotus 2.0.13 Beta" (30/12/2026)

### Corrigido
- **A taxa da tela não mudava em jogos que demoram para abrir.** Com a geração de quadros ou o Reflex do RivaTuner, o Lotus espera o RivaTuner reconhecer o jogo antes de trocar a taxa da tela. Ele esperava só 5 segundos, e jogos como The Witcher 3 levam mais tempo entre o lançador, os vídeos de abertura e o preparo dos gráficos. Agora o Lotus espera até 90 segundos, conferindo com calma depois dos primeiros segundos.
## 2.1.12-beta "Lotus 2.0.12 Beta" (30/12/2026)

### Novo
- **Interruptor de geração de quadros nos modos de jogo.** Os cartões **Modo PC** e **Modo Console** ganharam o interruptor **Geração de quadros**. Ligado, o Lotus prepara o jogo para o gerador de quadros da NVIDIA numa tela sem G-Sync/FreeSync: V-Sync do driver só para aquele jogo e limite do RivaTuner em Reflex, na taxa do modo. Desligado, volta ao ajuste normal do modo. No cartão em uso, o Lotus pede confirmação e aplica na hora; nada muda sem você confirmar.

### Bom saber
- Ligue também a geração de quadros no menu do próprio jogo. O Lotus não mexe nas opções gráficas do jogo.
- No Hogwarts Legacy do Xbox, no Modo Console (60 Hz), a geração de quadros deixou os trechos pesados do castelo bem mais estáveis (de 110 a 131 para 10 a 34 quadros acima de 25 ms em 28 s andando), em troca de um atraso um pouco maior e mais constante. Medido neste PC (RTX 5060), com o jogo voltando ao pátio entre os testes.
## 2.1.11-beta "Lotus 2.0.11 Beta" (29/12/2026)

### Corrigido
- **Modo Console em jogos do Xbox / Game Pass.** Em jogos instalados pelo app Xbox (como o Hogwarts Legacy), o Modo Console não trocava o Hz da tela: o Windows mostra esses jogos numa pasta escondida, e o Lotus não os reconhecia. Agora a tela vai para o Hz escolhido (por exemplo, 60 Hz) assim que o jogo fica na frente e volta ao normal quando você fecha o jogo. Com o Hz certo, somem os pequenos trancos de quando a tela ficava em 75 Hz com o jogo limitado a 60 FPS.

### Bom saber
- Conferido no Hogwarts Legacy do Xbox: a tela foi para 60 Hz e ficou, e a segunda passada pelo mesmo trecho ficou em 60 FPS sem trancos. Um tranco curto na primeira vez que o jogo carrega um lugar novo é do próprio jogo.
## 2.1.10-beta "Lotus 2.0.10 Beta" (29/12/2026)

### Novo
- **Saves do Xbox / Game Pass.** Jogos do app Xbox agora aparecem no Backup de saves como os outros: o Lotus encontra a pasta dos saves da sua conta Xbox e, se você ativar a proteção, guarda cópias conferidas depois de cada sessão. Antes eles apareciam como "não suportado".
- **Do Xbox para a Steam.** Jogou no Game Pass e depois comprou na Steam? Ao restaurar um backup do Xbox, o Lotus pergunta **"Restaurar para onde?"** e você escolhe a versão Xbox ou a versão Steam deste PC. O progresso vai para a sua conta, seja qual for o ID: na Steam, para a pasta da conta em uso (ou da última que entrou na Steam neste PC). Funciona mesmo que o jogo já tenha saído do Game Pass. Por enquanto vale para o **Hogwarts Legacy**, conferido arquivo por arquivo; outros jogos entram aos poucos.
- **Restaurar no Xbox do jeito do jogo.** Na versão Xbox, os saves voltam como os mais novos da conta em uso, gravados do mesmo jeito que o próprio jogo grava, sem apagar nada. Se o jogo salvar enquanto a janela de restaurar está aberta, nada é trocado.

### Melhorado
- **Troca de conta.** Ao restaurar, o Lotus também encontra a pasta certa quando o jogo passou a usar um número de conta curto ou uma pasta nova e vazia.

### Bom saber
- Antes de trocar qualquer arquivo, o Lotus guarda uma cópia de como seus saves estavam, e tudo volta se algo falhar. As opções de gráfico e controle de cada versão ficam onde estão.
- Na primeira vez que abrir o jogo depois de restaurar, a nuvem da Steam ou do Xbox pode perguntar qual progresso usar: escolha o deste PC.

## 2.1.9-beta "Lotus 2.0.9 Beta" (22/12/2026)

### Novo
- **Início com as imagens do seu jogo.** O topo do Início agora vai de ponta a ponta da janela, com a arte do último jogo e as mesmas imagens que aparecem na Game list, trocando a cada 10 segundos. A página e o botão Jogar pegam a cor do jogo. As imagens carregam no tamanho da sua janela, uma por vez, e param de trocar quando o Lotus não está na frente. Se o jogo não tiver imagens grandes, a capa aparece nítida, no tamanho dela.
- **O essencial numa olhada.** Logo abaixo ficam a Prontidão do PC, com o número grande, e três respostas curtas: seus saves, o perfil do PC e o seu diário. Um clique leva para a tela certa.
- **Temas numa galeria só.** Modos, temas prontos e "Meus temas" ficam juntos, com o tema em uso marcado e filtros de escuros, claros e seus. A cor dos botões agora vale para qualquer tema, e um botão volta para o tema que você usava antes.
- **Criar um tema ficou simples.** A aba **Simples** tem três passos: claro ou escuro, uma cor e o fundo. A aba **Avançado** continua lá, separada em cores, cartões e fundo animado, com cores prontas para escolher e o botão "Combinar as cores para mim".
- **Capas com vida.** Ao passar o mouse, a capa ganha um contorno de luz e mostra as horas jogadas.

### Melhorado
- **Navegação mais fluida.** O menu responde na hora, mesmo passando rápido por várias telas. Rolar a Game list e as Configurações ficou bem mais leve, e o Descobrir do Modo Lotus abre mais rápido.
- **Menos memória com o uso.** A Game list cria só as capas que estão perto da tela, e as telas não refazem o que não mudou.
- **Voltar para o mesmo lugar.** Ao abrir um jogo na Game list e voltar, a lista continua onde você estava.
- **O gráfico "Ao vivo" guarda o último minuto** quando você sai da tela e volta.
- **Cores com sentido nas Ferramentas.** Verde quer dizer que está tudo certo, e os avisos de andamento ficam neutros.
- **Desinstalar o Lotus deixa o PC em ordem.** Antes de sair, ele desfaz o que ainda estiver pendente, como um perfil Jogo não encerrado ou um jogo guardado. Se você quiser, também devolve o DNS e os ajustes do RivaTuner e da NVIDIA que foram aplicados por ele.

### Corrigido
- **Seus dados mais protegidos.** Se um arquivo de preferências, favoritos ou anotações se estragar, o Lotus usa a última cópia boa e guarda o arquivo com defeito, em vez de gravar por cima.
- **Sobras de programas com saves.** Ao desinstalar um programa, as pastas que podem ter saves ou configurações suas aparecem, mas nunca vêm marcadas.
- **DNS de cada conexão.** Cabo e Wi-Fi guardam cada um o seu DNS original, e desfazer devolve os dois.
- **Perfil Jogo que não desfez tudo.** Se um passo falhar ao voltar, o Lotus guarda o valor original e tenta de novo depois.
- **Atualização na hora errada.** Uma atualização não começa mais com um jogo aberto ou guardado, nem com o Modo Lotus na tela.
- **Backup do Lotus com arquivo em uso.** O backup continua e avisa o que ficou de fora.
- **Seu tema não é mais trocado por outro com o mesmo nome**, e um tema seu não se perde ao escolher outro.
- **Avisos que sumiam.** Quando duas janelas de pergunta apareciam juntas, a segunda se perdia. Agora ela espera a vez.
- **Idioma.** Ao trocar o idioma, os resultados das Ferramentas também mudam.

## 2.1.8-beta "Lotus 2.0.8 Beta" (20/12/2026)

### Novo
- **Hz da tela no overlay Neon.** Em cima, à direita do número de FPS, o overlay Lotus Neon mostra em letra pequena quantos Hz a tela está mostrando agora (por exemplo, "75 Hz"). O número vem do próprio RivaTuner e muda em tempo real, então dá para ver na hora se o FPS e a tela estão casando: um limite de 75 FPS num monitor de 60 Hz, por exemplo, fica à vista. O valor é arredondado para cima (74,97 Hz aparece como 75). Se o RivaTuner não conseguir ler a tela, o texto some, nunca aparece um número inventado.
- O seu overlay Neon ganha os Hz sozinho quando o Lotus abre, desde que você não tenha mudado o layout à mão. O RivaTuner mostra a novidade a partir da próxima vez que ele abrir.

## 2.1.7-beta "Lotus 2.0.7 Beta" (18/12/2026)

### Novo
- **Jogar na TV (experimental).** O Modo Lotus ganhou a aba **Na TV**. O PC roda o jogo e manda a imagem pela rede de casa para a sua TV com Android, e você joga com o controle ligado na TV. O Lotus instala e configura o Sunshine no PC (do GitHub oficial, com verificação SHA-256 e depois de você confirmar), e a TV usa o Moonlight, grátis na Play Store. O PIN da TV é digitado com o próprio controle.
- **Configuração recomendada pronta.** A aba mostra, numa tabela, o que ajustar no Moonlight da TV: 1440p, 60 FPS, a taxa de bits certa para a sua rede, ritmo "Preferir baixa latência" e codec H.264, que em muitas TVs mostra a imagem mais rápido que o HEVC.
- **Modo TV durante a transmissão.** O Lotus percebe quando a TV começa a jogar, por qualquer app do Moonlight. A tela do PC fica nos 60 Hz da TV, sem mudar a resolução, e o monitor do PC escurece enquanto o jogo roda. Se um launcher ou uma janela de erro cobrir o Lotus sem jogo aberto, ele volta sozinho para a frente, porque na TV você só tem o controle.
- **Capa do Lotus no Moonlight.** O app Lotus aparece na TV com o ícone do Lotus.

### Melhorado
- **Abertura do Modo Lotus mais nítida.** A flor e o título da abertura ficaram maiores e com contornos mais definidos.

### Corrigido
- **Tela preta ao abrir o Modo Lotus direto pela TV.** A abertura agora espera a janela ficar pronta.

## 2.1.6-beta "Lotus 2.0.6 Beta" (13/12/2026)

### Melhorado
- **Telas instantâneas.** Cada seção do menu agora fica guardada depois da primeira visita, então voltar a ela é imediato. Os dados continuam se atualizando a cada visita.
- **Ainda menos memória com o uso.** O brilho do anel de prontidão do Início ocupava um pouco mais de memória a cada visita. Isso foi corrigido, e o Lotus fica estável mesmo depois de muito tempo aberto.
- **Capa do Início mais nítida.** A arte do jogo no topo do Início agora carrega em resolução maior.
- **Verificação de atualização mais econômica.** O Lotus guarda a última resposta do GitHub e só baixa a lista de novo quando algo mudou. Isso evita o aviso de falha ao verificar quando o app é aberto muitas vezes seguidas.

## 2.1.5-beta "Lotus 2.0.5 Beta" (13/12/2026)

### Melhorado
- **Trocar de tela ficou leve de novo.** Cada tela visitada ficava guardada na memória, mesmo depois que você saía dela. Com o tempo, o Lotus ia ocupando cada vez mais RAM e passava a travar por até 1,5 segundo ao trocar de tela. Agora as telas que você deixa são liberadas: o Lotus usa bem menos memória depois de muito uso, e a troca de tela continua rápida.

### Corrigido
- **Imagem do jogo vazando no Início.** Com as animações do Windows ligadas, a arte do jogo no topo do Início crescia além do cartão e aparecia como uma moldura maior em volta dele. Agora ela fica dentro do cartão.

## 2.1.4-beta "Lotus 2.0.4 Beta" (12/12/2026)

### Corrigido
- **O controle mexia no Modo Lotus com o jogo aberto.** Alguns jogos abrem por cima do Modo Lotus sem que o Windows passe a vez para eles, e o controle comandava os dois ao mesmo tempo. Agora o Lotus só obedece ao controle e ao teclado quando está visível na frente e, se o jogo estiver por cima, passa a vez para ele.
- **Botão segurado ao voltar do jogo.** Um botão que você ainda esteja segurando ao voltar para o Modo Lotus não conta mais como clique.

## 2.1.3-beta "Lotus 2.0.3 Beta" (12/12/2026)

### Melhorado
- **A cópia boa do save não é mais apagada.** Se o save de um jogo encolher para menos da metade, por exemplo porque foi perdido ou você começou de novo, o Lotus guarda a última cópia completa mesmo que você continue jogando. Antes, as cópias novas podiam apagar essa. Ele também guarda a última cópia de até duas semanas anteriores e avisa quando o save encolhe depois de uma sessão.
- **Saves mais novos na hora de restaurar.** O Lotus mostra os saves criados depois do backup e pode retirá-los da pasta, para o jogo não abrir um deles no lugar do restaurado. Eles ficam guardados na cópia "Antes de restaurar". Se algum puder ser de outro mundo ou personagem, a opção vem desmarcada.
- **Jogos adicionados por você são reconhecidos pelos arquivos.** Se a pasta do jogo mudar de lugar, adicione o jogo de novo e o Lotus o reconhece, mantendo os saves e o diário ligados a ele.
- **Backup do Lotus mais completo.** O arquivo `.lotusbackup` agora leva também a lista de jogos adicionados por você e, se um save encolheu, a última cópia completa além da mais nova.

### Corrigido
- **Save restaurado, mas o jogo mostrava "Novo jogo".** Alguns jogos guardam o save em uma pasta com o número do usuário da Steam. Se esse número mudou desde o backup, o Lotus avisa e oferece colocar o save na pasta que o jogo usa agora. Alguns jogos podem recusar um save de outro usuário.

## 2.1.2-beta "Lotus 2.0.2 Beta" (09/12/2026)

### Melhorado
- **A mesma flor do Lotus em todo lugar, com acabamento 3D.** A abertura do Lotus agora mostra a mesma flor do ícone, abrindo pétala por pétala. Antes ela mostrava uma flor diferente. O menu lateral, a barra e a abertura do Modo Lotus, o ícone do programa, o instalador e a página do GitHub usam o mesmo desenho, com mais qualidade: pétalas com volume e sombra suave, borda em ouro rosé polido e miolo brilhante.
- **Ícone mais nítido.** O ícone do programa foi redesenhado em 10 tamanhos, então fica limpo também na barra de tarefas e na bandeja.

## 2.1.1-beta "Lotus 2.0.1 Beta" (09/12/2026)

### Melhorado
- **Modo Lotus com o mouse.** Passar o mouse agora só acende o item, sem a tela deslizar, então o clique pega de primeira. O fundo e o nome do jogo mudam quando o cursor para um instante. A rodinha rola as fileiras de lado, o botão lateral de voltar do mouse volta e as dicas de baixo podem ser clicadas. Se você pegar o controle, ele continua de onde o mouse estava.
- **Contornos sem corte.** O destaque dos filtros do Descobrir e das fileiras do Início, Biblioteca e Diário não fica mais cortado.
- **Descobrir mais leve.** As capas usam menos memória.

### Corrigido
- **Fundo de alguns jogos no Modo Lotus.** Jogos sem arte grande, como o GTA V Enhanced, não ficam mais com o fundo do jogo anterior.
- **"Desfazer perfil" desfaz só o último ajuste.** Antes ele podia voltar a um ajuste antigo, por exemplo trocando o plano de energia para Equilibrado. Agora desfaz apenas o último ajuste aplicado, mostra a data dele e, se esse ajuste não mudou nada, avisa que não há nada para desfazer.

## 2.1.0-beta "Lotus 2.0 Beta" (08/12/2026)

> **Modo Lotus está em desenvolvimento.** Ele é novo e pode ter erros. Se algo estranho acontecer, saia do Modo Lotus com B e conte pra gente em [Reportar um problema](../../issues/new/choose).

### Novo
- **Modo Lotus: o Lotus no jeito de console, para jogar com o controle.** Abra pelo botão "Modo Lotus" na barra de título. Tem abertura animada, fundo de universo e navegação toda pelo controle (LB/RB trocam de aba, A abre, B volta).
  - **Início:** o jogo da vez em destaque, com o fundo passando as imagens do próprio jogo, seus jogos e a Linha do tempo com os jogos que você jogou por último.
  - **Biblioteca:** todos os seus jogos, com filtro por loja.
  - **Descobrir:** a Game list no controle. Veja os mais vendidos, em alta, lançamentos e mais, pesquise com o teclado na tela e marque "Quero jogar" para baixar depois.
  - **Diário:** o seu Meu diário para ver no sofá: anotações, notas, conquistas e sessões de cada jogo. A edição continua no Lotus normal.
  - **Página do jogo:** imagens do jogo, cartão do diário e a escolha entre **Modo PC** e **Modo Console** com um botão.
- **Guardar jogo (em desenvolvimento).** Durante o jogo, segure os dois botões do meio do controle e escolha "Guardar jogo": o jogo congela, sai da tela e a memória que ele usava fica livre para o resto do PC. Em "Continuar", ele volta na mesma cena, com a tela escurecendo e o som voltando aos poucos.
  - **Desligar guardando:** o PC hiberna e, ao ligar de novo, o Modo Lotus abre no jogo pronto para continuar.
  - Antes de fechar um jogo guardado, ou de desligar sem hibernar, o Lotus avisa que o jogo vai voltar pelo último save dele, não pela cena exata.
  - Dá para desligar o "Guardar jogo" nas opções do Modo Lotus. Jogos online ou com antitrapaça não são guardados.
- **A tela fica no modo que você escolheu.** Abrir o Modo Lotus não muda os Hz. A taxa só muda no Modo Console e volta ao normal quando o jogo fecha de verdade.

### Corrigido
- O Lotus percebe quando o jogo fecha mesmo que o programa que o abriu continue aberto, e volta a tela e o perfil ao normal.

## 2.0.15-beta "Lotus 1.0.15 Beta" (06/12/2026)

### Corrigido
- **O Lotus não fecha mais sozinho ao trocar de tela.** Trocar rápido entre Diário, Início e Ferramentas às vezes fazia o Lotus fechar de repente, sem aviso. Agora, se uma tela tropeçar, o Lotus continua aberto e guarda o motivo no registro para a gente corrigir de vez.
- **Anel do Check-up em Ferramentas** só se atualiza enquanto a aba está aberta.

## 2.0.14-beta "Lotus 1.0.14 Beta" (06/12/2026)

### Novo
- **Fechar programas pesados que você não usa no jogo.** No perfil Jogo, quando o jogo abre, o Lotus fecha normalmente, como no X, os programas abertos que estão usando muita memória e não ajudam no jogo (navegadores, apps de anotação e parecidos) e desliga o Subsistema Android. Quando o jogo fecha, eles reabrem minimizados. Steam e as outras lojas, Discord, OBS, música, programas do controle, overlays e o que estiver marcado como "Nunca encolher" ficam como estão. A opção vem ligada e fica em Otimizar meu PC › Ajustar o perfil Jogo.
- **Subsistema Android em "Fechar antes de jogar".** Se o WSA estiver na sua lista, o Lotus desliga o subsistema pelo comando do próprio WSA quando o jogo abre. Ele volta sozinho quando você abrir um app Android. O desligamento usa o atalho oficial do Windows, sem a janela de erro "gfxstream_backend.dll não foi encontrado".
- **Fechar também os navegadores.** Logo abaixo de "Fechar programas pesados", uma opção própria decide se Chrome, Edge, Opera, Firefox e outros navegadores entram nessa limpeza. Vem ligada. Desligue se você usa o navegador junto com o jogo, como um guia, uma live ou uma chamada.
- **Esconder o SCSKiller.** Em Configurações › Jogos e avisos, "Mostrar o SCSKiller nas otimizações" esconde o botão "Desligar SCSKiller", o "Preparar shaders" e o convite para instalar o SCSKiller, para quem não usa. Nada muda nos seus jogos.

## 2.0.13-beta "Lotus 1.0.13 Beta" (05/12/2026)

### Novo
- **Ferramentas com visual premium.** A aba ficou mais limpa: o aviso longo virou a pill "Nada muda sem você confirmar" (passe o mouse para ler tudo), o Check-up do PC e o Estúdio visual do monitor ficam lado a lado no topo, os filtros e a busca dividem uma linha, e vêm três destaques (Limpeza Inteligente, Memória e Processos e Drivers, com a sua placa e a versão do driver) e dois painéis de cinco ferramentas. Ao filtrar, painéis vazios somem e a contagem acompanha. O anel do Check-up mostra quantos itens estão em dia (por exemplo 12/15), nunca uma nota inventada.
- **Configurações reorganizadas.** As categorias viraram pills, um banner "Você e o Lotus" traz a sua versão, o "Salvo na hora" e seis atalhos (perfil, boas-vindas, guia, novidades, análise guiada e atualizações), e as opções ficaram em dois painéis: "Lotus e Windows" e "Jogos e avisos".
- **Estúdio visual: "Trazer o ajuste da NVIDIA para o Lotus".** O Lotus guarda a imagem que você vê, você toca em "Restaurar padrões" no Painel NVIDIA e o Lotus devolve a mesma imagem, agora só por ele, com backup e desfazer. O Lotus não mexe nas configurações da NVIDIA.

### Melhorado
- **Estúdio visual mais claro.** Os cartões dizem "Brilho do monitor", "Contraste do monitor" e "Vibração digital" (o mesmo nome do painel da NVIDIA), o Estúdio explica quando o Painel NVIDIA também está ajustando as cores, mostra "✓ Ativo" quando as cores estão só no Lotus e a gama que está de fato na tela.
- **"Animar mesmo assim".** Com os "Efeitos de animação" do Windows desligados, o fundo animado ficava parado sem explicação. Agora o editor do tema avisa e oferece animar mesmo assim, só no Lotus; o fundo continua pausando com a janela minimizada ou com um jogo aberto.

### Corrigido
- **Ajuste de cor que sumia sem aviso.** Se o Painel NVIDIA, o driver, um jogo ou o menu do monitor trocar as cores depois, o Estúdio avisa em vez de continuar dizendo "Ajuste confirmado".

## 2.0.12-beta "Lotus 1.0.12 Beta" (29/11/2026)

### Novo
- **Otimizar este jogo com visual premium.** A janela ficou bem maior, quase a tela toda. A escolha do modo ganhou um painel grande com o modo em foco: taxa da tela em destaque, limite e sincronia do RivaTuner e uma prévia ilustrativa do ritmo dos quadros, marcada como "Prévia · não é medição". No topo, uma troca rápida entre Modo PC, Modo Console e Personalizado mostra cada modo sem mudar nada; aplicar continua nos botões dos cartões.
- **Arte própria em cada modo**, nas cores do seu tema: um horizonte em velocidade no Modo PC, um controle com quadros sempre iguais no Modo Console e um mostrador de ajuste no Personalizado.

### Melhorado
- **Cartões mais compactos.** Cada cartão mostra a taxa ao lado do nome, um resumo e três pontos. O cartão em foco ganha uma barra luminosa, e o Personalizado mostra os valores que você salvou (taxa, limite, limitador e latência).

## 2.0.11-beta "Lotus 1.0.11 Beta" (29/11/2026)

### Novo
- **"Usar este modo" no Personalizado.** O cartão Personalizado ganhou o botão "Usar este modo", ao lado de "Personalizar". Dentro de Personalizar, "Aplicar preset" guarda o seu preset, aplica e volta aos cartões. Depois, dá para alternar entre Modo PC, Modo Console e o seu preset sem montar tudo de novo.

### Melhorado
- **Borda da frente como padrão.** Os Modos PC e Console usam o limitador "borda da frente" do RivaTuner em qualquer placa, que deixa a linha do frametime mais reta. O Reflex entra sozinho só com o gerador de quadros na NVIDIA. Em placas NVIDIA, o Personalizado sugere o Reflex para quem prefere menos atraso.
- **Aviso do limitador uma vez só.** Depois de uma partida, numa placa NVIDIA, o Lotus pergunta uma única vez se quer testar o Reflex na próxima. "Agora não" encerra o aviso para aquele jogo.

### Corrigido
- **Selo "Em uso" errado.** Depois de aplicar o Personalizado, o selo continuava no Modo Console.
- **Botões dos cartões** alinhados e com o texto inteiro.

## 2.0.10-beta "Lotus 1.0.10 Beta" (28/11/2026)

### Novo
- **Latência em todos os overlays do Lotus.** A linha LAT, antes só no Neon, agora aparece em todos os estilos quando a opção está ligada (Meus Jogos › Overlay), inclusive na Janela Lotus.

### Melhorado
- **Latência parecida com a do NVIDIA App.** A LAT passou a mostrar a PC Latency: do comando chegar ao PC até o quadro ir para a tela. Os valores ficam próximos dos do NVIDIA App, com e sem gerador de quadros, e podem variar um pouco conforme o jogo. Funciona em jogos com NVIDIA Reflex; sem leitura, aparece "LAT --".
- **Ligar e desligar pede uma permissão só.** Na primeira vez o Lotus baixa a PresentMon oficial (1 MB, conferida) e a usa dentro do RivaTuner; ao desligar, tudo volta como era. Quem já usava a LAT precisa tocar em Usar no estilo uma vez depois de atualizar.

### Corrigido
- **RivaTuner reaberto com a PresentMon antiga ainda rodando.** O Lotus fecha também os processos da pasta de plugins do RivaTuner ao reabri-lo.
- **Gravações de FPS presas.** A limpeza antes de medir reconhece mais nomes e não encerra nada com uma medição em andamento.

## 2.0.9-beta "Lotus 1.0.9 Beta" (28/11/2026)

### Corrigido
- **FPS grande do overlay Neon voltou ao contador do RivaTuner.** Ele vinha da PresentMon (quadros mostrados na tela), que às vezes ficava sem número ou mostrava 61 e 76 alternando. Agora é o FPS padrão do RivaTuner, estável, e o RivaTuner não precisa mais abrir a PresentMon só para isso.
- **Latência no Neon aparecia só como "LAT".** A leitura usava o marcador de entrada do Reflex, que muitos jogos (e a prévia do overlay) não enviam. Agora usa o início do quadro do jogo, que sempre vem com o Reflex: na prévia, "LAT 23 ms". Sem Reflex aparece "LAT --" (o travessão "—" não aparecia na fonte do RivaTuner).
- **Ligar ou desligar a latência agora vale na hora.** O RivaTuner só lê o desenho do overlay quando abre, por isso era preciso trocar de estilo e voltar. Agora, com o Neon em uso, a chave reabre o RivaTuner sozinha (o Windows pede permissão uma vez).

## 2.0.8-beta "Lotus 1.0.8 Beta" (28/11/2026)

### Melhorado
- **"Desligar SCSKiller" agora fica em Otimizar este jogo,** logo abaixo dos cartões de modo, junto do resto do que ajuda o jogo a rodar liso (saiu da página do jogo).
- **FrameGen explicado no cartão:** marcar a opção não liga o gerador no jogo; o texto diz o que o Lotus muda e, se um modo já está em uso, lembra de apertar "Aplicar de novo".
- **O cartão em uso mostra o limitador que está salvo de verdade** para o jogo (um jogo configurado antes pode continuar na borda da frente).

## 2.0.7-beta "Lotus 1.0.7 Beta" (28/11/2026)

Correções e novidades tiradas do estudo de fluidez de 25 a 28/11/2026 (Stellar Blade, Wukong e Gothic 1 Remake).

### Melhorado
- **Limitador padrão do RivaTuner.** Com placa NVIDIA, o padrão passa a ser o modo Reflex do RivaTuner (foi o melhor no Wukong e no Gothic no estudo). Com outras placas, a borda da frente. A sincronia por linha da tela (Scanline) não é mais escolhida sozinha, só à mão. Jogos já configurados mantêm o limitador que tinham, e a medição por jogo ainda pode trocar.
- **Mais ganchos encontrados na pasta do jogo.** O cartão que mostra arquivos como o do SCSKiller, ReShade e mods agora também procura `d3d9.dll` e `winmm.dll`. Cada vez que você desliga ou religa um deles, isso fica anotado no histórico de Ferramentas, com o arquivo e o resultado. O Lotus continua sem desligar nada sozinho.

### Novo
- **Tela "Otimizar este jogo" com cartões de modo.** No alto ficam as recomendações gráficas para o seu PC. Logo abaixo, em "Escolha seu tipo de jogo", há três cartões grandes: **Modo PC** (a taxa mais alta da tela, com o RivaTuner logo abaixo dela), **Modo Console** (60 Hz com 59,99) e **Personalizado** (abre os ajustes detalhados: taxa, limitador, linha reta ou menor latência e a latência máxima). Cada cartão diz exatamente o que vai mudar no seu monitor, e o que está em uso aparece marcado. A opção "Desejo usar FrameGen neste jogo" redesenha os cartões para o gerador de quadros. Escolher um modo pede confirmação, e nada muda antes disso. Os cartões têm fundo em degradê, ilustração própria (monitor, controle e controles deslizantes) e seguem as cores do tema que você usa, claro, escuro ou personalizado.
- **Aviso de limite do jogo abaixo da taxa da tela.** O "Por que está travando?" agora percebe quando o jogo está preso num limite de FPS abaixo da taxa do monitor (como o Wukong a 60 numa tela de 75 Hz, que repetiu cerca de 2.000 quadros em 2 minutos) e mostra as duas saídas medidas: tirar o limite do jogo e deixar o RivaTuner logo abaixo da taxa da tela, ou usar o Modo Console a 60 Hz. Quando o tempo da placa por quadro foi medido, o Lotus indica uma das duas: 75 Hz só quando cada quadro leva menos de cerca de 13 ms. Quando não foi medido, mostra as duas. O tempo do processador por quadro não aparece nas medições feitas pelo RivaTuner, por isso a escolha olha só a placa.
- **Limitador escolhido para cada jogo, por medição.** Nenhum limitador serve para todos os jogos: o Reflex do RivaTuner foi o pior no Stellar Blade e o melhor no Wukong e no Gothic. Com o Modo Console ligado, o Lotus mede o limitador em uso uma vez, em silêncio, durante a partida (pelos contadores do RivaTuner, sem pedir administrador e sem mudar nada). Quando o jogo fecha, ele oferece testar o outro na próxima partida e, depois de medir os dois, mostra o resultado e oferece o que deu menos quadros fora do ritmo e, se empatar, menor latência. Trocar só acontece quando você aperta o botão.
- **"Linha reta" ou "Menor latência" no Modo Console.** Em cada jogo dá para escolher entre a linha mais reta (padrão: RivaTuner logo abaixo da taxa da tela) e a menor latência (o limitador do próprio jogo, com o RivaTuner sem limite). No Gothic, neste PC, a menor latência deu 36 ms em vez de 46, com alguns quadros dobrados a mais. A latência medida de cada opção aparece ao lado, quando já foi medida.
- **Latência por quadro no Medir FPS e no "Por que está travando?".** Nos jogos com Reflex, o resultado agora mostra a latência típica (mediana) e a dos piores momentos (p95). As gravações pela PresentMon passam a ler a latência de cada quadro. Você pode definir a latência máxima que aceita (no cartão do Modo Console): o Lotus avisa quando a medição passa dela e não sugere limitadores nem presets acima desse valor.
- **Latência no overlay Neon (opcional).** Em Meus Jogos › Overlay, a opção "Mostrar a latência no estilo Neon" acrescenta ao cartão Neon uma linha "LAT 46 ms", logo abaixo do tempo de quadro, no mesmo estilo do resto. O valor vem do Reflex do jogo lido pelo próprio RivaTuner, sem nenhum custo para o PC. Ele mede da leitura do controle até a placa terminar o quadro, sem a espera pela tela, por isso fica alguns ms abaixo do que a PresentMon mede. Jogo sem Reflex mostra "LAT —", nunca um número inventado. A opção vem desligada, e desligada o Neon fica exatamente como era. A linha aparece da próxima vez que o RivaTuner abrir.
- **Causa de cada travada pelo próprio quadro.** Nas gravações pela PresentMon, cada quadro acima de 50 ms agora é cruzado com o tempo que o processador e a placa gastaram nele, além da memória e do disco naquele segundo. Assim a divisão entre "processador/jogo" e "placa de vídeo" fica mais certa.

### Corrigido
- **Jogo "aberto" depois de travar.** Quando um jogo travava e deixava só a janela de erro aberta (como o `CrashReportClient` do Gothic 1 Remake), o Lotus achava que o jogo continuava rodando: mostrava "Jogando agora", mantinha o Perfil Jogo e o ajuste da placa ligados e gravava no diário uma sessão com horas a mais. Agora o Lotus reconhece o jogo pelo executável de verdade e ignora os programas auxiliares da pasta (janela de erro, navegador embutido, anti-cheat e o lançador pequeno que só abre o jogo). Quando só a janela de erro fica, a sessão termina na hora em que o jogo fechou, tudo volta ao normal e o ícone do Lotus perto do relógio mostra que o jogo travou. O tempo da janela de erro não conta no diário.
- **Modo Console que às vezes não entrava.** Em 2 aberturas do Gothic a tela ficou em 74 Hz em vez de 60 e o jogo repetia 1 quadro a cada 4, sem nenhum registro do que aconteceu. Agora cada troca de taxa fica anotada no registro do Lotus (pedida, conseguida ou desfeita, com o motivo e o Hz exato). Depois que o jogo aparece, o Lotus confere a taxa real por 10 segundos e pede de novo se ela não pegou ou voltou, no máximo 3 vezes. Se outro programa insistir em mudar, o Lotus para (sem brigar) e avisa. A taxa só volta ao normal quando o jogo fecha: trocar de janela com Alt+Tab ou uma janela de erro na frente não mexem mais nela. Quando o Modo Console deveria estar ligado e não está, o ícone do Lotus perto do relógio mostra o motivo, sem balão por cima do jogo.
- **RivaTuner fechado depois de reiniciar o PC.** Depois de reiniciar, o MSI Afterburner pode abrir sem o RivaTuner, e aí o limite de FPS e o Modo Console não funcionam. Agora, quando o Lotus vê um jogo abrir (até pela Steam ou pelo atalho) que depende do RivaTuner, ele abre o RivaTuner, confere que abriu e pede para você fechar e abrir o jogo de novo (o RivaTuner só funciona em jogos abertos depois dele). Se o Windows não deixar abrir, o Lotus avisa e não pergunta de novo nos próximos 30 minutos.
- **Avisos por cima do jogo.** O aviso "Sessão registrada no diário" de uma partida podia ficar na tela durante a partida seguinte. Agora, com um jogo aberto, o Lotus não mostra nenhum balão do Windows: os avisos esperam o jogo fechar e aparecem juntos num balão só. Ao abrir um jogo, um balão que ainda estivesse na tela some.
- **Gravação de quadros que parava sem avisar.** Gravações que ficavam presas no Windows (de um Lotus ou de uma medição fechada no meio) esgotavam o limite de gravações e as próximas não gravavam nada. Agora, quando a última gravação não recebeu quadros ou perdeu eventos, ou quando sobrou uma gravação aberta, o Lotus encerra antes as gravações presas que levam o nome dele (só as dele; a do RivaTuner e as de outros programas ficam). Só nessas vezes o Windows pede uma permissão de administrador a mais. O aviso de "nenhum quadro em 10 segundos" continua. O horário das gravações feitas com `--date_time` da PresentMon 2.6, que vinha com o fuso trocado, agora é corrigido na leitura (as gravações do próprio Lotus não usam esse horário).
- **Gerador de quadros presumido ligado.** No Gothic, ligar o gerador pelo arquivo de configuração não liga de verdade, e mesmo assim o Lotus confiava só na opção "Uso o gerador de quadros neste jogo". Agora cada medição (Medir FPS e "Por que está travando?") compara os quadros mostrados na tela com os quadros que a placa desenhou de verdade (pelo Reflex do jogo). Se a opção e a medição não batem, o resultado e a tela do Modo Console avisam e dizem o que fazer. Quando o jogo não tem Reflex, o Lotus não arrisca palpite.

## 2.0.6-beta "Lotus 1.0.6 Beta" (27/11/2026)

Uma atualização focada em deixar os jogos mais lisos, com menos travadas e menos surpresas na hora de jogar.

### Novo
- **Botão "Desligar SCSKiller" na página do jogo.** O SCSKiller ajuda a evitar travadas preparando os shaders com antecedência, mas deixa um arquivo próprio na pasta do jogo que, em alguns jogos, pode causar pequenas travadas. Agora dá para desligar esse arquivo só no jogo que você quiser, com um toque, e deixar o jogo falar direto com a placa de vídeo. É **opcional**: o cartão explica quando vale a pena, nada muda até você apertar, nada é apagado e apertar de novo volta como estava. Também funciona com ReShade, OptiScaler e mods que usam o mesmo tipo de arquivo.
- **Fotos do jogo em tamanho grande.** Na página do jogo (em Meus Jogos e na Game list), clique numa foto para vê-la grande, em alta definição, ocupando a janela. Use as setas para ver as outras e Esc ou um clique fora para fechar.
- **Compressão de memória em Ferramentas › Windows em dia.** Mostra se a compressão de memória do Windows e o serviço SysMain estão ligados (alguns "otimizadores" desligam os dois) e oferece ligar, com sua confirmação. Com eles ligados, o Windows aproveita melhor a RAM e precisa buscar menos coisas no disco no meio do jogo, o que ajuda principalmente em PCs com 16 GB ou menos. Desfazer volta exatamente como estava.
- **A causa de cada travada no "Por que está travando?".** O Lotus agora mostra o que provavelmente causou cada travada: memória cheia, disco, placa de vídeo no limite ou processador. Assim você vê na hora onde está o problema e recebe a dica certa para resolver.
- **Cache de shaders da NVIDIA em Ferramentas › Drivers.** Mostra o tamanho do cache de shaders do driver e avisa se estiver desligado ou pequeno. Um cache bom evita que o jogo prepare os mesmos shaders de novo, o que reduz travadas. Só leitura: o Lotus não muda nada.

### Melhorado
- **RivaTuner pronto antes do jogo.** Agora o Lotus abre o RivaTuner assim que ele próprio inicia, se você usa o overlay, o Modo Console ou o limite de FPS. Assim esses recursos funcionam mesmo quando você abre o jogo pela Steam ou por outro lugar. E se um jogo abrir antes do RivaTuner, o Lotus avisa e mostra o que fazer.
- **Medição de quadros mais confiável.** A medição de FPS fica mais estável e, se algo impedir a leitura dos quadros, o Lotus avisa o motivo em vez de mostrar um resultado vazio.

## 2.0.5-beta "Lotus 1.0.5 Beta" (23/11/2026)

### Novo
- **Atalho do overlay no Lotus.** Em Meus Jogos › Overlay, escolha a tecla que mostra e esconde o overlay no jogo (Scroll Lock, Pause, Ctrl + F10, Ctrl + F11, Ctrl + Alt + F10, Ctrl + Alt + F11 ou Ctrl + Shift + O), sem abrir o RivaTuner nem o MSI Afterburner. O atalho fica guardado no próprio RivaTuner, então funciona mesmo com o Lotus fechado. Se o MSI Afterburner já usa uma tecla para isso, o Lotus mostra qual é e não deixa repetir a mesma, porque um programa desfaria o que o outro fez. "Nenhum" devolve o que o RivaTuner tinha antes.

### Corrigido
- **Overlay num PC com RivaTuner recém-instalado.** Num computador em que o RivaTuner foi instalado e ainda não tinha sido aberto, "Usar" em qualquer estilo de overlay dava "Não deu para trocar o estilo". O RivaTuner só cria a pasta de perfis e a lista de plugins na primeira vez que abre, e o Lotus não esperava por isso. Agora o Lotus cria o que falta e o estilo funciona de primeira. Testado num RivaTuner 7.3.7 recém-instalado e nunca aberto.

### Melhorado
- **Um clique deixa tudo pronto.** Ao clicar em "Usar" em qualquer estilo (não só nos premium), o Lotus ativa o editor de overlay do RivaTuner, liga a exibição do overlay, coloca o estilo e abre o RivaTuner (ou reabre, se já estava aberto). Tudo com **um único aviso do Windows**; antes, num PC comum, podiam aparecer dois (um do Lotus e outro do RivaTuner). Desfazer devolve as configurações que você tinha.
- **Mensagens mais claras.** Se a permissão do Windows for recusada (ao usar ou ao desfazer um estilo), o Lotus diz isso e explica o que fazer, inclusive quando a conta precisa da senha de um administrador. Se o RivaTuner for antigo e não tiver o editor de overlay, o Lotus pede para atualizá-lo, sem pedir permissão à toa.

## 2.0.4-beta "Lotus 1.0.4 Beta" (22/11/2026)

### Melhorado
- **FPS real no overlay Lotus Neon.** O número grande de FPS agora mostra quantos quadros **aparecem na tela** (PresentMon do próprio RivaTuner), e não quantos o jogo envia. Com o gerador de quadros, o envio sai em rajadas e o número e o gráfico antigos podiam enganar. O gráfico do Framepacer e os outros números continuam medidos quadro a quadro, para manter a fluidez. Com o gerador de quadros, o gráfico ainda pode virar um bloco cheio às vezes. Isso é do jeito que o RivaTuner mede, e a imagem na tela continua lisa.
- **Aviso na escolha do overlay.** Em Meus Jogos › Overlay, o quadro do Lotus Neon avisa que ele é o ideal para quem joga com gerador de quadros.

## 2.0.3-beta "Lotus 1.0.3 Beta" (22/11/2026)

### Novo
- **Gerador de quadros sem G-Sync/FreeSync.** Marque "Uso o gerador de quadros neste jogo" e salve no modo Automático. Com placa NVIDIA e monitor sem G-Sync/FreeSync, o Lotus liga o **V-Sync do driver NVIDIA só naquele jogo** e o **limitador Reflex do RivaTuner logo abaixo da taxa real do monitor**. Com o gerador ligado, os jogos travam o próprio V-Sync, e sem ele os quadros chegavam em pares e com rasgo (na prática pareciam a metade do FPS). Antes de mudar, o Lotus guarda como estava. Restaurar ou Desligar devolve o RivaTuner e o V-Sync do driver exatamente ao original.
- Medido no Gothic 1 Remake (RTX 5060, monitor de 75 Hz sem G-Sync, andando e girando a câmera): **sem rasgo, linha do frametime reta (pior 1% em 13,6 ms) e 59 ms de atraso do PC**. Comparações do mesmo teste: o modo antigo (Reflex sem V-Sync) dava quadros em pares com rasgo. O Scanline Sync (rasgo fora da tela) ficava liso, mas com 105 ms de atraso. A 60 Hz com gerador, as travadas ficaram iguais e o atraso subiu para 67 ms.

### Melhorado
- **Ao marcar o gerador de quadros** no cartão de apresentação do jogo, o ritmo volta sozinho para Automático (o único que funciona com o gerador numa placa NVIDIA), em vez de dar erro ao salvar.
- O "Rasgo fora da tela" (Resposta sem V-Sync / Scanline Sync) continua sendo usado **sem** gerador de quadros, quando sobra GPU.
## 2.0.2-beta "Lotus 1.0.2 Beta" (21/11/2026)

### Novo
- **Liberar memória ao abrir um jogo** (perfil Jogo, ligado por padrão, interruptor em "Ajustar o perfil Jogo"). Uma vez, quando o jogo abre: a RAM dos programas parados volta para o Windows (o jogo, a janela da frente, o Windows, drivers, antitrapaça, Steam/launchers, Discord e OBS ficam como estão), o Wallpaper Engine pausa e só os programas que **você** pôs em "Fechar antes de jogar" fecham normalmente, como no X. Quando o jogo fecha, o Wallpaper Engine volta e esses programas reabrem minimizados. Sem administrador e sem limpar o cache do Windows. A memória liberada é medida de verdade e aparece num aviso dentro do próprio Lotus quando você volta a ele ("Na partida de Stellar Blade, o Lotus liberou 2,4 GB de RAM para o jogo"), além de ficar no histórico das Ferramentas.
- **Nunca encolher.** Em Ferramentas › Liberar memória para jogar, o escudo ao lado de cada programa o deixa fora da liberação de memória: ele não é encolhido, fechado nem pausado (por exemplo, o app de música que você ouve jogando).
- **Dica de memória nos jogos (16 GB ou menos).** Em "Otimizar este jogo", PCs com 16 GB de RAM ou menos ganham uma dica para liberar memória antes de jogar, dizendo se o perfil Jogo já faz isso sozinho. Ela sobe na lista quando o jogo recomenda mais RAM do que o PC tem. No teste com Stellar Blade em 16 GB de RAM, as travadas acompanhavam a RAM livre perto de zero.
- **Lotus mais leve na bandeja.** Ao ir para a bandeja, o Lotus devolve ao Windows a memória que não está usando. Medido no PC de teste: de 337 MB para 27 MB em uso na RAM logo depois (cerca de 80 MB depois de 30 s). Tudo volta ao abrir a janela.

### Melhorado
- **Modo Console mais estável.** Sem FreeSync/G-Sync, o RivaTuner volta a ficar logo abaixo dos 60 Hz reais (59,99). Com o limite exatamente igual à taxa do monitor, os quadros faziam fila no V-Sync e a linha do framepacer oscilava. No teste com Stellar Blade, em 59,99 a linha ficou reta (1% low 60, 0,1% low 55).
- **Um limitador só.** Quando o RivaTuner já cuida do ritmo de um jogo Unreal, aplicar as configurações do Lotus agora desliga o limite de FPS do próprio jogo (Ilimitado), em vez de colocar o mesmo valor nos dois.

## 2.0.1-beta "Lotus 1.0.1 Beta" (21/11/2026)

### Melhorado
- **Modo Console.** O botão "60" do cartão Limite de FPS agora se chama Modo Console (com o ícone de controle). Ligado, coloca 60 FPS no jogo **e no RivaTuner** (antes o RivaTuner ficava em 59,99) e volta o ritmo para Fluidez, como num console: cada quadro fica na tela pelo mesmo tempo. Sem FreeSync/G-Sync, o monitor continua passando para 60 Hz só enquanto o jogo está na frente. Desligar volta ao que estava antes. Se você usa o gerador de quadros no jogo, o Lotus mantém o modo que funciona com ele.

## 2.0.0-beta "Lotus 1.0 Beta" (20/11/2026)

### Anúncio importante
- **O Lotus saiu da alpha: esta é a Lotus 1.0 Beta.** Tudo o que foi construído nas alphas (otimização reversível, Meus Jogos, ajustes gráficos por jogo, Lotus Score, Ferramentas, Backup de saves e o diário) agora está maduro para o dia a dia. Obrigado a todo mundo que testou!
- **Atualizações mais espaçadas.** A partir de agora as versões saem com mais tempo entre uma e outra: cada uma mais completa e mais testada. Correções importantes continuam saindo logo que precisar.
- **Seu Lotus atualiza sozinho para a beta**, como nas outras versões: seus jogos, diário, conquistas e configurações continuam como estão.

### Novo
- **Abertura animada.** Uma flor de lótus desenhada no próprio app se abre pétala por pétala, com brilho dourado e a marca. Completa (cerca de 3 s) na primeira vez e depois de cada atualização, curta (cerca de 1,4 s) nas outras. Clique ou Esc pula; Configurações › "Animação de abertura" desliga.
- **Conheça o Lotus.** Um guia com uma página para cada parte do app (Otimizar, Meus Jogos, Lotus Score, Ferramentas, Backup de saves e Meu diário), cada uma com uma animação curta, texto simples e o botão para experimentar na hora.
- **Primeira abertura num lugar só.** No mesmo guia você escolhe o idioma (Português ou English), conecta sua conta Steam ou escolhe nome e foto, escolhe tema e cor (com prévia ao vivo) e, se quiser, conecta o Google Drive para os backups de saves.
- **Novidades.** Depois de cada atualização, o Lotus mostra o que mudou na versão (sem internet). Dá para rever em Configurações › "Conheça o Lotus".

### Corrigido
- O aviso amarelo sobre a troca de Hz não aparece mais sem motivo: nem quando uma janela de administrador (Gerenciador de Tarefas, instaladores) fica na frente, nem quando o jogo já está nos Hz certos.

## 1.9.0-alpha "Lotus" (19/11/2026)

### Novo
- **Ajustes gráficos por jogo.** Em Meus Jogos › Otimizar, a qualidade, o upscaler e o limite de FPS agora mudam conforme o jogo e o seu PC (placa de vídeo, processador, memória, resolução e Hz). O Lotus mostra quantos FPS espera e de onde vem a estimativa; quando o PC não segura a taxa do monitor, baixa os gráficos primeiro.
- **Base com os 1000 jogos mais jogados da Steam** (só nomes das peças e números, sem textos da loja). Jogo fora da base: o Lotus busca os requisitos na Steam na hora, e o "Medir e ajustar" ensina o valor real do seu PC.
- **60 estilo console (opcional, por jogo).** Botão pequeno com ícone de controle no cartão Limite de FPS. Ligado, escolhe gráficos para 60 FPS e prepara o RivaTuner; sem FreeSync/G-Sync, o monitor passa para 60 Hz só enquanto o jogo está na frente. Desligar volta ao que estava.
- **Minecraft Java**: o Lotus pode gravar o limite de FPS e as distâncias de visão e simulação no perfil jogado por último (Modrinth, Prism, CurseForge ou .minecraft), com cópia do original. Shaders, Sodium e Iris não são alterados.

### Melhorado
- O cartão de upscaling diz o motivo em cada jogo: o jogo não tem upscaler, o PC já segura o FPS sem ele, ou a placa tem folga.
- Sem upscaler sugerido quando o jogo não tem nenhum; aviso quando a memória está abaixo do recomendado pelo jogo.

## 1.8.1-alpha "Lotus" (18/11/2026)

### Melhorado
- **Estúdio visual do monitor redesenhado.** Cabeçalho com imagem, cartões do monitor, sugestões por uso e iluminação com brilho, tom do branco, gama e intensidade.
- **Prévia da imagem mais realista.**
- **Botão Concluir** e **"Aplicar no monitor"** com confirmação "Manter?" de 15 segundos: se você não confirmar, o monitor volta sozinho ao que estava.

### Corrigido
- Erro de driver (DriverError) ao aplicar ajustes: agora há espera entre as escritas e novas tentativas.
- Removido o teste de 2 minutos no monitor inteiro.

## 1.8.0-alpha "Lotus" (16/11/2026)

### Novo
- **Estúdio visual do monitor (experimental).** Em Ferramentas › Bônus. Sugestões por uso (Dia a dia, Jogos, Edição, Filmes) e ambiente (normal, escuro, claro), com explicações curtas em cada controle.
- **Prévia local Antes/Depois** de brilho, contraste, gamma, branco e intensidade das cores, com linha arrastável (também por teclado) e imagens de cenas medievais. Arrastar **não envia comandos ao monitor**.
- **Testar no monitor inteiro** é uma ação separada, com confirmação, backup, tempo limite e reversão de segurança. Saturação global só quando o driver NVIDIA oferece controle compatível; HDR/Advanced Color ficam bloqueados.

### Corrigido
- Bloqueios da interface durante o ajuste, sessão interrompida ao minimizar e ícones sem contraste nos cartões selecionados.
- A prévia usa imagens reduzidas, buffers reaproveitados e descarta passos intermediários; parada, não consome processamento.

### Observação
- O ajuste é experimental e não substitui calibração com instrumento. Aplicação física depende do monitor e do driver; se não for possível confirmar a escrita, o Lotus avisa e reverte.

## 1.7.2-alpha "Lotus" (15/11/2026)

### Novo
- **Hz por jogo (opcional):** em Otimizar este jogo, escolha uma taxa suportada pelo monitor. Resolução mantida; a taxa anterior volta ao dar Alt+Tab ou fechar o jogo.
- **RivaTuner por jogo** com modo automático (Front Edge Sync; Reflex externo em NVIDIA compatível) e opções manuais (Back Edge, Async).
- Medição de frametime alinhada ao limitador, sem esconder travadas reais no gráfico.
- Rodapé reorganizado: restaurar originais, preparar shaders e iniciar o jogo.

### Corrigido
- Correção da calibração do Lotus Score (CPU), preservando o histórico; repita o teste para atualizar resultados afetados.
- Menos memória e retorno mais rápido do Lotus ao fechar jogos.

## 1.7.1-alpha "Lotus" (15/11/2026)

### Corrigido
- Retenção de páginas e imagens dos banners; imagens sob demanda; interface oculta liberada mais cedo.
- Fechamento do jogo detectado por evento, com prioridade normal restaurada antes de reconstruir a tela.
- Medição de GPU separada da espera de apresentação; flor Lotus nos testes de CPU, GPU, ajuste e prévia; Lotus Score recalibrado com histórico antigo identificado.

## 1.7.0-alpha "Lotus" (15/11/2026)

### Novo
- **Três overlays nativos do RivaTuner:** Equilíbrio (topo), Neon (canto direito) e Pulse (canto esquerdo), com arte transparente e framepacer rosa, sem CapFrameX nem renderizador auxiliar. Backup, verificação e rollback; o limite de FPS não é alterado.
- **Janela Lotus (experimental):** overlay em janela própria, sem injeção no jogo, com atalhos.
- **Ajuste da placa em etapas:** testar → comparar → aplicar pelo Afterburner → usar nos jogos, com profundidades Rápido, Equilibrado e Completo. Confere todos os pontos da curva e restaura se algo falhar.

### Corrigido
- Concorrência na fila de diagnóstico de RAM e no cancelamento do benchmark; painéis deixam de acumular eventos.
- Removidas a compactação completa e a expulsão periódica de memória do processo.

## 1.6.0-alpha "Lotus" (14/11/2026)

### Novo
- **Visual novo (3.0).** Início com destaque de ponta a ponta, biblioteca com capas em primeiro plano, Ferramentas em grupos com busca, kit de design único (tipografia, cantos, menus) e movimentos mais suaves. Cabeçalho da marca refeito.
- **Prontidão para jogar premium.** O anel grande do Início mostra o número com efeitos nas cores do tema e uma pílula clara ("Pronto para jogar"), atualizando ao vivo com custo mínimo. Novo **Raio-X para jogar** e Check-up do PC direto do Início.
- **Menu do perfil** (clique no seu nome, no canto inferior esquerdo) maior e centralizado.
- **Game list:** jogo em destaque no topo, abas com contagem, filtro de período (semana, mês, ano, sempre), troca mais rápida (as listas são buscadas antes) e o Lotus abre na última lista usada.
- **Lotus Score › FPS estimado** num painel com busca e cartões com capa. Base própria de **138 jogos** com fontes conferidas (TechSpot, GamersNexus e outras), **atualizada toda semana** pelo GitHub oficial, e **"Medido no seu PC"**: o FPS que você mediu aparece no lugar da estimativa e calibra as outras.
- **Otimizar com abas:** Perfis · Desempenho · Ajuste da placa · Restaurar. O antigo menu Desempenho agora fica aqui.
- **Perfil Jogo só durante o jogo.** Alto desempenho, gravação em segundo plano desligada e, se quiser, notificações em silêncio enquanto um jogo está aberto; tudo volta quando ele fecha. Nenhum programa é fechado. A linha do tempo "O que acontece quando você joga" mostra cada passo ao vivo. O perfil Personalizado saiu da tela.
- **Ajuste da placa (NVIDIA + MSI Afterburner).** Undervolt e overclock explicados (para que serve, o que muda, para quem é, o custo), pontos de partida por família de placa (RTX 20 a 50, GTX 16; valores para Radeon no Adrenalin) e o **ajuste automático**: o Lotus testa a placa como você deixou, o padrão, undervolts, memória e núcleo, 3 minutos por passo, para sozinho acima de 83 °C ou se o driver reiniciar, e sempre devolve a placa como estava. Você escolhe o que manter, e o Lotus aplica **só com um jogo aberto**, voltando ao padrão quando ele fecha (sem administrador). Também grava os perfis 1 (padrão) e 2 (ajuste) do Afterburner, com cópia e botão para voltar. No teste real (RTX 5060, Black Myth: Wukong a 75 FPS), o undervolt com overclock deu a mesma fluidez com cerca de 17 W e 5 °C a menos. Detalhes em `docs/LOTUS_GPU_TUNING.md`.
- **Overlay em quatro estilos com prévia:** Barra no topo, Cartão Neon, **Lateral** e **Pulse** (gerado nas cores do seu tema, com 1% e 0,1% low em destaque e o gráfico de frametime com a linha do seu limite de FPS). A troca reabre o RivaTuner sozinha e espera o jogo fechar se houver um aberto. Seus limites e perfis do RivaTuner continuam iguais.
- **Comparar (Desempenho)** mostra como os quadros chegaram à tela (apresentação direta ou composta pelo Windows, cerca de +1 quadro) e se a sua tela tem plano de vídeo extra (MPO). Ideia do CapFrameX (MIT), escrita para o Lotus.

### Corrigido
- Capas que não apareciam em jogos fora da Steam e no painel de FPS (agora também pela Wikipédia).
- Rótulo "Média" do overlay Lateral aparecia como "Mdia" (o RivaTuner não mostra acentos): agora "AVG".
- Botões do destaque legíveis nos temas claros, cartões alinhados e textos mais simples em várias telas.

## 1.5.3-alpha "Lotus" (12/11/2026)

### Melhorado
- **Linha do framepacer mais reta em monitor sem FreeSync/G-Sync.** O Lotus agora lê a taxa exata do monitor (por exemplo 74,973 Hz num monitor "75 Hz" por HDMI) e o botão Ligar do RivaTuner põe o limite logo abaixo dela (74,97). No teste com o Black Myth: Wukong Benchmark (RTX 5060), o desvio do frametime caiu de 1,59 para 0,73 ms e o quadro chegou à tela uns 4 ms mais cedo. Detalhes em `docs/LOTUS_FRAME_PACING.md`.
- **Vale para qualquer monitor, não só 75 Hz.** O limite segue a taxa real de cada PC: 59,99 num monitor de 60 Hz, 59,93 em 59,94 Hz, 143,85 em 143,856 Hz, 143,99 em 144 Hz e a metade exata quando o PC não aguenta a taxa cheia. Com FreeSync/G-Sync a regra continua 3 FPS abaixo da taxa. Se o Windows não informar a taxa exata, nada muda.
- **"Por que está travando?" avisa quando o limite de FPS está acima da taxa real do monitor**, o que faz os quadros esperarem na fila do V-Sync.
- Limites com casas decimais aparecem certos na tela (74,97, e não 75,0).
- Dicas mais claras: V-Sync ligado no jogo e o limite do próprio jogo acima do RivaTuner (ou desligado), nunca abaixo. Um limitador manda.
- O quadro "Limite de FPS" do Otimizar este jogo mostra também o limite do RivaTuner quando ele está ligado (por exemplo "75 no jogo · RivaTuner 74,97 FPS").
- Leitores de tela anunciam o nome do jogo em cada cartão e o botão de fechar do Otimizar este jogo.

## 1.5.2-alpha "Lotus" (12/11/2026)

### Corrigido
- **"Desfazer perfil" desfazia mais do que devia.** Ele também revertia mudanças antigas do histórico; no Perfil Jogo chegava a trocar o plano de energia para Equilibrado. Agora desfaz só o que a última aplicação do perfil mudou.
- **Uma mudança recusada pelo Windows travava o Otimizar** e bloqueava as mudanças seguintes. Agora o Lotus confere o que ficou no Windows e segue.
- **Erro na análise do perfil aparecia como "nada para mudar".** Agora o Lotus avisa, e itens que não puderam ser analisados aparecem na confirmação.
- Um erro em um item (por exemplo, na Inicialização) não trava mais a aba inteira.
- O resumo "Recursos do Windows para jogos" relê o Windows ao trocar de perfil.
- Textos no singular quando é uma só mudança ("1 alteração aplicada") e o nome certo do botão "Ajustar pelo Lotus" na explicação.

## 1.5.1-alpha "Lotus" (12/11/2026)

### Melhorado
- **Resposta (Reflex) em monitor sem FreeSync/G-Sync.** Em placa NVIDIA, o Ligar passa a usar o Reflex com V-Sync quando o jogo não tem folga: no teste com o Black Myth: Wukong Benchmark (RTX 5060, 75 Hz), o atraso caiu de 30 para 27 ms com a mesma firmeza da Fluidez.
- **"Dá para deixar mais bonito".** Quando a última análise mostra a placa com folga segurando o FPS do monitor, o Otimizar sugere subir um nível de qualidade ou um modo de DLSS/FSR mais bonito.
- **A última análise de cada jogo fica salva** e continua aparecendo depois de fechar e abrir o Lotus.
- Com o gerador de quadros marcado, o atraso do PC não aparece na análise, porque a medição não inclui o atraso do próprio gerador.

### Corrigido
- **Acentos no overlay.** O texto da análise no jogo saía como "AN :LISE" e "estvel". Agora sai sem acentos e legível.
- **Avisos presos na tela**, como "Abrindo…" depois que o jogo fechou.
- **O Lotus volta para a frente quando o jogo fecha.** Antes ele voltava para trás da Steam, e o resultado da análise e o "Onde eu parei?" ficavam escondidos.
- **Galeria de imagens da página do jogo** não prende mais a rolagem da página (para rolar as imagens, use Shift + roda do mouse).
- **Clicar em Meus Jogos** dentro da página de um jogo volta para a lista.
- Textos em Configurações e Otimizar que apontavam para um arquivo de programador ou para um botão que não existe no Início; o pedido de "teste completo do Lotus Score" aparecia mesmo com o teste feito.

## 1.5.0-alpha "Lotus" (12/11/2026)

### Novo
- **Tempo para zerar na página de cada jogo.** Na Game list e em Meus Jogos, a página do jogo mostra quanto tempo ele leva para zerar, segundo o HowLongToBeat: só a história, com extras e 100%, com link para o site. Funciona também para jogos que não estão no diário. Quando o jogo está no diário, o tempo fica salvo nele.
- **RivaTuner ao jogar.** Se o Lotus usa o RivaTuner no jogo (overlay ou limitador) e ele está fechado, o Lotus abre o RivaTuner antes do jogo. A permissão de administrador é pedida pelo próprio RivaTuner. Se ele não abrir, o jogo abre mesmo assim e o Lotus avisa.
- **Geração de quadros.** Na NVIDIA, Resposta (Reflex) passa a ser a opção principal, porque o DLSS Frame Generation não combina com outros limitadores. Na AMD e na Intel, o Lotus indica usar o limite do próprio jogo ou do driver. O Reflex só é oferecido em jogos Direct3D 11/12.
- **Fluidez com um botão.** No Otimizar de cada jogo, o cartão do RivaTuner tem só **Ligar** e **Desligar**. O Lotus escolhe o modo pelo seu monitor (taxa e FreeSync/G-Sync) e pela última análise, e diz o motivo: Fluidez (ritmo de console), Resposta (Reflex) ou a nova **Resposta sem V-Sync** (experimental), que deixa os quadros cravados como no V-Sync, mas sem o atraso dele, quando a placa tem folga.
- **Atraso do PC e quadro a quadro.** O "Por que está travando?" mede cada quadro pelo RivaTuner (sem pedir administrador) e, em jogos com Reflex, mostra o atraso entre o comando e a placa terminar o quadro, além de quanto a placa realmente trabalhou naquele jogo. Funciona para jogos abertos depois do Lotus; nos abertos antes, a medição continua como era.
- **Gerador de quadros só quando compensa.** O Lotus só sugere a geração de quadros com FreeSync/G-Sync em monitor de 120 Hz ou mais. Nos outros, a dica é deixá-la desligada: num teste em RTX 5060 com monitor de 75 Hz, ela subiu o atraso de 50 para 81 ms e piorou as quedas. A escolha continua sua: marcando "Uso o gerador de quadros" no cartão do RivaTuner, o Lotus para de insistir e ajusta o limitador para combinar com ele.
- **Limite global do RivaTuner** aparece no cartão do RivaTuner e no Otimizar. No "Por que está travando?", um FPS preso no limite passa a ser explicado como limite, e não como culpa da placa ou do processador.

### Corrigido
- **DLSS e geração de quadros em jogos Unreal** não eram reconhecidos (os arquivos ficam em pastas mais fundas). Agora aparecem nas etiquetas e nas dicas.
- **Topo da página do jogo vazio.** Às vezes a imagem grande do jogo travava no download sem dar erro, e o topo ficava só com a cor de fundo. Agora, se ela não carregar em 6 segundos, o Lotus usa o fundo da loja ou a capa menor.

### Por dentro
- O overlay de FPS respeita a trava de escrita do RivaTuner (SDK v2.14+), e a pasta do RivaTuner é lida do registro.

## 1.4.1-alpha "Lotus" (12/11/2026)

### Melhorado
- **Otimizar este jogo abre no centro da tela.** A barra lateral virou uma janela grande, com a arte do jogo maior, textos e valores recomendados mais legíveis e duas colunas quando há espaço: configurações e dicas à esquerda; fluidez, última análise e ferramentas à direita. Em janelas pequenas, tudo fica numa coluna só.

### Corrigido
- **Menu "…" dos jogos sem nomes.** Em Meus Jogos, o menu mostrava só os ícones. Agora aparecem "Editar nome e capa…" e "Remover da lista".
- **Botão "Otimizar" cortado** ("Otimiz") nos cartões de Meus Jogos.
- **Textos que passavam da borda** na janela Otimizar (última análise e título das dicas).

## 1.4.0-alpha "Lotus" (12/11/2026)

### Novo
- **Saves de milhares de jogos.** A Proteção de progresso passa a conhecer a pasta de saves de cerca de 17 mil jogos, pelo catálogo aberto **Ludusavi** (dados da PCGamingWiki). Jogos da Steam e da GOG são reconhecidos pelo código da loja; os de outras lojas, pelo nome exato, e nesse caso o Lotus pede para você conferir a pasta antes de proteger. O catálogo é atualizado no máximo uma vez por semana e só quando mudou.
- **Tempo para zerar.** O editor do diário mostra quanto tempo o jogo leva (história, com extras e 100%, do HowLongToBeat), e o "O que jogar agora?" passa a dizer quando falta pouco para zerar um jogo ou quando um jogo da lista dá para terminar em poucas noites.
- **Bateria do controle.** O Preparar e Jogar avisa quando o controle sem fio está com 20% ou menos. Carregando ou com cabo, nada é dito.
- **Processador no limite.** O "Por que está travando?" reconhece quando o processador reduz a própria velocidade (calor ou limite de energia) e, durante o jogo, um aviso discreto aparece uma vez se isso durar alguns minutos. Funciona sem administrador e sem drivers extras.
- **Driver de vídeo novo.** Uma vez por semana o Lotus confere no site da NVIDIA se saiu driver mais novo que o seu e avisa uma vez por versão, com o link da NVIDIA. Para AMD e Intel, avisa quando o driver tem mais de seis meses. Pode desligar em Configurações. O Lotus nunca baixa nem instala drivers.

### Corrigido
- **Capas em "Na sua lista" (Início) e no diário.** Jogos de outras lojas, adicionados à mão, do Lotus Ports e lançamentos recentes da Steam apareciam só com o nome. O Lotus agora encontra a capa sozinho, uma vez, sem mudar a ordem da lista. As capas do Lotus Ports chegam mesmo com o Lotus Ports fechado.
- **Programas sempre abertos não contam mais como "jogo aberto".** O Wallpaper Engine e os launchers (Steam, Epic e outros) impediam as tarefas que esperam o jogo fechar, como o tempo para zerar e o aviso de driver.

## 1.3.1-alpha "Lotus" (12/11/2026)

### Novo
- **Medir FPS dos jogos do Lotus Ports** (Configurações, desligado por padrão). Com a opção ligada, quando um jogo aberto pelo Lotus Ports está rodando, o Lotus mede os quadros por 60 segundos (começando 20 segundos depois de o jogo abrir) e o resultado entra no relatório da sessão. O PresentMon precisa de administrador, então o Windows pede confirmação a cada partida. Para nunca mais ser perguntado, coloque sua conta no grupo "Usuários de log de desempenho" (passo a passo em [docs/LOTUS_PORTS_INTEGRATION.md](docs/LOTUS_PORTS_INTEGRATION.md)). Com a opção desligada, nada muda: o Lotus nunca pede administrador sozinho.

### Por dentro
- Conferência automática de que o motor de temas do Lotus Ports continua igual ao do Lotus (cada app mantém sua própria escolha de tema; no Lotus Ports o padrão segue "Igual ao Lotus").
- Testes sem avisos de compilação.

## 1.3.0-alpha "Lotus" (07/11/2026)

### Novo
- **Lotus Ports chegou.** O app irmão de ports nativos de jogos clássicos está publicado, e a integração com o Lotus está completa.
  - **Convite no Início:** um cartão pequeno ("NOVO") abre uma tela que explica o que é o Lotus Ports. **Instalar** baixa a versão mais recente do GitHub oficial, confere o arquivo pelo SHA-256 publicado e abre o instalador do próprio Lotus Ports, onde você confirma, sem precisar de administrador. Se o arquivo não bater com a conferência, nada é aberto. Com o Lotus Ports instalado, o mesmo cartão o abre.
  - **Meus Jogos:** "Seus jogos do Lotus Ports" com **Jogar**. Com o Lotus Ports fechado, um aviso oferece abri-lo, e os jogos aparecem assim que ele responde.

### Melhorado
- **Pasta de instalação limpa:** o programa agora fica numa subpasta `app`, e a pasta do Lotus mostra só o atalho "Lotus" e o desinstalador (o mesmo modelo do Lotus Ports). Ao atualizar, os arquivos da organização antiga saem sozinhos. Atalhos, "Iniciar com o Windows" e a integração com o Lotus Ports são ajustados para o novo lugar.
## 1.2.2-alpha "Lotus" (06/11/2026)

- Revisão de bugs e otimização.

## 1.2.1-alpha "Lotus" (06/11/2026)

### Lotus Ports: em breve
- O **Lotus Ports**, app irmão de ports nativos de jogos clássicos, será lançado em breve. A integração já vem pronta no Lotus: quando ele chegar, seus jogos dele aparecem em Meus Jogos com **Jogar**, e o Lotus passa a ajudar com diagnóstico, dependências e sessões. Até lá, nada muda na sua tela.

### Melhorado
- **O instalador pede ao Windows para atualizar o cache de ícones**, para atalhos, menu Iniciar e barra de tarefas mostrarem sempre o ícone certo do Lotus.

## 1.2.0-alpha "Lotus" (06/11/2026)

### Novo
- **Integração com o Lotus Ports** (app irmão de ports nativos de jogos clássicos). Os dois conversam por um canal local só do seu usuário. Cada lado confere que o outro é mesmo o programa registrado, e nada é executado fora do que o protocolo prevê.
  - **Meus Jogos:** nova faixa "Seus jogos do Lotus Ports" (instalados e favoritos), com **Jogar** e **Abrir no Lotus Ports**. O Lotus Ports abre o jogo com as próprias conferências, ou a página do jogo se algo precisar da sua confirmação. A faixa só aparece com o Lotus Ports instalado e aberto.
  - **O Lotus ajuda o Lotus Ports:**
    - conferências do sistema no "Resolver": driver de vídeo, Vulkan, memória livre e espaço no disco;
    - dependências instaladas: Visual C++ 2015–2022, Vulkan, DirectX antigo e .NET Desktop;
    - mudanças recentes que o Lotus fez no PC;
    - perfil de hardware;
    - relatório da sessão: FPS médio, 1% low e travadas só quando a medição foi válida; senão, nenhum número.
  - **Ao jogar pelo Lotus Ports:** o Lotus vai para a bandeja e volta quando o jogo fecha, e a sessão entra no **diário** (com "Registrar minhas sessões" ligado).
  - **Segurança:** nenhum pedido do Lotus Ports altera o PC. Instalar dependências e sugestões automáticas ficam de fora até existirem com confirmação na interface do Lotus.
  - O Lotus Ports será lançado em breve.

## 1.1.1-alpha "Lotus" (04/11/2026)

### Melhorado
- **Ao abrir um jogo, o Lotus vai para a bandeja** (ícone ao lado do relógio) em vez de ficar minimizado na barra de tarefas, e **volta sozinho quando o jogo fecha**, do jeito que estava (maximizado continua maximizado).
  - Só volta se foi o próprio Lotus que se escondeu: se você abrir o Lotus pela bandeja durante o jogo, ele não some de novo nem muda nada quando o jogo fecha.
  - Se o jogo não chegar a abrir (launcher fechado, página da loja), o Lotus volta depois de alguns minutos.
  - Se o ícone da bandeja não estiver disponível, ele apenas minimiza, para nunca ficar inacessível.
  - A opção em Configurações passou a se chamar "Ir para a bandeja ao abrir um jogo" e continua podendo ser desligada.
## 1.1.0-alpha "Lotus" (04/11/2026)

A aba **Ferramentas** foi reconstruída em volta de um motor de manutenção. Todas as ferramentas seguem o mesmo fluxo:
1. detectar e analisar;
2. classificar o risco (baixo, revisão ou avançado);
3. recomendar;
4. pedir confirmação;
5. executar;
6. conferir de novo;
7. registrar e, quando possível, desfazer.

Abrir ou analisar nunca muda nada.

### Novo
- **Check-up do PC:** cartão em destaque no topo da aba. Um clique roda todas as análises (só leitura) e mostra o resultado em ordem: o que pede atenção, as dicas e o que está em ordem. Cada linha leva à ferramenta certa. Não há nota inventada.
- **Limpeza Inteligente** (substitui "Arquivos temporários"):
  - **O que analisa:** temporários do usuário e do Windows, despejos de falha, relatórios de erro, miniaturas, Lixeira, caches do Chrome/Edge/Brave/Opera/Opera GX/Firefox/Discord, caches das páginas da Steam e da Epic, registros antigos de apps e launchers, e falhas de jogos.
  - **O que mostra:** antes, o tamanho real e o risco de cada item; depois, o que saiu de fato, o que estava em uso e o que foi pulado.
  - **O que nunca toca:** saves, mods, configurações, cookies, sessões, senhas e caches de shader.
  - **Proteções:** caches de programas abertos são pulados; links não são seguidos; pastas do usuário e do sistema nunca são usadas inteiras. A Lixeira nunca vem marcada.
- **Memória e Processos** (substitui "Liberar memória"):
  - RAM e CPU reais de cada programa, com o local.
  - Fechar é normal; "Encerrar à força" é avançado e tem aviso próprio.
  - Lista "fechar antes de jogar", marcada com estrela.
  - Windows, antitrapaças, jogos e o Lotus (com RTSS, Afterburner e PresentMon) nunca podem ser fechados.
- **Arquivos e Armazenamento:**
  - espaço por disco, arquivos grandes, pastas que mais ocupam, duplicados comparados pelo conteúdo inteiro (SHA-256) e downloads com mais de 90 dias;
  - "Abrir local" no Explorer;
  - remover só manda para a Lixeira e sempre deixa uma cópia de cada duplicado;
  - arquivos do Windows e de programas ficam só para consulta.
- **Inicialização do Windows:** nome, editor, assinatura digital, caminho e mecanismo de cada item. Desligar e religar usam o mesmo desfazer do Otimizar. Não há "impacto" inventado.
- **Monitor na taxa certa:** mostra a taxa atual e a máxima do monitor. "Usar X Hz" e "Desfazer" usam o mesmo ajuste do Otimizar.
- **Recursos do Windows para jogos:** Modo de Jogo, gravação em segundo plano, otimizações em janela e agendamento de GPU, com o estado, um conselho e o ajuste reversível de cada um.
- **Por que meu jogo fechou?:**
  - lê as falhas e travamentos de jogos registrados pelo Windows;
  - cruza com o que aconteceu no mesmo minuto: driver de vídeo reiniciando, falta de memória, erro de hardware ou de disco;
  - explica a causa provável e o que fazer, com o código técnico para pedir suporte.
- **Windows em dia:** mostra se há reinício pendente do Windows Update e há quanto tempo o PC está ligado (com aviso sobre a Inicialização Rápida). Cria ponto de restauração do Windows; ele só aparece como criado se a lista do Windows realmente aumentar.
- **Saúde do Disco:**
  - modelo, tipo e conexão, capacidade, espaço e a saúde informada pelo Windows;
  - temperatura, desgaste, horas e erros quando o Windows libera, ou "Indisponível";
  - verificação do Windows `chkdsk /scan`, somente leitura;
  - nunca desfragmenta SSD.
- **Sistema** (no cartão Drivers):
  - processador, vídeo, RAM, placa-mãe, BIOS e Windows;
  - dispositivos com erro no Gerenciador de Dispositivos;
  - erros relevantes do Windows na última semana;
  - SFC e DISM com confirmação.
- **Desinstalar programas:** ordenar por nome, tamanho, data ou editor.
- **Internet e DNS:** histórico dos últimos testes, só com números medidos.
- **Overlays e travadas:** RAM e CPU reais de cada item. Launchers aparecem como informativos e RTSS, Afterburner e PresentMon como compatíveis.

### Melhorado
- **Início:** o aviso "Antes de começar" virou uma nota discreta no fim da tela, e a faixa "Seus jogos" usa a largura toda.

### Corrigido
- **Entrada "Iniciar com o Windows" do Lotus:** podia apontar para outra cópia do programa. Agora o Lotus instalado corrige o caminho sozinho, e builds de desenvolvimento nunca gravam essa entrada.

## 1.0.4-alpha "Lotus" (04/11/2026)

### Corrigido
- **Saves do Palworld (e de muitos outros jogos da Steam) não eram encontrados.**
  - Esses jogos guardam os saves fora da Steam (o Palworld usa `%LOCALAPPDATA%\Pal\Saved\SaveGames`) e só usam a Steam para sincronizar (o "Auto-Cloud").
  - Agora o Lotus lê o índice da própria Steam (`remotecache.vdf`), que lista cada arquivo de save e de qual pasta do Windows ele vem, e encontra a pasta certa sozinho, para qualquer jogo que use esse recurso.
  - Segurança: o Lotus nunca usa uma pasta genérica inteira (Documentos, AppData…), não aceita caminhos que saiam da pasta base e só considera pastas que existem e têm arquivos.
  - A lista de jogos conhecidos e a escolha manual da pasta continuam funcionando como antes.

## 1.0.3-alpha "Lotus" (04/11/2026)

### Novo
- **Adicionar jogo, do jeito certo:** procure o jogo na loja e o Lotus traz o nome e a capa, ou preencha do seu jeito com uma imagem sua.
  - O `.exe` é opcional, o que serve para jogos de outros launchers, como Minecraft pelo Modrinth.
  - A mesma janela também aparece na aba **Backup de saves**, para adicionar um jogo e já escolher a pasta dos saves.
- **Editar nome e capa** de qualquer jogo: pelo menu **"…"** de cada cartão em Meus Jogos. Dá para voltar à capa original quando quiser.
- **Remover da lista** ficou à mão no mesmo menu.
  - Jogos da loja só saem da lista (Reescanear traz de volta).
  - Jogos adicionados só pelo nome são apagados de vez.
  - Backups e diário nunca são apagados.

### Corrigido
- **"Escolher pasta…" desligado** quando o Lotus não encontrava a pasta de saves sozinho, exatamente quando ela mais faz falta.
- **Capa sumindo** no Backup de saves depois de desinstalar um jogo.
- **O Lotus demorava (ou não chegava) a minimizar** ao abrir um jogo.
  - Agora minimiza assim que você clica em Jogar.
  - Se o jogo não chegar a abrir, o Lotus volta depois de alguns minutos.
- **Faixa "Seus jogos" no Início** cortava o último jogo; agora rola para o lado.

## 1.0.2-alpha "Lotus" (31/10/2026)

### Corrigido
- **Capas borradas ou sumindo na Game list:** em vários lançamentos, a Steam guarda a capa vertical num endereço que muda, e o Lotus acabava esticando a imagem horizontal pequena.
  - Agora o Lotus pergunta à Steam o endereço exato da capa (600x900), várias capas numa consulta só, e guarda a resposta para as próximas vezes.
  - Se um jogo não tiver capa vertical, a imagem horizontal aparece inteira, sem cortar nem borrar.
  - Ao adicionar um desses jogos ao diário, ele também recebe a capa certa.

## 1.0.1-alpha "Lotus" (31/10/2026)

### Novo
- **O Lotus sai da frente quando o jogo abre:** minimiza sozinho e volta, do jeito que estava, quando o jogo fecha.
  - Funciona com jogos abertos pelo Lotus ou pela loja.
  - Se você mesmo minimizou ou escondeu o Lotus, ele não volta sozinho.
  - Chave "Minimizar ao abrir um jogo" em Configurações.
- **Game list com 250 jogos por lista** (antes eram 100).
- **Filtros com muito mais jogos:**
  - com um tipo escolhido, a lista mostra os jogos da aba atual, na posição deles, e completa com até 300 jogos populares daquele tipo;
  - preço e nota mínima também valem para esses jogos.

### Melhorado
- **Filtro por tipo mais certo:** usa a busca por marcadores da própria loja Steam, que considera só os marcadores principais de cada jogo e já vem ordenada por vendas. Jogos como Stardew Valley não aparecem mais em "Terror".
- **"Em alta"** agora mostra os mais jogados neste momento.
- A Game list passou a mostrar a nota das análises e quais jogos são gratuitos também nas listas da loja.

## 1.0.0-alpha "Lotus" (31/10/2026)

**A primeira versão 1.0 do Lotus (alpha).** Ela reúne tudo o que foi construído até aqui:
- Meus Jogos com "Preparar e Jogar" e "Onde eu parei?";
- otimização reversível;
- Lotus Score;
- Meu diário completo;
- Backup de saves;
- backup com Google Drive;
- atualizações automáticas pelo GitHub;
- temas.

O repositório também ganhou README novo com capturas de tela, Política de Privacidade, guia de contribuição, política de segurança e modelos de issue.

### Novo: filtros da Game list
- **Tipo de jogo:** uma janela nova com os tipos mais escolhidos pelos jogadores e, em "Avançado", mais de 100 gêneros e temas organizados em grupos: ação, aventura, RPG, estratégia, simulação, esportes e corrida, temas, visual e câmera, história, jogar sozinho ou com amigos, clima e estilo.
  - Tem busca e permite escolher vários tipos.
  - Mostra os jogos que têm qualquer um dos escolhidos ou todos eles ao mesmo tempo.
  - Os dados vêm da Steam, com cache de 3 dias.
- **Preço:** todos, só gratuitos ou **sem gratuitos**.
- Os filtros valem para todas as listas, inclusive **Mais vendidos**: dá para ver os mais vendidos de cada tipo, na ordem de vendas. A frase acima da lista mostra quantos jogos aparecem com os filtros.
- O sorteio "Não sei o que jogar" ficou mais simples: escolha só a dificuldade, e ele usa o tipo de jogo e o preço escolhidos na lista.

### Corrigido nesta versão
- Um envio ao Google Drive que precisasse de nova tentativa (instabilidade do Google) não conseguia reenviar o arquivo. Agora reenvia completo.
- A tela de Atualizações volta a procurar sozinha ao ser aberta depois de uma falha (por exemplo, sem internet).

### Google Drive funcionando
- **Conecte sua conta Google e pronto:** o Lotus abre o navegador, você escolhe a conta e autoriza. Nada de criar projetos ou credenciais: o Lotus já vem com o próprio registro no Google (projeto "Lotus", publicado).
- **Só a permissão mínima:** o Lotus pede apenas acesso aos arquivos que ele mesmo cria no Drive (`drive.file`). Ele não vê nenhum outro arquivo seu.
- **Pasta organizada:** os backups ficam em `Lotus/Backups` no seu Drive. O Lotus encontra a pasta que já criou antes (também em outro PC) e nunca duplica.
- **Enviar automaticamente:** escolha entre **só quando eu clicar**, **toda semana** ou **todo mês**. O Drive guarda as 5 cópias mais recentes.
- **Carregar backup do Drive:** lista os backups para restaurar neste PC, com opção de excluir.
- **Mensagens claras** quando o acesso expira ou é removido na conta Google (o Lotus pede para conectar de novo), sem internet, sem permissão, Drive cheio ou excesso de solicitações (o Lotus tenta de novo sozinho antes de avisar).
- **Segurança:** login no navegador com PKCE e verificação de estado, a credencial fica guardada protegida pelo Windows e "Desconectar" revoga o acesso no Google.
- Nova [Política de Privacidade](PRIVACY.md).
## 0.7.0-alpha "Lotus" (30/10/2026)

A partir desta versão o produto se chama só **Lotus** (o instalador é `Lotus-Setup-<versão>.exe`). Para atualizar a partir da 0.6, rode o instalador por cima: tudo continua como está.

### Novo: Atualizações (Configurações › Atualizações)
- **Procurar atualizações:** o Lotus compara a versão instalada com a mais nova publicada nas releases oficiais do GitHub.
- **Aviso de versão nova:** um aviso discreto com "Ver novidades" e um ponto em Configurações. O Lotus confere sozinho um pouco depois de abrir e a cada 12 horas.
- **Novidades na tela:** as notas da versão aparecem antes de você atualizar, com link para a página no GitHub.
- **Baixar e instalar com um clique**, com animação: um anel se enche em volta da flor do Lotus, com porcentagem, velocidade e tempo restante.
  - Cada instalador é conferido pelo SHA-256 publicado junto. Um arquivo diferente é descartado e nada é instalado.
  - O Lotus fecha, atualiza e abre de novo sozinho.
- **Atualizar automaticamente (opcional):** baixa sozinho e instala em seguida, sempre com aviso e opção de adiar, e nunca com um jogo aberto.
- Com "Efeitos de animação" desligado no Windows, o anel só se enche, sem brilho nem faísca.

### Backup do Lotus com os saves
- O arquivo `.lotusbackup` agora leva **a cópia mais recente e conferida de cada jogo protegido**.
- Ao restaurar (neste ou em outro PC), essa cópia volta para a aba **Backup de saves**, de onde você restaura no jogo quando quiser. Os saves do jogo nunca são trocados sem você confirmar.
- As cópias automáticas semanais continuam pequenas (não levam saves) e a prévia da restauração mostra quantos jogos têm saves no backup.

### Google Drive
- **Você decide quando enviar:** o Lotus nunca manda nada ao Drive sozinho. O Drive guarda as 5 cópias mais recentes para não ocupar espaço demais.
- **Carregar backup do Drive:** mostra os backups guardados no seu Drive para escolher qual restaurar, e cada um pode ser **excluído** do Drive.
- O backup enviado inclui o último save de cada jogo protegido.
- **Google Drive ativado:** basta clicar em "Conectar conta Google" e entrar pelo navegador. O Lotus nunca vê sua senha e só enxerga os arquivos que ele mesmo criou na pasta "Lotus Backups".

### Também
- A aba **Backup de saves** (no menu, abaixo da Game list) mostra todos os jogos em capas, com o selo de proteção, filtros, busca e os totais. Clique num jogo para ver, criar, restaurar ou excluir cópias.

## 0.6.0-alpha "Lotus New" (30/10/2026)

Esta versão é para quem joga sem tempo para configurar nada: o Lotus lembra onde você parou, confere o PC antes de jogar e guarda cópias dos seus saves.

### Novo: "Onde eu parei?"
- **Uma anotação por jogo** (até 600 caracteres), para lembrar o que estava fazendo mesmo semanas depois.
- Aparece em três lugares, sempre a mesma anotação:
  - no **Início**, em "Continuar jogando", com o botão "Ver anotação";
  - no **editor do diário**, na seção "Onde eu parei?" (funciona até para jogos que ainda não estão no diário);
  - no **painel do jogador**.
- **Ao fechar um jogo**, um aviso discreto pergunta se quer anotar, com "Agora não" e "Não perguntar novamente".
  - Se o Lotus estiver escondido ou o Windows em modo "não perturbe", o aviso espera você voltar.
  - Dá para desligar em Configurações.
- As anotações entram no arquivo `.lotusbackup`. Backups antigos continuam restaurando normalmente.

### Novo: "Preparar e Jogar"
- **Todo botão Jogar passa a conferir o PC antes de abrir o jogo**, em silêncio:
  - se o jogo ainda está instalado;
  - memória quase cheia ou pouco espaço livre no disco;
  - controle conectado (quando você pede, para aquele jogo);
  - avisos da proteção de saves.
- Só pergunta algo quando há um problema de verdade, e o jogo sempre pode ser aberto mesmo assim.
- **Perfil Jogo automático (opcional, por jogo):** você autoriza uma vez, vendo cada mudança. O Lotus aplica o perfil antes de jogar e desfaz depois, inclusive na próxima abertura se o PC ou o Lotus fecharem no meio.
- Cartão "Preparar e jogar" na página de cada jogo instalado e chave geral em Configurações.

### Novo: aba "Backup de saves"
- **Nova aba no menu, logo abaixo da Game list**, com todos os seus jogos em capas.
  - No topo, um destaque com o total de jogos protegidos, backups guardados e espaço usado.
  - Filtros Todos, Protegidos, Saves encontrados e Sem saves, com a contagem de cada um, e busca por nome.
  - Cada capa mostra um selo de estado (Protegido, Atenção, Saves encontrados, Sem saves) e quantos backups existem, com a data do último.
  - Jogos protegidos que foram desinstalados continuam na lista, para os backups não sumirem.
- **Ao clicar num jogo:** banner com a arte dele, estado e ações à esquerda, e a lista de backups à direita com Restaurar e Excluir.
- Na página de cada jogo, a linha "Backup de saves" tem o botão **Gerenciar**, que abre a aba direto naquele jogo.

### Novo: Proteção de progresso (saves)
- **Encontra a pasta de saves com segurança**, nunca adivinhando pelo nome do jogo:
  - catálogo de 18 jogos conhecidos da Steam (Stardew Valley, Elden Ring, Cyberpunk 2077, The Witcher 3, Baldur's Gate 3 e outros);
  - a pasta Steam Cloud do próprio jogo;
  - ou uma pasta que você escolher.
- **Ativar por jogo:** a proteção só conta como ligada depois que a primeira cópia é feita e conferida.
- **Backup automático depois de jogar:** espera o jogo fechar de verdade e só cria uma cópia nova se algo mudou. Guarda as últimas 3, 5 ou 10 cópias.
- **Cada cópia é conferida** arquivo por arquivo (SHA-256). Uma cópia incompleta ou danificada nunca é usada.
- **Restaurar com segurança:**
  - mostra arquivo por arquivo o que vai mudar;
  - exige o jogo fechado e avisa quando a nuvem da loja também sincroniza a pasta;
  - guarda antes uma cópia de como seus saves estão agora;
  - se algo falhar no meio, devolve tudo como estava;
  - se o Lotus fechar durante a restauração, avisa na próxima abertura e oferece "Recuperar estado anterior".
- As cópias ficam só neste PC, em `%LOCALAPPDATA%\Lotus\SaveBackups`. Não vão para a internet, para o Google Drive nem para o `.lotusbackup`, que leva apenas as configurações.
- **Não funciona para todos os jogos:** jogos do Xbox / Game Pass guardam os saves num local protegido da Microsoft, e o Lotus não mexe neles.

### Animações mais fluidas
- Todas as animações (contadores, barras de XP e de progresso, anéis de nota, retrospectiva, avisos) agora acompanham a taxa de atualização da tela e só rodam enquanto algo se mexe.
- Painéis e janelas abrem e fecham com as mesmas curvas suaves. As páginas entram com uma leve aproximação.
- A configuração de animações do Windows é respeitada em todo o app.

### Corrigido
- Os ícones das sensações no editor do diário apareciam como quadrados (□□□□).
- No tutorial, as cores e os temas prontos aparecem juntos de novo: escolher um desmarca o outro.
- Configurações gravadas por versões anteriores não perdem mais os valores padrão das opções novas.

## 0.5.0-alpha "Lotus New" (30/10/2026)

Esta versão é sobre o **visual**: o Lotus passa a ter temas completos e editáveis, com fundos animados.

### Novo: temas
- **Galeria com 12 temas prontos**, cada um com cores e fundo animado próprios:
  - escuros: Lotus Rosé, Synthwave, Cyberpunk, Aurora, Oceano, Floresta, Ouro Real, Monocromático e Vampiro;
  - claros: Sakura, Gelo e Porcelana.
- **Estúdio de temas** (Configurações › Aparência › Criar tema):
  - cinco cores à sua escolha: fundo, superfície, texto, destaque e detalhe;
  - base escura ou clara e "Começar de uma cor", que monta o tema inteiro a partir de uma cor;
  - transparência dos cartões, para o fundo aparecer por trás;
  - o app inteiro funciona como prévia ao vivo enquanto você edita; "Cancelar" pergunta antes de descartar.
- **Leitura garantida:** o Lotus confere o contraste de cada texto (padrão WCAG), inclusive com cartões transparentes, ajusta sozinho o que ficaria ilegível e avisa o que mudou. Em destaques claros (amarelo neon, verde-menta), os botões usam texto escuro.
- **Fundos animados:**
  - degradê de 2 a 5 cores, pétalas caindo, aurora, partículas, ondas neon ou a flor de lótus original;
  - velocidade, intensidade e granulado ajustáveis;
  - pausam com a janela minimizada ou inativa e ficam parados com "Reduzir animações".
- **Compartilhar temas:** "Copiar código" gera um texto para mandar numa conversa; "Colar código" aplica o tema e o guarda em "Meus temas" (com usar, editar, copiar e excluir).
- O banner de destaque acompanha as cores do tema.
- **O logo do Lotus nunca muda:** flor, nome e "PLAY BETTER." mantêm as cores da marca em qualquer tema.

### Tutorial inicial melhorado
- As boas-vindas mostram as 5 etapas reais (perfil, objetivo, visual, programas e pronto).
- "Seu visual" ganhou **6 temas prontos** aplicados ao vivo, além dos modos e cores. Escolher um tema pronto desmarca a cor, e escolher uma cor desmarca o tema pronto (volta ao modo anterior).
- Programas recomendados em duas colunas, sem precisar rolar.
- O tour final mostra o **Meu diário** (sessões que entram sozinhas, "O que jogar agora?" e retrospectiva) no lugar do exemplo "preparar e jogar", e o "Por que está travando?" cita os overlays.

### Corrigido
- O fundo animado não recomeça mais a cada mudança de preferência (por exemplo, ao mexer no volume).
- Botões principais e superfícies de destaque usam a cor de texto calculada pelo tema, em vez de branco fixo.

## 0.4.0-alpha "Lotus New" (30/10/2026)

Esta versão é sobre o **Meu diário**: ficou mais bonito, mais esperto e passou a trabalhar sozinho enquanto você joga.

### Novo no diário
- **Três jeitos de ver os jogos:** grade de capas, lista detalhada ou tabela com colunas ordenáveis. O Lotus lembra a escolha.
- **Filtros:**
  - por gênero, plataforma, loja, faixa de nota e ano, montados a partir dos seus próprios jogos;
  - os filtros ativos aparecem por escrito;
  - **filtros salvos** com nome, guardados no arquivo do diário e incluídos no backup.
- **Meu Top 4:** quatro favoritos escolhidos por você, em destaque.
- **Capas especiais:**
  - brilho e faixa "PLATINA" para jogos platinados;
  - moldura e selo dourados para nota 10;
  - capa esmaecida para jogos abandonados.
- **Topo do perfil compacto ou completo**, à sua escolha, para os jogos virem primeiro.
- **Sessões automáticas:**
  - com um jogo da biblioteca aberto, o Lotus anota o tempo e as datas no diário e avisa perto do relógio quando a sessão termina;
  - funciona também com jogos da Epic e da GOG;
  - "Quero jogar" e "Pausado" passam para "Jogando"; jogos concluídos ou abandonados mantêm o status;
  - pode ser desligado em Configurações.
- **O que jogar agora?** Sugere um jogo da sua lista pelo tempo que você tem (pouco, algumas horas, bastante), pelo clima (relaxar, desafio, história, ação) e pelas notas que você costuma dar. Sempre diz o porquê e tem o botão "Outra sugestão".
- **Promoções da sua lista:**
  - jogos de "Quero jogar" em promoção na Steam aparecem no diário com o desconto e o preço;
  - quando surge uma promoção nova, chega um aviso discreto perto do relógio.
- **Aba Estatísticas:**
  - números principais: jogos, concluídos, horas, nota média, tempo médio até concluir, horas por jogo concluído;
  - gráficos: horas por mês (as sessões registradas caem no mês exato), distribuição das notas, gêneros favoritos, plataformas, médias por categoria, sensações e dificuldade.
- **Retrospectiva do ano:**
  - telas no estilo stories: horas, jogos, gênero do ano, o jogo que mais prendeu você, maior nota e sensação do ano;
  - termina num cartão-resumo que vira imagem (em Imagens\Lotus) para compartilhar.

### Editor de jogo redesenhado
- **Banner** com a arte oficial da loja de onde o jogo veio (Steam, Epic ou GOG), em movimento suave.
- **Nota** num anel colorido com rótulo, de "Ruim" a "Obra-prima".
- **Status ilustrados**, cada um na sua cor.
- Duas colunas que se empilham em janelas estreitas.
- **Detalhes novos:**
  - notas por categoria (história, jogabilidade, gráficos, som), com "usar a média";
  - sensações (empolgante, relaxante, desafiador...);
  - dificuldade em que jogou;
  - outras zeradas, cada uma com datas, horas e plataforma.

### Novo no PC e nos jogos
- **Overlays e travadas** (Ferramentas):
  - mostra o que costuma causar travadas: Discord com aceleração de hardware, overlays da NVIDIA e da AMD, captura do Xbox, Overwolf, Medal, OBS, papéis de parede animados e apps de RGB;
  - explica como desligar cada um. Nada é alterado pelo Lotus;
  - também entra como causa no "Por que está travando?".
- **Prioridade ao jogo** (opcional, em Configurações):
  - com um jogo aberto, ele fica acima do normal, e navegadores, launchers e apps de sincronização ficam abaixo do normal;
  - tudo volta como estava quando o jogo fecha ou o Lotus é encerrado;
  - o Discord nunca é alterado.

### Corrigido
- A cópia das configurações originais de cada jogo agora é gravada de forma segura. Antes, uma queda de energia no meio da gravação podia deixar uma cópia cortada que o "Restaurar" devolveria ao jogo.
- A busca de jogos e o FPS estimado não falham mais quando o cache da Steam não pode ser gravado (arquivo bloqueado ou disco cheio).
- Leitura das artes das lojas fora da tela principal, sem travadinhas ao abrir o editor.
- Média de notas igual no topo do diário e nas estatísticas.

## 0.3.1-alpha "Lotus New" (29/10/2026)

### Novo
- **Otimizar este jogo:** painel lateral em Meus Jogos (botão Otimizar de cada jogo). Reúne:
  - o que o jogo tem, lido dos arquivos dele: DLSS, Geração de quadros, FSR, XeSS e o motor;
  - as configurações para o seu PC e o FPS esperado pelo seu Lotus Score;
  - os ajustes dentro do jogo em ordem de impacto, com o nome das opções nos menus;
  - a última análise em jogo, aplicar ou restaurar configurações e pré-carregar shaders.
- **Fluidez e resposta**, pelo RivaTuner, num perfil só daquele jogo e com desfazer:
  - **Fluidez (estilo console):** ritmo de quadros cravado e linha do framepacer reta, em qualquer placa;
  - **Resposta:** limitador NVIDIA Reflex, com menos atraso, inclusive em jogos sem Reflex no menu.
- **FreeSync/G-Sync.** O Lotus pergunta uma vez, antes da primeira análise. Numa placa NVIDIA, o driver responde sozinho. Na AMD e na Intel, a identificação do monitor indica se há suporte e o Lotus recomenda ativar.
- **Limite de FPS pelo monitor de cada jogador:**
  - **com FreeSync/G-Sync:** 3 FPS abaixo da taxa;
  - **sem:** a própria taxa ou uma fração exata dela (por exemplo 37,5 em 75 Hz), com V-Sync, sem trepidação. Vale para monitores de 165, 240 Hz ou mais.
- **Modo leve:** com um jogo aberto, ou com o Lotus minimizado, ele entra no modo eficiência do Windows, baixa a prioridade e devolve memória (cerca de 20 MB minimizado). Nunca reduz nada durante uma medição.
- **Restaurar o Lotus** (Configurações › Segurança e restauração): volta ao início sem apagar nada. Faz uma cópia de segurança antes e guarda os dados antigos.
- **Tutorial inicial** redesenhado, com exemplos em cada passo e escolha de tema.
- **Instalador** com o visual do Lotus.

### Melhorado
- **Análise em jogo (Ctrl + Shift + L):**
  - textos reescritos;
  - barra de progresso dentro do jogo;
  - resultado com FPS médio, 1% low, travadas e uma dica.
- **Barra de título** limpa, com o selo "Jogando agora" quando um jogo está aberto.
- **Game list** com até 100 jogos por lista e carregamento aos poucos.
- **Imagens** carregadas no tamanho em que aparecem, o que reduz o uso de memória.
- **Detecção de jogo aberto** com uma única varredura leve de processos.

### Corrigido
- Perfis de jogo do RivaTuner agora usam o nome que ele reconhece (`<jogo>.exe.cfg`).
- A geração de quadros não é mais sugerida em monitor sem FreeSync/G-Sync.
- As dicas não parecem mais opções selecionáveis.
- O modo leve não interfere no Lotus Score, nas medições nem na análise em jogo.

## 0.3.0-alpha "Lotus New" (28/10/2026)

- **Visual novo:** navegação lateral, temas Escuro, Claro (porcelana rosé), Sistema e Grafite, e cores de destaque.
- **Otimizar:** perfis com confirmação animada ao aplicar ou trocar.
- **Lotus Score:**
  - notas de gráficos e CPU, estabilidade e sensores;
  - FPS estimado por jogo, com busca de qualquer jogo da Steam e fontes;
  - gargalo.
- **Meus Jogos:** aba Overlay e Jogar direto da capa.
- **Meu diário:** 14 medalhas com critério e progresso; o editor pede confirmação antes de descartar alterações.
- **Desempenho:** Comparar em duas colunas.
