---
sidebar_position: 8
description: Marcadores no grafo, erros de importação, avisos de sobreposição, e quando cada um roda.
---

# Diagnósticos

Cada problema é reportado uma vez, no lugar em que pode ser corrigido: no grafo para o que está desenhado, no console para o que só rodar o seu código consegue encontrar, e em runtime para o que só jogar consegue mostrar.

## No grafo {/* #in-the-graph */}

A validação roda a cada edição e coloca um marcador no estado ou na transição em questão:

| Marcador | Severidade |
|---|---|
| Nenhum Entry, ou mais de um, no canvas raiz ou em uma submáquina | Erro |
| Um Entry sem uma transição Always, com mais de uma, ou levando direto a uma Exit | Erro |
| Uma transição Always em qualquer lugar que não seja Entry | Erro |
| Uma transição When Done em Entry ou na caixa de uma submáquina | Erro |
| Uma Exit no canvas raiz | Erro |
| Uma Exit da qual nada garante a continuação: a sua caixa não tem uma transição cuja única condição seja Exited Via escolhendo-a | Erro |
| Uma submáquina guardada em outro arquivo de grafo | Erro |
| Um estado que não é construído para o contexto do grafo | Erro |
| Uma regra ou um grupo vazio, que nunca dispara | Aviso |
| Always misturada com outras condições em uma mesma regra | Aviso |
| Uma condição que não é construída para o contexto do grafo | Aviso |
| Uma comparação de variável cuja variável não é um valor de contexto, ou tem o tipo errado | Aviso |
| Ticks In State contra um número negativo | Aviso |
| Exited Via sem saída escolhida, escolhendo uma saída deletada ou a de outra caixa, ou usada em qualquer lugar que não seja a transição de uma caixa | Aviso |
| Uma segunda transição encaminhando a mesma saída só com Exited Via, que nunca é tomada | Aviso |
| Duas saídas com o mesmo título em uma submáquina | Aviso |
| Ticks In Sub-Machine em um Entry | Aviso |
| Uma transição para Entry ou Any State, que não podem ser entrados | Aviso |

Um **aviso** significa que o importador pula aquela regra ou transição e compila o resto. Um **erro** significa que o grafo não consegue rodar como está desenhado. Cada mensagem diz o que fazer:

```
Entry needs a transition whose only condition is Always, so the machine always has a state to start in.
```

Uma submáquina é validada junto com o grafo em volta dela, então cada marcador aparece no canvas em que o seu estado ou transição está desenhado.

Enquanto a janela do grafo está aberta, o Graph Toolkit também imprime cada novo marcador no console uma vez, prefixado com o caminho do asset. O importador não os repete, então cada problema é reportado uma vez, e um grafo novo vazio não reporta nada.

## No console {/* #in-the-console */}

O importador reporta o que só rodar o seu código consegue encontrar:

* um `Build()` que lança uma exceção, com a mensagem da exceção;
* um `Build()` que retorna null;
* um objeto de runtime que não é `[Serializable]`;
* como um aviso, uma transição [When Done](./built-in-nodes.md#when-done) em um estado cuja classe de runtime não sobrescreve nem `Progress` nem `IsDone`, então ele nunca termina.

```
Assets/Characters/Player.charfsm: Build() on 'Dashing' returned null instead of a runtime state.
```

## Em runtime {/* #at-runtime */}

No editor e em builds de desenvolvimento, que definem `UNITY_ENABLE_CHECKS`:

* **Regras irmãs sobrepostas** são nomeadas uma vez cada. Quando uma regra dispara, o runner verifica se uma regra irmã posterior com outro destino também teria passado e, se sim, diz qual venceu e por quê ([regra 5](./the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides)):

  ```
  [StateMachine] 'Character' on 'Player': 'Attacking → Combo' and 'Attacking → Moving' both passed at tick
  4120. Took 'Attacking → Combo' (created first).
  ```

  A verificação reavalia condições, o que é mais um motivo para `Evaluate` nunca consumir. Ela não é compilada em builds de release.

Em todo build:

* **Uma máquina que não consegue iniciar** lança uma exceção quando é criada, dando nome ao asset e ao que está errado, em vez de falhar no seu primeiro tick:

  ```
  'Character' can't run with a EnemyContext context: state 'Dashing' is a Dashing, built for a CharacterContext context.
  ```

  O mesmo vale para um estado cujo tipo foi renomeado ou deletado desde que o grafo foi importado, e para uma comparação de variável que os valores de contexto não declaram mais.

* **Controlar uma máquina a partir dos seus próprios callbacks** lança uma exceção: iniciá-la, fazer o tick dela ou pará-la de dentro de `OnEnter`, `OnTick`, `OnFrame`, `OnExit` ou de uma condição ([regra 4](./the-contract.md#4-change-state-through-the-graph-never-from-inside-a-callback)).

* **Uma exceção em um estado ou condição** é logada, e o driver segue para a próxima máquina.

Uma regra desligada no Graph Toolkit é pulada silenciosamente, como o toolkit pretende.

## Reimportando {/* #reimporting */}

Editar um método `Build()` ou uma classe de runtime reimporta todo grafo automaticamente, então um asset compilado nunca roda código desatualizado. Isso inclui mover uma classe de runtime para outro assembly.
