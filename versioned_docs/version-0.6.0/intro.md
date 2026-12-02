---
sidebar_position: 1
---

# Introduction

**My State Machine** is a Unity package for **deterministic state machines**. You author them in Unity's **Graph Toolkit** state machine editor, and a small, allocation-free runtime runs them, **one tick per fixed step**.

A state simulates in `OnTick`, once per fixed step, and presents in `OnFrame`, once per rendered frame: the game plays the same at any frame rate, and still looks smooth at every one of them.

At most one transition fires per step, Any State interrupts come first, and a state can leave when it says it's done. Entry's `Always` fallback is checked last, whatever order it was drawn in. None of that depends on script execution order or frame rate.

Graph Toolkit owns authoring. Designers see the toolkit's own states, conditions and Blackboard; this package adds only what the toolkit leaves out: a runtime, an importer, **Entry**, **Any State** and **Exit**, the **Always** and **When Done** conditions, and the rules for which transition fires, sub-machines included.

## Key Features

* **Authored in Graph Toolkit**: No parallel editor and no second graph model. States, conditions, options and the Blackboard are the toolkit's own.
* **One Shared Asset, One Small Runner Per Machine**: A thousand machines cost 0.13 ms per tick and allocate nothing.
* **Simulation And Presentation, Kept Apart**: `OnTick` simulates in fixed steps; `OnFrame` animates and smooths every frame, stamped with the last step simulated.
* **Sub-Machines**: Graph Toolkit's subgraph states, with their own Entry, Any State and exits. A transition drawn once on the box applies to every state inside, and a custom Entry runs code as the sub-machine is entered, ticked and left.
* **Peek, Then Consume**: `Evaluate` tests, `OnTaken` consumes, so input is used up exactly when it causes a transition.
* **Context Values**: Plain reads like "is attacking" or "health" become Blackboard variables bound to getters, with no condition class each.
* **A Driver That Installs Itself**: Machines tick right after scripts' `FixedUpdate` and before physics, and present right after scripts' `Update`, all from one loop.
* **Diagnostics That Name The Problem**: Graph markers for anything the importer would skip, every error in the console when a graph is saved or upgraded, and a warning naming both transitions when two of them overlap.
* **Authoring From Code**: Add sub-machines, move states into one keeping what the graph does, and validate a graph from a test.
* **Live Highlighting**: In play mode, the selected object's graph marks its active state and its progress, the transition just taken, and where it just was, and follows the active state across the canvas.
* **Works With fixed-input, Without Depending On It**: When [fixed-input](https://fixed-input.mygamedevtools.com) is installed, ticks come from its clock automatically.

## Installation

To get started with My State Machine, you can install it in two ways:

* [Install from Git](./getting-started/installation.mdx#git)
* [Install from Tarball](./getting-started/installation.mdx#tarball)

It needs Unity `6000.7` or newer, for the Graph Toolkit state machine API, and no other packages.

## Quick Start

A **runtime state** says what a state does: it simulates in fixed steps, and presents every frame:

```cs
using MyGameDevTools.StateMachine;
// [...]

[Serializable]
public sealed class Dashing : RuntimeState<CharacterContext>
{
    public override void OnTick(CharacterContext c, in StateInfo info) => c.Dash.Step(info.TicksInState);
    public override void OnFrame(CharacterContext c, in StateInfo info) => c.Presenter.Play("Dash", info);
}
```

A **runtime condition** says what a transition tests. It peeks while it's tested and consumes only when its transition actually fires:

```cs
[Serializable]
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
}
```

So two transitions can test the same press without one eating it from the other.

You draw the states and transitions in a graph. The importer compiles the graph into a `StateMachineAsset`, and every object that uses it runs through it on its own: one shared asset, one small runner per object, one loop for all of them.

```mermaid
flowchart LR
    G["Graph<br/>(.charfsm)"] -->|imported| A[(StateMachineAsset)]
    A --> R1[Runner: Player]
    A --> R2[Runner: Enemy 1]
    A --> R3[Runner: Enemy 2]
    D[StateMachineDriver] -.->|one pass per fixed step| R1 & R2 & R3
```

:::info
Continue with [Basic Usage](./getting-started/basic-usage.md) to set up a machine from scratch, or read [The Contract](./advanced-usage/the-contract.md) for the six rules every state and condition follows.
:::
