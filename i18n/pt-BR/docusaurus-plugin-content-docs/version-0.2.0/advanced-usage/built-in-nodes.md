---
sidebar_position: 4
description: Entry, Any State, Always, Ticks In State e Ticks In State vs Variable.
---

# Nós Nativos

Todo grafo recebe dois estados e três condições do próprio pacote, qualquer que seja o seu tipo de contexto.

## Entry {/* #entry */}

**Entry** escolhe o estado inicial. As suas transições são verificadas uma vez, quando a máquina inicia, do mesmo jeito que as de qualquer outro estado. Então `Entry → Dying: Is Dead` antes de `Entry → Moving: Always` funciona como você esperaria.

Um grafo tem exatamente um Entry, e ele precisa de exatamente uma transição Always, para que a máquina sempre tenha um estado em que começar.

## Any State {/* #any-state */}

Transições de **Any State** podem disparar a partir de qualquer estado que esteja ativo, e são verificadas antes das transições do próprio estado. Elas são o jeito de uma interrupção, como um golpe ou a morte, sair de todo estado sem uma transição desenhada a partir de cada um.

Por padrão elas nunca entram de novo no estado que já está ativo, então uma transição de morte não reinicia a morte a cada tick. Ative **Can Transition To Self** em um nó Any State para deixar as suas transições reiniciarem o seu destino, por exemplo para que um novo golpe reinicie um atordoamento.

Um grafo pode ter vários nós Any State, cada um com a sua própria configuração:

```mermaid
flowchart LR
    A1["Any State"] -->|"Health ≤ 0"| D[Death]
    A2["Any State (Reentrada)<br/>Can Transition To Self"] -->|"Was Hit AND Health > 0"| H[Hurt]
```

## Always {/* #always */}

**Always** torna uma transição o fallback: tomada apenas quando nenhuma das outras regras do estado passa.

* Ela precisa ser a única condição na sua regra.
* Um estado tem no máximo uma.
* Ela não pode levar de volta ao mesmo estado, o que faria entrar de novo a cada tick.
* Any State não pode ter uma, já que ela dispararia a partir de todo estado a cada tick.

Always é verificada **por último**, em qualquer ordem que tenha sido desenhada. Ela é a única exceção à [ordem de criação](./the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides).

## Ticks In State {/* #ticks-in-state */}

**Ticks In State** compara quantos passos fixos o estado ativo já rodou com um número, contando a partir de zero no passo em que ele foi entrado. É a contraparte baseada em ticks do exit time de um Animator:

| Regra | Significa |
|---|---|
| `Ticks In State ≥ 20` | Encerrar um estado depois de vinte passos. |
| `Attack Pressed` AND `Ticks In State ≥ 8` AND `Ticks In State < 30` | Uma janela de combo, aberta do passo 8 até o passo 30. |

Em uma transição de Any State, ela lê os ticks do estado ativo.

A validação marca uma comparação com um número negativo, já que um estado não pode ter rodado por um número negativo de ticks.

## Ticks In State vs Variable {/* #ticks-in-state-vs-variable */}

**Ticks In State vs Variable** compara a mesma contagem com uma **variável int do Blackboard** em vez de um número, lida do contexto a cada avaliação, para que uma duração possa ser diferente por personagem.

Com `EvadeTicks` ligada a `c => c.Evade.DurationTicks` como um [valor de contexto](./context-values.md), uma transição que lê `Ticks In State ≥ EvadeTicks` encerra a esquiva de cada personagem depois da sua própria duração.

* Adicione-a pelo menu **Add Condition**, que lista as variáveis int do grafo em **Ticks In State vs**.
* Mude a variável pelo dropdown na linha dela.

Ela aponta para a própria variável, do jeito que as condições de variável do Graph Toolkit fazem, então renomear a variável a mantém ligada. A validação marca uma variável deletada, uma que não é mais int, e uma que os seus valores de contexto não declaram.

## Regras vazias {/* #empty-rules */}

**Uma regra vazia nunca dispara.** O Graph Toolkit já avisa sobre uma transição sem condições, e o runtime concorda: uma regra inacabada não é "always". O mesmo vale para um grupo And ou Or vazio.
