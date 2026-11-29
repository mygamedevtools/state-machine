---
sidebar_position: 5
description: Bind Blackboard variables to getters on the context, instead of a condition class each.
---

# Context Values

Most conditions are plain reads: is attacking, is dashing, health at zero. Instead of a condition class for each, declare what the context can supply, once, in a runtime assembly:

```cs
using System;
using MyGameDevTools.StateMachine;

[Serializable]
public sealed class CharacterValues : ContextValues<CharacterContext>
{
    protected override void Define(Builder b)
    {
        b.Bool ("IsAttacking", c => c.Combat.State.IsAttacking);
        b.Int  ("Health",      c => c.Combat.State.Health);
        b.Float("DashSpeed",   c => c.Dash.Speed);
        b.Enum ("Stance",      c => c.Combat.State.Stance);
    }
}
```

The graph's Blackboard then offers exactly those types. Create a variable with a value's name, and use it in Graph Toolkit's built-in variable condition, comparison dropdown included. The canvas menu's **Add Context Values** creates every missing one at once.

## Binding

A variable binds to the value with the **same name and type**, and validation marks every comparison whose variable doesn't match one, with the names it could be:

```
Skipped a rule on 'Idle → Dead': the variable 'HP' isn't a value of CharacterValues. Rename it to one of: IsAttacking, Health, DashSpeed, Stance.
```

These are bindings, not copies. Each comparison calls a getter shared by every machine, at about the cost of a condition class, and nothing is copied into a per-machine store. A getter reads the context it is given and nothing else.

| Builder method | Blackboard type | Comparisons |
|---|---|---|
| `Bool(name, getter)` | `bool` | `=`, `≠` |
| `Int(name, getter)` | `int` | all six |
| `Float(name, getter)` | `float` | all six |
| `Enum<T>(name, getter)` | `T` | by underlying integer, the way Graph Toolkit stores it |

Names must be unique, because variables bind by name. Declare **one** `ContextValues<TContext>` class per context type: with none, the Blackboard offers no types; with several, validation asks you to keep one.

:::tip
Int values also drive [Ticks In State vs Variable](./built-in-nodes.md#ticks-in-state-vs-variable), so a duration can come from the context too.
:::

## What isn't a value

Input presses aren't values. They have to be consumed, so they stay conditions with `OnTaken`. See [rule 2](./the-contract.md#2-evaluate-peeks-ontaken-consumes).

## Seeing them in play mode

The Blackboard in the graph window only shows each variable's default; Graph Toolkit has no way to show a running machine's values. The host's inspector does instead: see [Debugging in Play Mode](./debugging.md#the-info-section).

## One graph, many characters

Characters that behave alike should share a graph, even when their details differ. Put what differs on the context, not in the graph:

* **A state that varies per character** delegates to a component on the context. One **Skill** state can start, run and end whatever skill the character has, a stomp, a dash or a projectile, so three enemies share one graph instead of keeping three that differ in a single state.
* **A duration that varies per character** comes from the context through **Ticks In State vs Variable**, rather than a number fixed in the graph.

The graph stays the shared behaviour; the context is the character. That's [rule 1](./the-contract.md#1-runtime-states-and-conditions-hold-configuration-only) of the contract, applied to a whole cast.
