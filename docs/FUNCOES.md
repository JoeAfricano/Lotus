# Guia das funções do Lotus

Aqui está, parte por parte, tudo o que o Lotus faz. Para uma visão rápida, volte ao [README](../README.md).

## 🕹️ Modo Lotus (novo na 2.0, em desenvolvimento)

Para entrar, clique no botão **"Modo Lotus"** na barra de título ou aperte **F11**. Depois de uma abertura animada, tudo funciona pelo controle: **LB/RB** trocam de aba, **A** abre e **B** volta.

- **Início:** o jogo da vez aparece em destaque, com o fundo passando imagens dele. Logo abaixo ficam seus jogos e a **Linha do tempo**, com o que você jogou por último.
- **Biblioteca:** todos os seus jogos, com filtro por loja.
- **Descobrir:** a Game list adaptada para o controle. Você navega pelos mais vendidos, em alta, lançamentos, em breve e outras listas (100 jogos por vez), busca com o teclado na tela e marca **"Quero jogar"** para baixar depois. A página de cada jogo mostra imagens, avaliações, tempo para zerar e dificuldade.
- **Diário:** o seu Meu diário, para consultar do sofá. Para editar, use o Lotus normal.
- **Página do jogo:** imagens, o cartão do diário e um botão para escolher entre **Modo PC** e **Modo Console**.
- **Guardar jogo:** durante a partida, segure os **dois botões do meio** do controle e escolha "Guardar jogo". O jogo congela, sai da tela e libera a memória que estava usando. Quando você escolhe **Continuar**, ele volta na mesma cena, com a imagem clareando e o som voltando aos poucos.
  - Com **Desligar guardando**, o PC hiberna. Ao ligar de novo, o Modo Lotus abre direto no jogo, pronto para continuar.
  - Se você fechar um jogo guardado ou desligar o PC sem hibernar, o Lotus avisa antes: nesse caso, o jogo volta pelo último save dele, e não pela cena exata.
  - Dá para desligar essa função nas opções do Modo Lotus. Jogos online e com antitrapaça nunca são guardados.
- **A tela não muda à toa:** abrir o Modo Lotus não mexe nos Hz. A taxa só muda quando você escolhe o Modo Console, e volta ao normal quando o jogo fecha.

## ⚡ Otimizar o PC

Essa parte tem quatro abas: **Perfis**, **Desempenho**, **Ajuste da placa** e **Restaurar**.

- **Perfis Jogo e Diário.** Antes de aplicar um perfil, o Lotus mostra cada mudança que vai fazer. O **perfil Jogo só vale enquanto um jogo está aberto**: ele ativa o plano Alto desempenho, desliga a gravação em segundo plano e, se você quiser, silencia as notificações. Os programas pesados passam a ter prioridade menor. Quando o jogo fecha, tudo é desfeito.
- **Liberar memória ao abrir um jogo** (vem ligado). No momento em que o jogo abre, o Lotus devolve ao Windows a memória dos programas que estão parados, pausa o Wallpaper Engine e fecha normalmente só os programas da sua lista "Fechar antes de jogar". No fim, ele mostra quanto liberou, e tudo volta quando o jogo fecha. Programas marcados com o escudo "Nunca encolher" ficam de fora.
  - Em PCs com 16 GB de RAM ou menos, o "Otimizar este jogo" também traz uma dica de memória.
  - Minimizado na bandeja, o próprio Lotus devolve a memória que não está usando.
  - A linha do tempo "O que acontece quando você joga" mostra cada um desses passos ao vivo.
- **Tudo pode ser desfeito.** Nada muda no Windows sem você confirmar, e cada mudança fica registrada na aba Restaurar.
- **Ajuste da placa** (placas NVIDIA, com o MSI Afterburner instalado). Primeiro, o Lotus explica em palavras simples o que são undervolt e overclock, para que servem e para quem valem a pena. Depois, o **ajuste automático** testa a placa em vários passos: do jeito que você deixou, no padrão, com undervolts e com ajustes de memória e núcleo. Cada passo roda 3 minutos sob carga e o teste para sozinho se a placa passar de 83 °C ou se o driver reiniciar. No fim, a placa sempre volta ao estado anterior e você vê o resultado de cada passo.
  - Você escolhe o ajuste que quer manter, e o Lotus só o aplica **enquanto um jogo está aberto**, voltando ao padrão quando ele fecha.
  - Ele também grava os perfis 1 (padrão) e 2 (seu ajuste) no Afterburner, guardando uma cópia dos perfis antigos e um botão para voltar a eles. Resultados reais estão em [LOTUS_GPU_TUNING.md](LOTUS_GPU_TUNING.md).
- **Inicialização.** Mostra os programas que abrem junto com o Windows e deixa você desligar cada um, sempre com confirmação.

## 🎮 Meus Jogos

### Sua biblioteca

- Reúne os jogos da Steam, Epic, GOG e outras lojas. Dá para jogar direto pela capa e ter um perfil diferente para cada jogo.
- **Adicione qualquer jogo** procurando pelo nome na loja (o Lotus traz nome e capa sozinho) ou do seu jeito, apontando o `.exe` se quiser. Pelo menu "…" de cada jogo, você **edita nome e capa** ou remove o jogo.
- **Preparar e jogar:** antes de abrir o jogo, o Lotus confere em silêncio se ele ainda está instalado, se há memória e espaço em disco e se o controle está pronto. Ele só pergunta algo quando encontra um problema de verdade. Se você autorizar para aquele jogo, também aplica o perfil Jogo e desfaz tudo depois.
- **Bateria do controle:** o Preparar e jogar avisa quando o controle sem fio está com 20% ou menos. Isso funciona com controles que informam a bateria ao Windows.
- **Onde eu parei?** Uma anotação curta por jogo, que aparece no Início ("Continuar jogando"), no diário e no painel do jogador. Se você quiser, o Lotus pergunta quando o jogo fecha.

### Seus saves

- **Saves de milhares de jogos:** o Lotus sabe onde ficam os saves de cerca de 19 mil jogos, graças ao catálogo aberto Ludusavi (feito a partir do PCGamingWiki), que é atualizado toda semana. Nos jogos da Steam e da GOG, ele reconhece o jogo pelo código da loja. Nas outras lojas, usa o nome exato e pede para você conferir a pasta.
- **Proteção de progresso** (aba **Backup de saves**, com seus jogos em capas, filtros e totais): o Lotus encontra a pasta de saves com segurança, pelo catálogo, pela Steam Cloud ou pela pasta que você escolher, e guarda uma cópia conferida depois de cada sessão. Na hora de restaurar, ele mostra o que vai mudar, faz antes uma cópia do estado atual e volta atrás sozinho se algo der errado. Também avisa se há saves mais novos que o backup ou se o jogo passou a usar a pasta de outro usuário da Steam. Se um save encolher para menos da metade, a última cópia completa continua guardada. Essas cópias ficam só no seu PC. Jogos do Xbox / Game Pass ainda não são suportados.

### Otimizar este jogo

É uma janela grande, no centro da tela, que reúne tudo o que dá para ajustar num jogo. Quando cabe, ela se divide em duas colunas: de um lado as configurações e dicas, do outro a fluidez, a última análise e as ferramentas.

- **O que o jogo tem:** lendo os arquivos do jogo, o Lotus descobre se ele traz DLSS, geração de quadros, FSR ou XeSS, e qual motor usa (Unreal, Unity…).
- **Configurações para o seu PC:** qualidade, texturas, upscaling e limite de FPS recomendados.
- **FPS esperado,** calculado a partir do seu Lotus Score.
- **Ajustes dentro do jogo,** do que mais pesa para o que menos pesa, com o nome exato das opções nos menus do jogo.
- **Última análise em jogo,** um botão para aplicar ou restaurar as configurações (quando o Lotus sabe editar o arquivo daquele jogo) e outro para pré-carregar shaders.

### Escolha seu jeito de jogar

Logo abaixo das recomendações, um painel grande mostra o modo em foco: a taxa da tela, o limite e a sincronia do RivaTuner e uma prévia ilustrativa do ritmo dos quadros (marcada como prévia). A troca rápida no topo só mostra cada modo, sem aplicar nada. Embaixo ficam três cartões:

- **Modo PC:** usa a taxa mais alta da tela, com o limite do RivaTuner logo abaixo dela.
- **Modo Console:** 60 Hz com limite de 59,99 e gráficos pensados para 60 FPS firmes. Se o monitor não tem FreeSync/G-Sync, ele vai para 60 Hz só enquanto o jogo está na frente e volta quando o jogo fecha.
- **Personalizado:** você escolhe a taxa, o limitador, se prefere "linha reta" ou "menor latência" e a latência máxima que aceita.

A opção "Desejo usar FrameGen neste jogo" adapta os cartões para quem usa geração de quadros. Tudo pede confirmação e se desfaz quando você escolhe outro modo.

### Taxa da tela e limite de FPS

- **Hz por jogo** (opcional, vem desligado): você pode escolher uma taxa que o monitor suporta, como 60 Hz num monitor de 75 Hz. O Lotus mantém a resolução e a cor, troca a taxa só com o jogo na frente e **volta à taxa anterior no Alt+Tab ou quando o jogo fecha**. Salvar só deixa preparado, nada muda na área de trabalho. Não é garantia de ganho: depende do jogo e do PC.
- **Limite de FPS pelo seu monitor:**
  - Com FreeSync/G-Sync, o limite fica 3 FPS abaixo da taxa do monitor.
  - Sem eles, o limite fica logo abaixo da taxa **real** do monitor, que o Lotus lê do Windows (por exemplo, 74,97 num monitor de 74,973 Hz), ou numa fração exata dela. O V-Sync fica ligado no jogo, e o limite do próprio jogo fica acima disso ou desligado, para que o RivaTuner comande. Assim os quadros não fazem fila: a linha do gráfico fica reta e o atraso cai.
  - Quando o RivaTuner cuida de um jogo Unreal, aplicar as configurações deixa o limite interno do jogo em Ilimitado, para não haver dois limitadores brigando.
  - O "Por que está travando?" avisa quando o limite está acima da taxa real do monitor.
- **Qual limitador o RivaTuner usa:** nos Modos PC e Console, o padrão é a sincronia pela borda da frente (front edge sync), que deixa o ritmo dos quadros mais regular e funciona em qualquer placa. Com geração de quadros numa placa NVIDIA, o Lotus usa o Reflex, que é o único que funciona junto com ela. Nas placas NVIDIA, o Reflex também aparece como sugestão no Personalizado, para quem prefere menos atraso. Back Edge e Async continuam disponíveis manualmente. Vale saber que o Reflex do RivaTuner não é igual ao Reflex do próprio jogo.
  - Durante a partida, o Lotus confere uma vez qual limitador está em uso (sem pedir administrador). Numa placa NVIDIA, ele oferece uma única vez testar o Reflex na próxima partida, e "Agora não" encerra o aviso para aquele jogo.
  - Todas essas mudanças ficam num perfil do RivaTuner só daquele jogo. "Desativar e restaurar" devolve o perfil exatamente como era.
- **Modo Console confiável:** cada troca de taxa fica registrada. O Lotus confere a taxa por 10 segundos, pede de novo até 3 vezes se ela não pegar, e o ícone perto do relógio avisa quando o modo deveria estar ativo e não está.
- **FreeSync/G-Sync:** o Lotus pergunta só uma vez. Numa placa NVIDIA, o próprio driver responde. Na AMD e na Intel, o Lotus lê a identificação do monitor (EDID) para saber se ele suporta e recomenda ativar.
- **Geração de quadros:** na NVIDIA, o Reflex é a opção principal. Na AMD e na Intel, o Lotus indica usar o limite do jogo ou do driver.

### Overlay de FPS

O overlay usa o RivaTuner e tem vários estilos, todos com prévia: **Equilíbrio** (no topo), **Neon** (canto direito) e **Pulse** (canto esquerdo), feitos direto no RivaTuner, além de **Lateral** e da **Janela Lotus**. Os estilos antigos (**Barra no topo**, **Cartão Neon**, **Lateral** e **Pulse**) continuam disponíveis e são gerados nas cores do seu tema, com 1% e 0,1% low em destaque e o gráfico de frametime com a linha do seu limite de FPS.

- Todos os estilos podem mostrar a latência, como "LAT 46 ms". É a PC Latency, contada do mesmo jeito que no NVIDIA App, e aparece "LAT --" quando o jogo não tem Reflex. A opção fica em Meus Jogos › Overlay e vem desligada.
- A Janela Lotus é experimental: é uma janela do próprio Lotus, que não injeta nada no jogo. Ela mostra a latência ao lado do frametime e tem atalhos (Ctrl+Alt+O e Ctrl+Alt+tecla).
- Ao trocar de estilo, o Lotus reabre o RivaTuner sozinho, sem mexer nos seus limites e perfis. Se houver um jogo aberto, a troca espera ele fechar. Quando o RivaTuner é necessário, o Lotus o abre antes do jogo.

## 📈 Análise em jogo (Ctrl + Shift + L)

- Com o atalho, o Lotus mede o jogo por 30 segundos, mostrando uma barra de progresso na própria tela do jogo.
- No fim, o resultado aparece ali mesmo: FPS médio, 1% low, número de travadas, a causa mais provável e uma dica. Em jogos com Reflex, mostra também a latência (mediana e p95). Para cada travada, indica se a culpa foi do processador, da placa, da memória ou do disco, e avisa se o limite do jogo está abaixo da taxa da tela.
- Os detalhes ficam guardados em Meus Jogos › Otimizar.
- **Processador no limite:** o Lotus percebe quando o processador reduz a velocidade por calor ou por limite de energia (sem precisar de administrador) e, se isso durar alguns minutos, avisa uma vez durante o jogo.

## 📊 Lotus Score

- **Teste de processador e placa de vídeo,** com notas separadas para cada um. Ele também mostra se o resultado foi estável entre as rodadas e o que os sensores marcaram durante o teste.
- **FPS estimado** por jogo, resolução e predefinição gráfica, num painel com busca e cartões com capa. A base tem 138 jogos com fontes conferidas (TechSpot, GamersNexus e outras) e é atualizada toda semana pelo GitHub oficial. Para qualquer outro jogo, o Lotus usa os requisitos da Steam. As fontes e o grau de confiança aparecem sempre.
- **Medido no seu PC:** quando você mede um jogo de verdade, o FPS medido substitui a estimativa e ajuda a calibrar as outras.
- **Gargalo:** mostra o que limita o desempenho em cada resolução.

## 🧪 Ajuste da placa em etapas (NVIDIA + MSI Afterburner, experimental)

- O ajuste segue quatro etapas: **testar** (padrão, undervolt e overclock), **comparar** os resultados medidos em cartões, **aplicar** pelo Afterburner e **usar nos jogos**. Só selecionar um cartão não muda nada na placa.
- Você escolhe a profundidade do teste: **Rápido** (cerca de 6 a 8 minutos, uma triagem), **Equilibrado** (15 a 20 minutos) ou **Completo** (45 a 60 minutos ou mais). Um teste curto não garante estabilidade em sessões longas.
- O Lotus confere todos os pontos da curva, restaura sozinho se algo falhar e nunca começa o teste com um jogo da biblioteca aberto. **É por sua conta e risco:** se você não se sente seguro, não use.

## ⏱️ Desempenho (dentro de Otimizar)

- Mostra o uso de processador, RAM, placa de vídeo e memória de vídeo ao vivo.
- **Comparar:** mede o FPS real com o PresentMon e compara uma sessão com outra. Também mostra como os quadros chegaram à tela: direto (**apresentação direta**) ou passando pelo Windows (**composta**, o que costuma somar cerca de um quadro de atraso). E diz se a sua tela usa um plano de vídeo extra (MPO).

## 🛒 Game list

- As listas da Steam (em alta, mais bem avaliados, mais vendidos, lançamentos e em breve) ficam em abas, com um jogo em destaque no topo e até 250 jogos numa rolagem contínua. Dá para filtrar por período (semana, mês, ano ou sempre), e o Lotus abre na última lista que você usou.
- **Tipo de jogo:** uma janela mostra os tipos mais procurados. Em "Avançado", aparecem mais de 100 gêneros e temas, organizados em grupos (ação, RPG, estratégia, simulação, visual, jogar com amigos…). Você pode escolher vários e ver jogos que tenham qualquer um deles ou todos ao mesmo tempo.
- **Preço:** todos, só gratuitos ou sem os gratuitos. Também dá para ordenar, definir uma nota mínima e esconder os jogos que você já tem.
- Os filtros valem para todas as listas, inclusive **Mais vendidos** (que passa a mostrar os mais vendidos daquele tipo), e a lista é completada com até 300 jogos populares do tipo escolhido.
- Você também pode buscar na loja inteira ou usar o sorteio "Não sei o que jogar", que respeita os mesmos filtros e a dificuldade escolhida.

## 📔 Meu diário

- **Três jeitos de ver seus jogos:** grade de capas, lista detalhada ou tabela com colunas que você ordena. O Lotus lembra qual você prefere.
- **Filtros** por gênero, plataforma, loja, faixa de nota e ano, montados a partir dos seus próprios jogos. Você pode salvar combinações de filtros com um nome.
- **Meu Top 4** deixa seus favoritos em destaque, e os jogos platinados, com nota 10 ou abandonados ganham **capas especiais**.
- O topo do perfil pode ser **compacto ou completo**, como você preferir.
- **Editor:** cada jogo ganha um banner com a arte oficial da loja (Steam, Epic ou GOG), a nota num anel colorido (de Ruim a Obra-prima), status ilustrados, notas por categoria, sensações, dificuldade e o registro de **outras zeradas**, com datas e horas.
- **Sessões automáticas:** enquanto um jogo da biblioteca está aberto, o Lotus anota o tempo e as datas no diário. Dá para desligar em Configurações.
- **Tempo para zerar:** quanto leva a história, a história com extras e o 100%, segundo o HowLongToBeat. Aparece na página de cada jogo (Game list e Meus Jogos) e no editor do diário.
- **O que jogar agora?** O Lotus sugere um jogo da sua própria lista a partir do tempo que você tem, do clima que você quer e das notas que você costuma dar, e sempre explica o porquê.
- **Promoções da sua lista:** quando um jogo do seu "Quero jogar" entra em promoção na Steam, ele aparece no diário, com um aviso discreto perto do relógio.
- **Estatísticas:** horas por mês (com base nas sessões reais), distribuição das notas, gêneros, plataformas, médias por categoria, sensações e dificuldade.
- **Retrospectiva do ano:** telas no estilo stories e um cartão-resumo que vira imagem para compartilhar.
- **Medalhas e conquistas:** 14 medalhas com critério e progresso, mais 54 conquistas do Lotus. As conquistas da Steam são lidas do próprio PC, sem precisar de login.

## 🧰 Ferramentas

Tudo fica na aba Ferramentas, em cartões. Abrir uma ferramenta ou rodar uma análise nunca muda nada. Quando há uma ação de verdade, o Lotus pede confirmação e mostra o nível de risco: baixo, para revisar ou avançado.

- **Check-up do PC:** com um clique, roda todas as análises (só leitura) e separa o que pede atenção, as dicas e o que já está em ordem, com atalho para a ferramenta certa.
- **Limpeza Inteligente:** apaga temporários, caches de navegadores (Chrome, Edge, Brave, Opera, Opera GX e Firefox), do Discord, da Steam e da Epic, registros antigos e relatórios de erro. Mostra o tamanho real antes e o que saiu de fato depois. Nunca toca em saves, mods, cookies, senhas, sessões ou caches de shader, e pula os caches de programas abertos e os arquivos em uso.
- **Memória e Processos:** mostra quanta RAM e CPU cada programa usa de verdade. Você pode fechar um programa do jeito normal (ou forçar, com aviso) e montar a lista "Fechar antes de jogar". O Windows, os antitrapaças, os jogos e o próprio Lotus ficam protegidos.
- **Arquivos e Armazenamento:** encontra arquivos grandes, as pastas que mais ocupam, arquivos duplicados (comparando o conteúdo) e downloads antigos. Tudo vai só para a Lixeira, e sempre fica uma cópia.
- **Inicialização do Windows:** mostra quem fez cada programa, se ele tem assinatura digital, onde está e de que forma abre com o Windows. Você desliga ou religa cada item, com opção de desfazer.
- **Monitor na taxa certa** e **Recursos do Windows para jogos:** compara a taxa atual do monitor com a máxima que ele aceita e mostra o Modo de Jogo, a gravação em segundo plano, as otimizações em janela e o agendamento de GPU, com ajustes que podem ser desfeitos.
- **Por que meu jogo fechou?** Cruza as falhas de jogos registradas pelo Windows com o que aconteceu no mesmo minuto (driver de vídeo, memória, disco, hardware) e explica a causa mais provável.
- **Driver de vídeo novo:** uma vez por semana, o Lotus confere no site da NVIDIA se saiu um driver novo e avisa uma vez por versão. Na AMD e na Intel, avisa quando o driver tem mais de seis meses. Ele nunca baixa nem instala drivers.
- **Windows em dia:** mostra se há um reinício pendente, há quanto tempo o PC está ligado e o ponto de restauração do Windows.
- **Saúde do Disco, Drivers e Sistema:** usa os dados do próprio Windows (o que não estiver disponível aparece como indisponível), lista dispositivos com problema e erros recentes, e roda chkdsk /scan, SFC e DISM, sempre com confirmação.
- **Estúdio visual do monitor** (experimental, em Bônus): você escolhe para que usa o monitor (Dia a dia, Jogos, Edição ou Filmes) e como é o ambiente, e o Lotus sugere um ponto de partida. Os ajustes de Sombras, Luzes e Cores aparecem numa **prévia local**, com cenas medievais e uma linha de **Antes/Depois**. Enquanto você arrasta os controles, **nada é enviado ao monitor**. Isso só acontece em **Testar no monitor inteiro**, com confirmação, backup e volta automática em até 2 minutos. A saturação geral só funciona em placas NVIDIA compatíveis, e o HDR fica bloqueado. Não substitui uma calibração com instrumento.
- E ainda: **Desinstalar programas** (com busca e ordenação), **Internet e DNS** (com histórico) e **Overlays e travadas**, que mostra a RAM e a CPU de cada overlay e marca RTSS, Afterburner e PresentMon como compatíveis.

## 🎨 Temas

- **Uma galeria só:** os modos Escuro, Claro, Grafite e Sistema, os temas prontos (Sakura, Synthwave, Cyberpunk, Aurora, Oceano, Floresta, Ouro Real, Monocromático, Vampiro e Gelo) e os "Meus temas". O tema em uso aparece marcado, e dá para filtrar por escuros, claros e seus.
- **Cor dos botões:** uma fileira de cores que vale para qualquer tema. Ao lado do tema em uso, um botão volta para o que você usava antes.
- **Criar um tema, aba Simples:** três passos, claro ou escuro, uma cor e o fundo. O app inteiro serve de prévia ao vivo.
- **Aba Avançado:** cores de cada parte (com opções prontas), cartões e fundo animado. "Combinar as cores para mim" acerta tudo a partir da cor principal.
- **Texto sempre legível:** o Lotus confere o contraste (pelo padrão WCAG), corrige sozinho o que ficaria difícil de ler e avisa o que mudou.
- **Fundos animados:** degradê de 2 a 5 cores, pétalas, aurora, partículas, ondas neon ou a flor de lótus, com controle de velocidade, intensidade e granulado. Eles pausam quando a janela não está em uso e respeitam a opção "Reduzir animações".
- **Compartilhar:** cada tema vira um código que você copia e cola numa conversa. Os temas que você cria ficam em "Meus temas".
- O logo do Lotus mantém as cores da marca em qualquer tema.

## ⚙️ Configurações e conta

- O Lotus está em português e inglês.
- **Backup:** gera um arquivo `.lotusbackup` com seus dados, os jogos que você adicionou e o último save protegido de cada jogo (e a última cópia completa, se o save encolheu). Se você conectar sua conta do **Google Drive**, ele também guarda uma cópia na pasta `Lotus/Backups`, quando você quiser, toda semana ou todo mês. Dali dá para carregar ou excluir backups. O Lotus só enxerga os arquivos que ele mesmo criou. Veja a [Política de Privacidade](../PRIVACY.md).
- **Atualizações:** o Lotus procura a versão mais nova nas releases do GitHub, mostra as novidades, baixa, confere o SHA-256 e reinstala sozinho. Se quiser, ele atualiza automaticamente, mas nunca com um jogo aberto.
- **Restaurar o Lotus:** volta o app ao estado inicial sem apagar nada. Antes, ele faz uma cópia e guarda os dados antigos.
- **Primeira abertura:** depois de uma abertura animada, o guia "Conheça o Lotus" ajuda a escolher idioma, conta Steam (ou nome e foto), tema e cor, conectar o Google Drive e conhecer cada parte do app. Depois de cada atualização, a página **Novidades** mostra o que mudou.

## 🪶 Leve enquanto você joga

- Com um jogo aberto, ou com o Lotus minimizado, ele entra no **modo eficiência** do Windows, baixa a própria prioridade e devolve a memória que não está usando (minimizado, fica em cerca de 20 MB).
- Quando você volta para a janela, tudo é recarregado.
- Durante uma medição, ele nunca reduz nada, para não atrapalhar o resultado.
- **Sai da frente:** quando um jogo abre, o Lotus vai para a bandeja (some da barra de tarefas) e volta sozinho quando o jogo fecha. Dá para desligar em Configurações.
- **Prioridade ao jogo** (opcional, em Configurações): o jogo ganha prioridade acima do normal, e navegadores, launchers e apps de sincronização ficam abaixo. Tudo volta ao que era quando o jogo fecha. O Discord não é alterado.

