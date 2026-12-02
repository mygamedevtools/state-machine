---
sidebar_position: 3
description: Set up a state machine, from the context to a running graph.
---

# Basic Usage

A machine is built from five small pieces:

* A **context**, the game's own class for everything a state needs to know about one object.
* **Runtime states and conditions**, what a state does and what a transition tests.
* **Authoring classes**, the Graph Toolkit states and conditions designers see, each building its runtime counterpart.
* A **graph type and its importer**, which give the graph a file extension and compile it.
* Something to **run it**, usually the `StateMachineHost` component.

Runtime classes go in a runtime assembly. Everything that touches Graph Toolkit goes in an editor assembly. See [Compatibility](./compatibility.md#assemblies).

This page builds one of each, for a character that dashes and attacks.

## 1. A context

The context is the game's own class, built once per character. The package never looks inside it:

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
        Input     = go.GetComponent<CharacterInput>();   // fetched once, never per tick
        Combat    = go.GetComponent<CombatController>();
        Dash      = go.GetComponent<DashBehavior>();
        Presenter = go.GetComponent<CharacterPresenter>();
    }
}
```

`CharacterInput`, `CombatController`, `DashBehavior` and `CharacterPresenter` are your game's own components.

## 2. Runtime states and conditions

A runtime state reacts to the machine's callbacks. A runtime condition answers one question:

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

    // How far through the dash it is, so a "When Done" transition can leave when it ends.
    public override float? Progress(CharacterContext c, in StateInfo info) => c.Dash.Progress;
}

[Serializable]
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
}
```

Mark each one `[Serializable]`: the compiled asset stores them by reference.

One instance of each is built per node in the graph and **shared by every character** running it, so `_speed` is configuration, and the dash's progress lives on `c.Dash`. `Evaluate` only peeks; `OnTaken` runs when the transition fires and is where the press is consumed. These are rules 1 and 2 of [the contract](../advanced-usage/the-contract.md).

| Callback | When |
|---|---|
| `OnEnter` | The state became active. `info.Previous` names the state that was left. |
| `OnTick` | Once per fixed step while active, including the step it was entered on. Simulate here. |
| `OnFrame` | Once per rendered frame while active. Presentation only. |
| `OnExit` | The state stops being active. `info.Next` is `StateInfo.None` when the machine stops. |
| `Progress` | How far through what it does the state is, from 0 to 1, or null. Read by [When Done](../advanced-usage/built-in-nodes.md#when-done) and live highlighting. Only reads. |
| `IsDone` | Whether the state has finished, for When Done. Defaults to `Progress` reaching 1. Only reads. |

All of them are optional. `OnEnter`, `OnTick` and `OnExit` run in the fixed step, so the simulation is the same at any frame rate. `OnFrame` runs every rendered frame, for animation and smoothing, and never changes state. See [Simulation and Presentation](../advanced-usage/simulation-and-presentation.md).

## 3. Authoring classes

The Graph Toolkit states and conditions designers see are written the toolkit's way, and each builds its runtime counterpart:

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

Graph Toolkit draws its own icon on a state that doesn't name one. For the package's plain card, pass `StateMachineStyle.PlainState` as the `[State]` attribute's stylesheet: `State("Combat", null, "Dashing", StateMachineStyle.PlainState)`.

`Build()` runs when the graph is imported, so it can read the state's options. `this.Option<T>(name)` reads one, and throws naming the state if the name or type is wrong; share a `const` between `OnDefineOptions` and `Build` so they can't drift.

A `Condition<T>` passes its `Value`, and its `Comparison` if it shows the dropdown, to the object it builds. A press condition that takes a buffering window, for example:

```cs
[Serializable, Condition("Attack Pressed")]
class AttackPressedCondition : Condition<int>, IConditionBuilder<CharacterContext>
{
    public RuntimeCondition<CharacterContext> Build() => new AttackPressed((uint)Math.Max(0, Value));
}
```

## 4. A graph type and its importer

One line each:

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

The importer has to be your own class, because Unity fixes an importer's file extension when it compiles.

`PromptInProjectBrowserToCreateNewAsset` is the graph base class's version of Graph Toolkit's method of the same name: it names the new graph in the selected Project folder, and creates it with an **Entry** and an **Any State** already placed. `StateMachineGraph.CreateAsset<CharacterFsm>(path)` does the same from code.

The graph's Add menu offers the states and conditions in the graph type's assembly, plus the package's built-ins. When two graph types share an assembly, turn off auto-inclusion and name the graph on each node with `[UseWithStateMachine]`, the way the [sample](../samples/ellen-state-machine.md) does.

## 5. Draw the graph

Create a graph from `Assets/Create/Character State Machine` and open it.

1. Add a **Dashing** state and any other states the character needs.
2. Give **Entry** a transition to the first state, whose only condition is **Always**: that's where the machine starts.
3. Draw the transitions between states, and add conditions to each: **Attack Pressed**, **Ticks In State ≥ 12**, **When Done**, and so on.
4. Save. The importer compiles the graph into a `StateMachineAsset` on every save.

Anything the importer would skip gets a marker on the state or transition concerned, as you edit. See [Diagnostics](../advanced-usage/diagnostics.md).

## 6. Run it

`StateMachineHost<TContext>` is the optional component that runs a graph. Derive one per context type:

```cs
using MyGameDevTools.StateMachine;

public sealed class CharacterStateMachine : StateMachineHost<CharacterContext>
{
    protected override CharacterContext CreateContext() => new CharacterContext(gameObject);
}
```

Add it to the GameObject, assign the graph to its **State Machine** field, and press play.

While enabled, it starts the machine and registers it with the driver. When disabled, it unregisters the machine and calls the active state's `OnExit`, so a pooled object comes back clean.

There is no scene object to add for the driver. It installs itself into the player loop when play mode starts. See [The Driver and the Clock](../advanced-usage/driver-and-clock.md), which also shows how to run a machine without the component.

## Next steps

* [The Contract](../advanced-usage/the-contract.md) lists the six rules every state and condition follows, and what breaks without each.
* [One Tick](../advanced-usage/one-tick.md) says exactly which transition fires, and when.
* [Context Values](../advanced-usage/context-values.md) replaces condition classes for plain reads like "is attacking" or "health".
* [Ellen State Machine](../samples/ellen-state-machine.md) is a whole character built this way, as a playable scene.
