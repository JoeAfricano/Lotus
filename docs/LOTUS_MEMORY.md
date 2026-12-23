# Memória do Lotus: como medir e o que já foi corrigido

## Teste de vazamento (`tools\Test-LotusLeak.ps1`)

Abre o build Debug como instância de desenvolvimento (`--dev-instance`) e não muda nada no Windows. Depois:

1. Percorre o menu lateral por UI Automation: Meus Jogos, Otimizar, Game list, Ferramentas, Diário e Início. Nunca clica em Jogar, Continuar, Instalar ou Sair.
2. Minimiza o app, que libera as telas, roda a coleta de lixo e devolve a memória ao Windows. A memória lida no log fica como linha de base.
3. Faz N voltas no menu e minimiza de novo.

O teste falha (código de saída 1) em dois casos:

- a memória privada cresce mais de 8 MB por volta;
- depois da limpeza, sobram mais de 2 telas vivas. A linha de log `Leak check: live pages N` só existe no build Debug.

```powershell
dotnet build Lotus.slnx -c Debug -p:Platform=x64
powershell -ExecutionPolicy Bypass -File tools\Test-LotusLeak.ps1 -Loops 10
```

A linha `First half / Second half` separa um custo pago uma vez (só na primeira metade) de um vazamento (as duas metades crescem igual).

Opções:

- `-Pages nav-tools,nav-home` mede só essas seções, para achar a culpada.
- `-MaxMbPerLoop` e `-MaxLivePages` mudam os limites.

Para ver o que prende um objeto: `dotnet-dump collect -p <pid>`, depois `dumpheap -stat -type Lotus.App` e `gcroot <endereço>`.

## O que prendia memória (dezembro de 2026)

| Causa | Correção |
|---|---|
| Timer cujo Tick alcança o próprio timer: um ciclo nativo↔gerenciado que o GC não enxerga | Soltar o Tick no Unloaded de verdade (`!IsLoaded`) |
| Controles inscritos em view models que vivem com a janela (TaskProgressView, PowerProfilesPanel) | `WhileShown.Hook`: inscrito só enquanto está na tela |
| Listas ligadas a coleções que vivem com a janela | Desligar o `ItemsSource` quando a tela sai |
| Uma tela nova a cada visita | A janela guarda uma tela por seção (`MainWindow.ShowRoute`) e descarta todas ao trocar o idioma ou o tema, e no modo leve |
| Brilho do anel de prontidão do Início: a máscara refeita a cada quadro da animação do anel (cerca de 15 MB por visita) | O brilho usa uma cópia parada do arco, atualizada no máximo duas vezes por animação |
| Listas, filtros e planos refeitos a cada visita mesmo iguais (Game list, Diário, Otimizar, Início) | Só refaz quando o conteúdo muda |
| Game list com todas as capas criadas de uma vez (até 250) | `ItemsRepeater`: só existem as capas perto da tela |

Resultado em 10 voltas pelas seis seções: crescimento de cerca de 20 MB por volta antes das correções, cerca de 6 MB depois. Com uma tela por seção, a troca de tela levou de 4 a 5 ms (mediana).
