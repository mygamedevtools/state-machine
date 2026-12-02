---
sidebar_position: 2
description: O que acontece em um passo fixo, e qual transição dispara.
---

# Um Tick

A cada passo fixo, para cada máquina:

1. **No máximo uma transição.** O runner verifica, da mais geral para a mais específica:
   - toda transição de **Any State** no canvas raiz;
   - para cada [submáquina](./sub-machines.md) em volta do estado ativo, da mais externa para a mais interna: as transições desenhadas a partir da sua caixa, depois o seu próprio Any State;
   - as transições do próprio estado ativo, na ordem em que foram criadas.

   A primeira regra que passa dispara: as suas condições verdadeiras recebem `OnTaken`, o estado antigo recebe `OnExit`, o novo estado recebe `OnEnter`. Uma transição para a caixa de uma submáquina ou para uma Exit continua pelo Entry ou pelas rotas da caixa no mesmo tick, e termina em um estado.
2. **`OnTick`** para os hooks das submáquinas em volta do estado ativo, da mais externa para a mais interna, depois para o estado que está ativo agora.

```mermaid
flowchart LR
    T([Passo fixo]) --> A{Alguma regra de Any State passa?}
    A -->|sim| F[Dispara]
    A -->|não| B{"Alguma regra de submáquina passa?<br/>da mais externa"}
    B -->|sim| F
    B -->|não| S{Alguma regra própria passa?<br/>na ordem de criação}
    S -->|sim| F
    S -->|não| K
    F --> O["OnTaken → OnExit → OnEnter"]
    O --> K[OnTick]
```

Sem submáquinas, o passo do meio fica vazio: Any State, depois as regras do próprio estado.

Isso é tudo o que um passo fixo faz. A apresentação acontece à parte, no `OnFrame` do estado ativo, uma vez por frame renderizado: veja [Simulação e Apresentação](./simulation-and-presentation.md).

Um estado sempre recebe um `OnTick` antes de poder ser deixado, então nenhum estado é jamais entrado e saído sem rodar. Isso inclui o estado inicial: o primeiro tick depois de `Start` apenas o roda.

## Por que as transições vêm primeiro {/* #why-transitions-come-first */}

Reagir é o que um jogador sente. Um aperto ou um golpe é tratado no passo em que chega, e a morte interrompe antes de o estado antigo agir de novo.

O preço é que um estado que encerra a si mesmo a partir do seu próprio `OnTick` tem efeito um tick depois, 20 ms a 50 Hz:

| Passo | O que acontece |
|---|---|
| `T` | `Dashing.OnTick` termina o dash e define `Dash.Finished`. |
| `T + 1` | `Dashing → Idle` passa em `Dash Finished` e dispara. `Idle.OnTick` roda. |

## Uma regra {/* #a-rule */}

Uma transição pode ter várias **regras**, e uma regra várias **condições**, combinadas com os grupos And e Or do Graph Toolkit. Uma transição dispara quando **qualquer uma** das suas regras passa. Então `Hurt → Locomotion` pode sair depois de 22 ticks *ou* assim que houver input de movimento quando o knockback acabar, como duas regras em uma mesma transição.

Quando uma regra dispara, `OnTaken` roda apenas nas suas condições que eram verdadeiras: toda condição sob um And, e as que passaram sob um Or. Em uma regra `Attack Pressed` AND `Ticks In State ≥ 8`, o aperto recebe `OnTaken` e é consumido. Toda condição verdadeira é encontrada primeiro e só então avisada, então uma condição consumindo input não consegue mudar quais das suas irmãs contaram como verdadeiras. Leituras simples, como Ticks In State e [valores de contexto](./context-values.md), não têm nada a consumir.

Uma **regra vazia nunca dispara**. O Graph Toolkit já avisa sobre uma transição sem condições, e o runtime concorda: uma regra inacabada não é "always".

## StateInfo {/* #stateinfo */}

Todo callback recebe um `StateInfo`, passado com `in`, então lê-lo não copia nada e não aloca nada. Ele guarda os fatos da máquina, nunca os do jogo:

| Membro | |
|---|---|
| `Tick` | O passo fixo sendo simulado. |
| `EnteredTick` | O passo em que o estado ativo foi entrado. |
| `TicksInState` | Quantos passos se passaram desde que o estado ativo foi entrado. Zero no passo em que foi entrado. |
| `Previous` | No `OnEnter`, o índice do estado que foi deixado, ou `StateInfo.None` para o estado inicial. |
| `Next` | No `OnTaken` e no `OnExit`, o índice do estado prestes a ser entrado, ou `StateInfo.None` quando a máquina para. |

`Previous` e `Next` são índices no asset; `StateMachineAsset.GetStateName(index)` transforma um deles no título do estado, para debug.

## Iniciando e parando {/* #starting-and-stopping */}

**Start** verifica as transições de Entry uma vez, do mesmo jeito que as de qualquer outro estado, e entra no estado para o qual a primeira regra que passa leva, ou, caso contrário, no fallback Always de Entry, seguindo os Entries das submáquinas até chegar a um estado. Os hooks de toda submáquina em volta dele recebem `OnEnter`, da mais externa para a mais interna, depois o estado recebe apenas `OnEnter`; o seu primeiro `OnTick` vem com o próximo passo.

**Stop** chama o `OnExit` do estado ativo, com `Next` definido como `StateInfo.None`, depois os hooks das submáquinas em volta dele, da mais interna para a mais externa, e deixa a máquina parada. `StateMachineHost` para a sua máquina quando é desabilitado. Veja [O Driver e o Relógio](./driver-and-clock.md#running-a-machine-yourself).
