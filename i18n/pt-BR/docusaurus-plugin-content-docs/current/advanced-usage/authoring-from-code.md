---
sidebar_position: 11
description: Construa e edite grafos por código, para ferramentas e testes, incluindo submáquinas, títulos e comparações.
---

# Autoria por Código

A API do Graph Toolkit constrói a maior parte de um grafo por código: `AddState`, `Connect`, as regras de uma transição e as suas condições, e as variáveis do Blackboard. `StateMachineAuthoring`, no assembly de editor do pacote, adiciona o que ela deixa de fora, como métodos de extensão:

| Método | Faz |
|---|---|
| `graph.AddSubMachine(name, position)` | Adiciona uma submáquina vazia e retorna a sua caixa. |
| `graph.MoveIntoSubMachine(states, name, position)` | Move estados para dentro de uma nova submáquina, mantendo o que o grafo faz. |
| `state.Rename(title)` | Dá um título a um estado de forma que o título seja salvo. |
| `condition.SetComparison(comparison)` | Define a comparação de uma condição, como o dropdown dela faz. |

Faça cada edição dentro da gravação de undo do canvas, como com `AddState`, e depois salve o grafo:

```cs
graph.UndoBeginRecordStateMachine("Add Climb");
IState climb = graph.AddSubMachine("Climb", new Vector2(400, 0));
graph.UndoEndRecordStateMachine();
StateMachineDatabase.SaveStateMachine(graph);
```

Para conferir o que você construiu, [valide-o](./diagnostics.md#from-code).

## Adicionando uma submáquina {/* #adding-a-sub-machine */}

`AddSubMachine` é o **Create Local Subgraph** do menu do canvas. A máquina de estados da caixa começa vazia: dê a ela um Entry com uma transição Always, e uma Exit para cada saída.

```cs
var inside = ((ISubgraphState)climb).GetSubgraphAsStateMachine();
inside.UndoBeginRecordStateMachine("Fill Climb");
var entry = new Entry();
var grab = new GrabState();
var top = new Exit();
top.Rename("Top");
inside.AddState(entry);
inside.AddState(grab);
inside.AddState(top);
((IGroupCondition)inside.Connect(entry, grab).GetRule(0).RootCondition).Add(new AlwaysCondition());
inside.UndoEndRecordStateMachine();
```

No canvas do pai, encaminhe a saída com [Exited Via](./built-in-nodes.md#exited-via). Uma submáquina dentro de uma submáquina funciona do mesmo jeito, a partir do canvas interno. A declaração do grafo precisa de `StateMachineOptions.SupportsSubgraphs`; sem isso, `AddSubMachine` lança uma exceção.

## Títulos {/* #titles */}

Definir `State.Title` por código não é salvo, e em um estado cujo título o toolkit já numerou, como o "Exit (1)" de uma segunda Exit, nem muda o título. `Rename` dá o título ao estado do jeito que renomeá-lo no grafo faz. Chame-o antes de adicionar o estado, como acima, e o toolkit não o numera; ou depois, para renomear um.

Nomeie as saídas assim, para que as suas linhas de Exited Via digam "Exited Via Top" em vez de "Exited Via Exit (1)".

## Comparações {/* #comparisons */}

Uma condição com um dropdown de comparação, como [Ticks In State](./built-in-nodes.md#ticks-in-state), não tem um setter público para ela, e só guarda uma depois de estar em uma regra. Adicione-a primeiro:

```cs
var ticks = new TicksInStateCondition { Value = 1 };
((IGroupCondition)rule.RootCondition).Add(ticks);
ticks.SetComparison(ConditionComparison.GreaterOrEqual); // Ticks In State ≥ 1
```

`SetComparison` antes de a condição estar em uma regra lança uma exceção. Para as condições de variável do Graph Toolkit, passe a comparação para `Condition.CreateVariableCondition` no lugar.

## Movendo estados para dentro de uma submáquina {/* #moving-states-into-a-sub-machine */}

**Create Local Subgraph** em uma seleção move os estados mas muda o que o grafo faz: transições que cruzavam a borda da seleção agora começam ou terminam na caixa, então uma que saía de um único estado dispara a partir de todo estado dentro dela. `MoveIntoSubMachine` faz o mesmo movimento, e depois religa o grafo para que ele faça exatamente o que fazia:

```cs
SubMachineMove move = graph.MoveIntoSubMachine(new[] { hang, shimmy, climbOver }, "Ledge", new Vector2(600, 0));
foreach (string note in move.Notes)
    Debug.LogWarning(note);
StateMachineDatabase.SaveStateMachine(graph);
```

* **Transições entre os estados movidos** vão junto com eles, com condições e tudo.
* **Uma transição de saída** para um estado de fora agora leva a uma Exit com o nome do seu destino, com as mesmas regras, e a caixa encaminha essa Exit para o destino com Exited Via. Ela continua disparando só a partir do estado de onde foi desenhada, e chegar ao destino continua levando uma transição.
* **Uma transição de entrada** agora entra na caixa, no mesmo lugar da lista de quem chama. O novo Entry leva àquele estado com Always, ou, quando quem chamava levava a estados diferentes, encaminha cada um com [Entered From](./built-in-nodes.md#entered-from) e leva ao estado do primeiro com Always. Uma entrada que Entered From não consegue diferenciar, como um dos vários caminhos de quem chama para estados diferentes, ou uma vinda de Any State, de um Entry ou de uma caixa, ganha a sua própria rota com [Entered Via](./built-in-nodes.md#entered-via).
* **Condições de variável** continuam funcionando: o Blackboard da submáquina ganha uma variável com o mesmo nome para cada uma que elas usam, que se liga ao mesmo valor de contexto.
* **Todo estado mantém a ordem das suas transições**, que é a sua prioridade, dentro da caixa e fora dela. Sozinho, o movimento do toolkit ordenaria as transições de um estado movido pelo destino, poria as transições para a caixa no fim da lista de quem chama, em uma ordem própria, e descartaria uma segunda transição entre os mesmos dois estados movidos.

`SubMachineMove` retorna:

| Propriedade | Guarda |
|---|---|
| `Box` | A nova caixa, no canvas em que os estados estavam. |
| `Inside` | A máquina de estados dentro da caixa. |
| `States` | Os estados movidos, na ordem dada. Eles têm novos IDs, então use estes daqui em diante. |
| `Notes` | Tudo o que não deu para manter exatamente, e o que conferir à mão. Vazia quando manteve tudo. |

Ele move estados, não caixas, e recusa Entry, Any State e Exit, que pertencem ao seu canvas. Os estados movidos ganham IDs novos, e as transições que ele redesenha para manter a ordem também. Chame-o fora de uma gravação de undo: ele grava os seus próprios passos, então desfazê-lo leva vários.

## Internals do Graph Toolkit {/* #graph-toolkit-internals */}

Estes métodos usam internals do Graph Toolkit, os mesmos que os próprios comandos da janela do grafo usam, porque o toolkit ainda não tem uma API pública para eles. O pacote os mantém funcionando em cada Editor que suporta, e os seus testes falham se uma atualização renomear algum.
