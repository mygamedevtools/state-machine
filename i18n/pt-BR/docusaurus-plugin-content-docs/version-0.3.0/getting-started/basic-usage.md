---
sidebar_position: 3
description: Monte uma máquina de estados, do contexto a um grafo rodando.
---

# Guia Básico

Uma máquina é feita de cinco peças pequenas:

* Um **contexto**, a classe do próprio jogo com tudo o que um estado precisa saber sobre um objeto.
* **Estados e condições de runtime**, o que um estado faz e o que uma transição testa.
* **Classes de autoria**, os estados e as condições do Graph Toolkit que os designers veem, cada um construindo a sua contraparte de runtime.
* Um **tipo de grafo e o seu importador**, que dão ao grafo uma extensão de arquivo e o compilam.
* Algo que **o execute**, normalmente o componente `StateMachineHost`.

As classes de runtime ficam em um assembly de runtime. Tudo o que toca no Graph Toolkit fica em um assembly de editor. Veja [Compatibilidade](./compatibility.md#assemblies).

Esta página monta um de cada, para um personagem que dá dash e ataca.

## 1. Um contexto {/* #1-a-context */}

O contexto é a classe do próprio jogo, construída uma vez por personagem. O pacote nunca olha dentro dele:

```cs
using UnityEngine;

public sealed class CharacterContext
{
    public readonly CharacterInput Input;
    public readonly CombatController Combat;
    public readonly DashBehavior Dash;
    public readonly CharacterPresenter Presenter;

    public CharacterContext(GameObject go)
    {
        Input     = go.GetComponent<CharacterInput>();   // buscado uma vez, nunca por tick
        Combat    = go.GetComponent<CombatController>();
        Dash      = go.GetComponent<DashBehavior>();
        Presenter = go.GetComponent<CharacterPresenter>();
    }
}
```

`CharacterInput`, `CombatController`, `DashBehavior` e `CharacterPresenter` são componentes do seu próprio jogo.

## 2. Estados e condições de runtime {/* #2-runtime-states-and-conditions */}

Um estado de runtime reage aos callbacks da máquina. Uma condição de runtime responde a uma pergunta:

```cs
using System;
using MyGameDevTools.StateMachine;
using UnityEngine;

[Serializable]
public sealed class Dashing : RuntimeState<CharacterContext>
{
    [SerializeField] float _speed;

    public Dashing(float speed) => _speed = speed;

    public override void OnEnter(CharacterContext c, in StateInfo info) => c.Dash.Begin(_speed);
    public override void OnTick(CharacterContext c, in StateInfo info)  => c.Dash.Step(info.TicksInState);
    public override void OnExit(CharacterContext c, in StateInfo info)  => c.Dash.End();

    // O quanto do dash já foi feito, para que uma transição "When Done" possa sair quando ele acabar.
    public override float? Progress(CharacterContext c, in StateInfo info) => c.Dash.Progress;
}

[Serializable]
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
}
```

Marque cada um com `[Serializable]`: o asset compilado os armazena por referência.

Uma instância de cada um é construída por nó no grafo e **compartilhada por todos os personagens** que o executam, então `_speed` é configuração, e o progresso do dash fica em `c.Dash`. `Evaluate` só faz peek; `OnTaken` roda quando a transição dispara e é onde o aperto é consumido. Essas são as regras 1 e 2 do [contrato](../advanced-usage/the-contract.md).

| Callback | Quando |
|---|---|
| `OnEnter` | O estado ficou ativo. `info.Previous` aponta o estado que foi deixado. |
| `OnTick` | Uma vez por passo fixo enquanto ativo, incluindo o passo em que entrou. Simule aqui. |
| `OnFrame` | Uma vez por frame renderizado enquanto ativo. Apenas apresentação. |
| `OnExit` | O estado deixa de estar ativo. `info.Next` é `StateInfo.None` quando a máquina para. |
| `Progress` | O quanto o estado já avançou no que ele faz, de 0 a 1, ou null. Lido por [When Done](../advanced-usage/built-in-nodes.md#when-done) e pelo destaque ao vivo. Só lê. |
| `IsDone` | Se o estado terminou, para o When Done. Por padrão, é `Progress` chegar a 1. Só lê. |

Todos eles são opcionais. `OnEnter`, `OnTick` e `OnExit` rodam no passo fixo, então a simulação é a mesma em qualquer frame rate. `OnFrame` roda a cada frame renderizado, para animação e suavização, e nunca muda de estado. Veja [Simulação e Apresentação](../advanced-usage/simulation-and-presentation.md).

## 3. Classes de autoria {/* #3-authoring-classes */}

Os estados e as condições do Graph Toolkit que os designers veem são escritos do jeito do toolkit, e cada um constrói a sua contraparte de runtime:

```cs
using System;
using MyGameDevTools.StateMachine;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;

[Serializable, State("Combat")]
class DashingState : State, IStateBuilder<CharacterContext>
{
    const string Speed = "Speed";

    protected override void OnDefineOptions(IOptionDefinitionContext context) =>
        context.AddOption<float>(Speed).WithDefaultValue(8f).WithTooltip("Units per second").Build();

    public RuntimeState<CharacterContext> Build() => new Dashing(this.Option<float>(Speed));
}

[Serializable, Condition("Attack Pressed")]
class AttackPressedCondition : Condition, IConditionBuilder<CharacterContext>
{
    public RuntimeCondition<CharacterContext> Build() => new AttackPressed();
}
```

O Graph Toolkit desenha o seu próprio ícone em um estado que não nomeia um. Para o card simples do pacote, passe `StateMachineStyle.PlainState` como a stylesheet do atributo `[State]`: `State("Combat", null, "Dashing", StateMachineStyle.PlainState)`.

`Build()` roda quando o grafo é importado, então pode ler as opções do estado. `this.Option<T>(name)` lê uma delas, e lança uma exceção nomeando o estado se o nome ou o tipo estiver errado; compartilhe uma `const` entre `OnDefineOptions` e `Build` para que eles não se desencontrem.

Uma `Condition<T>` passa o seu `Value`, e a sua `Comparison` se ela mostrar o dropdown, para o objeto que constrói. Por exemplo, uma condição de aperto que recebe uma janela de buffering:

```cs
[Serializable, Condition("Attack Pressed")]
class AttackPressedCondition : Condition<int>, IConditionBuilder<CharacterContext>
{
    public RuntimeCondition<CharacterContext> Build() => new AttackPressed((uint)Math.Max(0, Value));
}
```

## 4. Um tipo de grafo e o seu importador {/* #4-a-graph-type-and-its-importer */}

Uma linha cada:

```cs
using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.AssetImporters;

[Serializable, StateMachine("charfsm")]
class CharacterFsm : StateMachineGraph<CharacterContext>
{
    [MenuItem("Assets/Create/Character State Machine")]
    static void Create() => PromptInProjectBrowserToCreateNewAsset<CharacterFsm>();
}

[ScriptedImporter(1, "charfsm")]
class CharacterFsmImporter : StateMachineImporter<CharacterFsm> { }
```

O importador precisa ser uma classe sua, porque o Unity fixa a extensão de arquivo de um importador quando compila.

`PromptInProjectBrowserToCreateNewAsset` é a versão da classe base do grafo para o método de mesmo nome do Graph Toolkit: ele nomeia o novo grafo na pasta selecionada do Project, e o cria já com um **Entry** e um **Any State** posicionados. `StateMachineGraph.CreateAsset<CharacterFsm>(path)` faz o mesmo a partir de código.

O menu Add do grafo oferece os estados e as condições do assembly do tipo de grafo, além dos nós nativos do pacote. Quando dois tipos de grafo compartilham um assembly, desligue a inclusão automática e nomeie o grafo em cada nó com `[UseWithStateMachine]`, do jeito que o [exemplo](../samples/ellen-state-machine.md) faz.

## 5. Desenhe o grafo {/* #5-draw-the-graph */}

Crie um grafo a partir de `Assets/Create/Character State Machine` e abra-o.

1. Adicione um estado **Dashing** e quaisquer outros estados de que o personagem precise.
2. Dê ao **Entry** uma transição para o primeiro estado, cuja única condição seja **Always**: é ali que a máquina começa.
3. Desenhe as transições entre os estados e adicione condições a cada uma: **Attack Pressed**, **Ticks In State ≥ 12**, **When Done**, e assim por diante.
4. Salve. O importador compila o grafo em um `StateMachineAsset` a cada salvamento.

Tudo o que o importador ignoraria recebe um marcador no estado ou na transição em questão, enquanto você edita. Veja [Diagnósticos](../advanced-usage/diagnostics.md).

## 6. Execute-o {/* #6-run-it */}

`StateMachineHost<TContext>` é o componente opcional que executa um grafo. Derive um por tipo de contexto:

```cs
using MyGameDevTools.StateMachine;

public sealed class CharacterStateMachine : StateMachineHost<CharacterContext>
{
    protected override CharacterContext CreateContext() => new CharacterContext(gameObject);
}
```

Adicione-o ao GameObject, atribua o grafo ao seu campo **State Machine** e aperte play.

Enquanto está habilitado, ele inicia a máquina e a registra no driver. Quando é desabilitado, ele remove o registro da máquina e chama o `OnExit` do estado ativo, então um objeto de pool volta limpo.

Não há objeto na cena a adicionar para o driver. Ele se instala no player loop quando o modo de jogo começa. Veja [O Driver e o Relógio](../advanced-usage/driver-and-clock.md), que também mostra como executar uma máquina sem o componente.

## Próximos passos {/* #next-steps */}

* [O Contrato](../advanced-usage/the-contract.md) lista as seis regras que todo estado e toda condição seguem, e o que quebra sem cada uma.
* [Um Tick](../advanced-usage/one-tick.md) diz exatamente qual transição dispara, e quando.
* [Valores de Contexto](../advanced-usage/context-values.md) substitui classes de condição em leituras simples como "está atacando" ou "vida".
* [Ellen State Machine](../samples/ellen-state-machine.md) é um personagem inteiro construído desse jeito, como uma cena jogável.
