---
sidebar_position: 4
description: Entry, Any State, Exit, Always, When Done, Exited Via, Entered From, Entered Via, Ticks In State, Ticks In Sub-Machine e Ticks In State vs Variable.
---

# Nós Nativos

Todo grafo recebe três estados e oito condições do próprio pacote, qualquer que seja o seu tipo de contexto. Exit, Exited Via, Entered From, Entered Via e Ticks In Sub-Machine pertencem às [submáquinas](./sub-machines.md).

## Entry {/* #entry */}

**Entry** escolhe o estado inicial. As suas transições são verificadas uma vez, quando a máquina inicia, do mesmo jeito que as de qualquer outro estado. Então `Entry → Dying: Is Dead` antes de `Entry → Moving: Always` funciona como você esperaria.

Um grafo tem exatamente um Entry, e cada [submáquina](./sub-machines.md) também, onde ele escolhe onde quem chama cai, por exemplo com [Entered From](#entered-from) ou [Entered Via](#entered-via). Cada um precisa de exatamente uma transição Always, para que sempre haja um estado em que começar.

Derive de Entry e implemente `IStateBuilder` para rodar código quando a sua máquina ou submáquina é entrada, faz tick e é deixada: veja [Código para a submáquina inteira](./sub-machines.md#code-for-the-whole-sub-machine).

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

**Always** é o fallback de Entry: o estado em que a máquina começa quando nenhuma das outras regras de Entry passa.

* Ela precisa ser a única condição na sua regra.
* Só Entry pode tê-la, e todo Entry, o da raiz e o de cada submáquina, precisa de exatamente uma.

Em qualquer outro estado, um fallback seria tomado no primeiro tick em que nenhuma outra regra passasse, então o estado nunca duraria. A validação marca Always em qualquer lugar que não seja Entry como um erro, e aponta para [When Done](#when-done), o jeito de sair de um estado quando ele terminou. A caixa de uma submáquina encaminha as suas saídas com [Exited Via](#exited-via) no lugar.

Always é verificada **por último**, em qualquer ordem que tenha sido desenhada. Ela é a única exceção à [ordem de criação](./the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides).

## When Done {/* #when-done */}

**When Done** passa assim que o estado ativo termina o que ele faz. Quem decide é o estado, através de dois overrides opcionais na sua classe de runtime:

| Override | Para um estado que | Exemplo |
|---|---|---|
| `Progress` | Sabe a sua duração. Retorna o quanto já avançou, de 0 a 1. | Um ataque que dura trinta ticks. |
| `IsDone` | Termina por algo que não é o tempo. | Um dash que já percorreu a sua distância. |

```cs
public override float? Progress(CharacterContext c, in StateInfo info) => info.TicksInState / (float)c.Combat.AttackTicks;

public override bool IsDone(CharacterContext c, in StateInfo info) => c.Dash.Covered >= c.Dash.Distance;
```

Por padrão, `IsDone` é `Progress` chegar a 1, então um estado que não sobrescreve nenhum dos dois nunca termina, e When Done nunca passa para ele. Os dois só podem ler, como o `Evaluate` de uma condição, e recebem o contexto, então uma duração pode ser diferente por personagem. Um estado que reporta `Progress` também ganha uma barra de progresso exata no [destaque ao vivo](./debugging.md#live-highlighting).

* Ela se combina com outras condições como qualquer outra: `When Done` AND `Grounded` espera pelas duas.
* Em uma transição de Any State, ela pergunta ao estado ativo, então `Any State → Idle: When Done` manda para Idle todo estado que termina.
* Entry não pode usá-la, nem o da raiz nem o de uma submáquina: nenhum estado lá dentro rodou ainda quando as regras de Entry são verificadas. A validação a marca como um erro.
* A caixa de uma submáquina também não pode: as suas regras disparam a partir de qualquer estado que esteja ativo dentro dela, então ela dispararia assim que esse terminasse. Uma submáquina termina quando chega em uma [Exit](#exit).
* Quando o grafo é importado, uma regra When Done em um estado cuja classe de runtime não sobrescreve nem `Progress` nem `IsDone` é reportada como um aviso no console. A validação não roda código do jogo, então não tem como saber.

## Exit {/* #exit */}

**Exit** sai da [submáquina](./sub-machines.md) em que está. Uma transição para ela continua, no mesmo tick, pelas rotas desenhadas a partir da caixa da submáquina. Uma submáquina pode ter várias; renomeie-as no grafo para diferenciá-las. A validação marca uma Exit no canvas raiz, que não tem para onde sair.

## Exited Via {/* #exited-via */}

**Exited Via** passa enquanto uma submáquina está sendo deixada pela Exit que ela escolhe. Ela só funciona em uma transição desenhada a partir da caixa de uma submáquina, onde transforma essa transição em uma rota de saída, verificada só quando a saída é alcançada.

* Toda saída precisa de uma rota cuja única condição seja Exited Via escolhendo-a. Uma rota que testa mais é verificada antes das simples, em qualquer ordem que tenham sido desenhadas.
* Adicione-a pelo menu **Add Condition**, que lista as saídas da caixa em **Exited Via**, e mude a saída pelo dropdown na linha dela.
* Ela segue a própria Exit, então renomear a Exit a mantém ligada. A validação marca uma sem saída escolhida, uma cuja saída foi deletada, e uma que escolhe a saída de outra caixa.

Veja [Transições desenhadas a partir da caixa](./sub-machines.md#transitions-drawn-from-the-box).

## Entered From {/* #entered-from */}

**Entered From** passa quando a transição que entra em uma submáquina saiu do estado que ela escolhe. Ela só funciona no Entry de uma submáquina, onde encaminha quem chama pelo lugar de onde vem, sem precisar de um valor de contexto para diferenciá-los:

| Regra | Significa |
|---|---|
| `Entry → Descend: Entered From Ledge` | Entrando a partir de Ledge, a escalada começa em Descend. |
| `Entry → Grab: Always` | Entrando de qualquer outro lugar, ela começa em Grab. |

* Ela nomeia o estado deixado mesmo através de Entries aninhados, então uma submáquina dentro de outra vê o estado fora das duas.
* Adicione-a pelo menu **Add Condition**, que lista os estados fora da submáquina em **Entered From**, e mude o estado pelo dropdown na linha dela.
* Ela segue o próprio estado, então renomear o estado a mantém ligada. A validação marca uma sem estado escolhido, uma cujo estado foi deletado, uma que escolhe um estado dentro da sua própria submáquina, e uma usada em qualquer lugar que não seja o Entry de uma submáquina. O Entry da raiz roda quando a máquina inicia, quando nenhum estado foi deixado.

Veja [Onde quem chama cai](./sub-machines.md#where-a-caller-lands).

## Entered Via {/* #entered-via */}

**Entered Via** passa quando uma submáquina é entrada pela transição que ela escolhe, uma das transições para a sua caixa. Ela é a contraparte de entrada da [Exited Via](#exited-via), e só funciona no Entry de uma submáquina. Onde Entered From diferencia quem chama pelo estado que deixa, Entered Via diferencia os próprios caminhos de entrada, como as duas transições de Grab para a caixa Ledge:

| Regra | Significa |
|---|---|
| `Entry → Hang: Entered Via Grab → Ledge #2` | Entrando pela segunda transição de Grab para Ledge, a borda começa em Hang. |
| `Entry → Climb Over: Always` | Entrando por qualquer outro caminho, inclusive a primeira transição de Grab, ela começa em Climb Over. |

* Ela também pode escolher uma transição vinda de Any State, do Entry do canvas ou da caixa de outra submáquina, que Entered From não consegue nomear.
* Em uma submáquina dentro de outra, ela escolhe uma transição para a sua própria caixa, no canvas em volta dela. Já Entered From nomeia o estado deixado fora das duas.
* Adicione-a pelo menu **Add Condition**, que lista as transições para a caixa em **Entered Via**, e mude a transição pelo dropdown na linha dela. Um estado com várias transições para a caixa recebe-as numeradas na sua ordem: "Grab → Ledge #1", "Grab → Ledge #2".
* Ela segue a própria transição, então redesenhar essa transição a desliga, e a linha dela mostra "(missing)". A validação marca uma sem transição escolhida, uma cuja transição foi deletada, redesenhada ou não leva mais para a caixa, e uma usada em qualquer lugar que não seja o Entry de uma submáquina.

Veja [Onde quem chama cai](./sub-machines.md#where-a-caller-lands).

## Ticks In State {/* #ticks-in-state */}

**Ticks In State** compara quantos passos fixos o estado ativo já rodou com um número, contando a partir de zero no passo em que ele foi entrado. É a contraparte baseada em ticks do exit time de um Animator:

| Regra | Significa |
|---|---|
| `Ticks In State ≥ 20` | Encerrar um estado depois de vinte passos. |
| `Attack Pressed` AND `Ticks In State ≥ 8` AND `Ticks In State < 30` | Uma janela de combo, aberta do passo 8 até o passo 30. |

Em uma transição de Any State, ela lê os ticks do estado ativo.

A validação marca uma comparação com um número negativo, já que um estado não pode ter rodado por um número negativo de ticks.

## Ticks In Sub-Machine {/* #ticks-in-sub-machine */}

**Ticks In Sub-Machine** compara há quantos passos fixos uma [submáquina](./sub-machines.md) está ativa com um número, sem zerar quando os seus estados mudam. Em uma transição da caixa ou no seu Any State, ela lê o tempo daquela submáquina; na transição de um estado, o tempo da submáquina em que o estado está. Ela não pode ser usada em Entry. Veja [Tempo em uma submáquina](./sub-machines.md#time-in-a-sub-machine).

## Ticks In State vs Variable {/* #ticks-in-state-vs-variable */}

**Ticks In State vs Variable** compara a mesma contagem com uma **variável int do Blackboard** em vez de um número, lida do contexto a cada avaliação, para que uma duração possa ser diferente por personagem.

Com `EvadeTicks` ligada a `c => c.Evade.DurationTicks` como um [valor de contexto](./context-values.md), uma transição que lê `Ticks In State ≥ EvadeTicks` encerra a esquiva de cada personagem depois da sua própria duração.

* Adicione-a pelo menu **Add Condition**, que lista as variáveis int do grafo em **Ticks In State vs**.
* Mude a variável pelo dropdown na linha dela.

Ela aponta para a própria variável, do jeito que as condições de variável do Graph Toolkit fazem, então renomear a variável a mantém ligada. A validação marca uma variável deletada, uma que não é mais int, e uma que os seus valores de contexto não declaram.

## Regras vazias {/* #empty-rules */}

**Uma regra vazia nunca dispara.** O Graph Toolkit já avisa sobre uma transição sem condições, e o runtime concorda: uma regra inacabada não é "always". O mesmo vale para um grupo And ou Or vazio.
