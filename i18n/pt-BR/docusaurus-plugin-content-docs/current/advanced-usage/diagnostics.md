---
sidebar_position: 8
description: Marcadores no grafo, erros de importação, validação por código, avisos de sobreposição, e quando cada um roda.
---

# Diagnósticos

Cada problema é reportado onde pode ser corrigido: no grafo para o que está desenhado, no console para tudo o que deixa algo de fora do asset compilado, e em runtime para o que só jogar consegue mostrar.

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
| Entered From sem estado escolhido, escolhendo um estado deletado ou um dentro da sua própria submáquina, ou usada em qualquer lugar que não seja o Entry de uma submáquina | Aviso |
| Entered Via sem transição escolhida, escolhendo uma que foi deletada, redesenhada ou não leva mais para a caixa, ou usada em qualquer lugar que não seja o Entry de uma submáquina | Aviso |
| Uma regra do Entry de uma submáquina que nunca é tomada, porque uma anterior testa só o mesmo caminho de entrada, como um segundo Entered From Grab | Aviso |
| Uma segunda transição encaminhando a mesma saída só com Exited Via, que nunca é tomada | Aviso |
| Duas saídas com o mesmo título em uma submáquina | Aviso |
| Ticks In Sub-Machine em um Entry | Aviso |
| Uma transição para Entry ou Any State, que não podem ser entrados | Aviso |

Um **aviso** significa que o importador pula aquela regra ou transição e compila o resto. Um **erro** significa que o grafo não consegue rodar como está desenhado. Cada mensagem diz o que fazer:

```
Entry needs a transition whose only condition is Always, so the machine always has a state to start in.
```

Uma submáquina é validada junto com o grafo em volta dela, então cada marcador aparece no canvas em que o seu estado ou transição está desenhado.

Enquanto a janela do grafo está aberta, o Graph Toolkit também imprime cada novo marcador no console uma vez, prefixado com o caminho do asset.

## No console {/* #in-the-console */}

**Todo erro.** O importador registra cada erro, prefixado com o caminho do asset e, dentro de uma submáquina, o caminho dela. Um erro significa que algo ficou de fora do asset compilado, ou que ele não consegue começar, então um grafo salvo com um nunca fica em silêncio. Nem um que uma atualização do pacote quebra: atualizar reimporta todos os grafos.

```
Assets/Characters/Player.charfsm: in 'Climb': 'Hang' can't have an Always transition ('Hang → Over'): only Entry can. To leave the state when it finishes, use When Done.
```

Enquanto a janela está aberta, um erro pode aparecer duas vezes: uma como o marcador do Graph Toolkit, outra da importação. Os avisos ficam no grafo. Um grafo novo que só tem o seu Entry e o seu Any State não reporta nada.

**O que só rodar o seu código consegue encontrar**, também:

* um `Build()` que lança uma exceção, com a mensagem da exceção;
* um `Build()` que retorna null;
* um objeto de runtime que não é `[Serializable]`;
* como um aviso, uma transição [When Done](./built-in-nodes.md#when-done) em um estado cuja classe de runtime não sobrescreve nem `Progress` nem `IsDone`, então ele nunca termina.

```
Assets/Characters/Player.charfsm: Build() on 'Dashing' returned null instead of a runtime state.
```

## Por código {/* #from-code */}

`graph.Validate()`, ou `StateMachineGraph.Validate(path)`, retorna tudo o que o importador encontra, avisos incluídos, sem importar. Cada `StateMachineDiagnostic` tem a sua `Message`, `IsError`, o caminho `SubMachine`, e o objeto do Graph Toolkit em que está. Um teste pode manter um grafo livre de erros:

```cs
[Test]
public void PlayerGraph_HasNoErrors() =>
    Assert.IsEmpty(StateMachineGraph.Validate("Assets/Characters/Player.charfsm").Where(d => d.IsError));
```

Como o importador, ele roda os seus métodos `Build()`, então também reporta um build que lança uma exceção.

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
