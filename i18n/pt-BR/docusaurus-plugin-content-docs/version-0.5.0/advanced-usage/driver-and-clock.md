---
sidebar_position: 6
description: Onde as máquinas fazem o tick no player loop, o relógio com que são marcadas, e como rodar uma você mesmo.
---

# O Driver e o Relógio

`StateMachineDriver` se instala no player loop, então não há componente a adicionar nem ordem de execução de scripts a acertar. Ele faz o tick de toda máquina registrada em **uma passada**, logo depois do `FixedUpdate` dos scripts e antes do passo de física:

* qualquer coisa que escreve input no `FixedUpdate` já rodou quando uma máquina o lê;
* o que quer que um estado defina é simulado pela física no mesmo passo.

Ele chama `OnFrame` logo depois do `Update` dos scripts, uma vez por frame renderizado, marcado com o último passo simulado, inclusive nos frames que não rodaram nenhum passo fixo. Veja [Simulação e Apresentação](./simulation-and-presentation.md).

```mermaid
flowchart LR
    subgraph Fixed["Fase de FixedUpdate, uma vez por passo fixo"]
        direction LR
        F1["FixedUpdate dos scripts<br/>writers definem o input"] --> F2["Driver<br/>toda máquina: transição, depois OnTick"] --> F3["Física<br/>simula o que os estados definiram"]
    end
    subgraph Frame["Fase de Update, uma vez por frame"]
        direction LR
        U1["Update dos scripts"] --> U2["Driver<br/>toda máquina: OnFrame"]
    end
    Fixed --> Frame
```

Um único loop sobre todas as máquinas substitui um `FixedUpdate` por personagem. A ordem em que as máquinas fazem o tick não é especificada, então uma máquina nunca depende de outra ter feito o tick antes neste passo. Quando duas máquinas interagem, uma deixa algo no contexto da outra que espera até ser tomado, do jeito que as caixas do [exemplo](../samples/ellen-state-machine.md#the-breakable-boxes) tomam o dano pendente.

Uma máquina cujo estado lança uma exceção loga a exceção e segue em frente no próximo passo; um estado quebrado nunca congela todos os outros personagens.

## O relógio {/* #the-clock */}

Os ticks vêm de `StateMachineDriver.Clock`, um `IStateMachineClock`:

```cs
public interface IStateMachineClock
{
    uint Tick { get; }  // o passo sendo simulado durante a fase fixa; o próximo fora dela
}
```

O padrão, `CountingClock`, conta passos fixos e avança no fim da fase de fixed update. Aponte o driver para um relógio que o seu projeto já tem, como um tick de netcode, para que as máquinas de estados e todo o resto concordem sobre o que é "este passo":

```cs
StateMachineDriver.Clock = myNetcodeClock;
```

Quando o [fixed-input](./fixed-input.md) está instalado, o relógio dele é usado automaticamente.

### Entrando no modo de jogo {/* #entering-play-mode */}

Entrar no modo de jogo esquece todas as máquinas registradas, restaura o relógio para o padrão e começa a contagem em `0`. Isso vale também com **Enter Play Mode Options** e o domain reload desabilitado, então as máquinas e o relógio de uma sessão anterior nunca podem passar para a seguinte.

Então defina um relógio customizado a cada sessão, antes de qualquer máquina iniciar, por exemplo a partir de um método `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]`, do jeito que a integração com o fixed-input faz.

## Rodando uma máquina você mesmo {/* #running-a-machine-yourself */}

`StateMachineHost` é opcional. Sem ele, faça o mesmo você mesmo:

```cs
var machine = new RuntimeStateMachine<CharacterContext>(asset, context);
machine.Start(StateMachineDriver.Clock.Tick);
StateMachineDriver.Register(machine);

// ...e quando o personagem for embora:
StateMachineDriver.Unregister(machine);
machine.Stop(StateMachineDriver.Clock.Tick);
```

O construtor falha imediatamente, em vez de no primeiro tick, se o asset foi construído para outro tipo de contexto.

Uma máquina registrada começa a fazer o tick no próximo passo, mesmo quando é registrada durante um tick. `Unregister` é seguro de chamar a partir de um callback de estado, e para uma máquina que não está registrada. Depois que o registro cresceu até o seu tamanho de trabalho, registrar e cancelar o registro não alocam nada.

Uma máquina que não está registrada pode fazer o tick manualmente, a partir de um loop que o projeto controla, de um teste ou de um replay:

```cs
machine.Tick(tick);   // no máximo uma transição, depois OnTick
machine.Frame(tick);  // apenas OnFrame; nunca muda de estado
```

### RuntimeStateMachine {/* #runtimestatemachine */}

| Membro | |
|---|---|
| `Start(tick)` | Entra no estado inicial, apenas com `OnEnter`. Lança uma exceção se a máquina já está rodando, ou se Entry não tem para onde ir. |
| `Tick(tick)` | Um passo fixo: no máximo uma transição, depois o `OnTick` do estado ativo. |
| `Frame(tick)` | O `OnFrame` do estado ativo. Não faz nada quando não está rodando. |
| `Stop(tick)` | Sai do estado ativo com `OnExit`. Não faz nada quando não está rodando. |
| `IsRunning` | Se a máquina tem um estado ativo. |
| `ActiveState` | O índice do estado ativo no asset, ou `StateInfo.None`. |
| `ActiveStateName` | O título do estado ativo, para debug. |
| `EnteredTick` | O tick em que o estado ativo foi entrado. |
| `IsRegistered` | Se o driver está fazendo o tick desta máquina. |
| `Asset`, `Context` | Com o que ela foi construída. |
| `Owner` | Quem roda a máquina, para os diagnósticos, como o nome do personagem. O host o define. |
| `DebugContext` | O objeto para o qual os diagnósticos apontam no console, como o GameObject do personagem. O host o define. |

### StateMachineDriver {/* #statemachinedriver */}

| Membro | |
|---|---|
| `Register(machine)` | Faz o tick de uma máquina rodando a cada passo fixo, até que ela tenha o registro cancelado. |
| `Unregister(machine)` | Para de fazer o tick de uma máquina. |
| `Clock` | O relógio com que todo tick é marcado. Pode ser alterado. O padrão é um `CountingClock`. |
| `HasCustomClock` | Se um relógio diferente do padrão está em uso. |
| `Count` | Quantas máquinas estão registradas. |
| `IsInstalled` | Se as entradas do driver estão presentes no player loop. |
| `Reinstall()` | Coloca as entradas do driver de volta no player loop atual. |

## Quando outro pacote substitui o player loop {/* #when-another-package-replaces-the-player-loop */}

O driver lê o player loop **atual** quando se instala, então ele mantém os sistemas dos outros pacotes. Se outro pacote depois substituir o loop por uma cópia tirada antes de o driver se instalar, as máquinas param de fazer o tick: chame `StateMachineDriver.Reinstall()` depois que o outro pacote tiver se instalado.

As suas entradas são identificadas por `StateMachineDriver.StateMachineFixedTick`, `StateMachineFrame` e `StateMachineClockAdvance`, para um projeto que monta o seu player loop manualmente.
