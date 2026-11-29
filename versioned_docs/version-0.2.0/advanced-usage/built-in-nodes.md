---
sidebar_position: 4
description: Entry, Any State, Always, Ticks In State and Ticks In State vs Variable.
---

# Built-in Nodes

Every graph is offered two states and three conditions of the package's own, whatever its context type.

## Entry

**Entry** picks the initial state. Its transitions are checked once, when the machine starts, the same way as any other state's. So `Entry → Dying: Is Dead` before `Entry → Moving: Always` works as you'd expect.

A graph has exactly one Entry, and it needs exactly one Always transition, so the machine always has a state to start in.

## Any State

**Any State** transitions can fire from whichever state is active, and are checked before that state's own. They are how an interrupt, like a hit or death, leaves every state without a transition drawn from each.

By default they never re-enter the state that is already active, so a death transition doesn't restart death every tick. Turn on **Can Transition To Self** on an Any State node to let its transitions restart their target, for example so a new hit restarts a stagger.

A graph can have several Any State nodes, each with its own setting:

```mermaid
flowchart LR
    A1["Any State"] -->|"Health ≤ 0"| D[Death]
    A2["Any State (Re-entry)<br/>Can Transition To Self"] -->|"Was Hit AND Health > 0"| H[Hurt]
```

## Always

**Always** makes a transition the fallback: taken only when none of the state's other rules passes.

* It must be the only condition in its rule.
* A state has at most one.
* It can't lead back to the same state, which would re-enter every tick.
* Any State can't have one, since it would fire from every state on every tick.

Always is checked **last**, whatever order it was drawn in. It's the one exception to [creation order](./the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides).

## Ticks In State

**Ticks In State** compares how many fixed steps the active state has run with a number, counting from zero on the step it was entered. It's the tick-based counterpart of an Animator's exit time:

| Rule | Means |
|---|---|
| `Ticks In State ≥ 20` | End a state after twenty steps. |
| `Attack Pressed` AND `Ticks In State ≥ 8` AND `Ticks In State < 30` | A combo window, open from step 8 until step 30. |

On an Any State transition, it reads the active state's ticks.

Validation marks a comparison with a negative number, since a state can't have run for a negative number of ticks.

## Ticks In State vs Variable

**Ticks In State vs Variable** compares the same count with an **int Blackboard variable** instead of a number, read from the context on every evaluation, so a duration can differ per character.

With `EvadeTicks` bound to `c => c.Evade.DurationTicks` as a [context value](./context-values.md), a transition reading `Ticks In State ≥ EvadeTicks` ends each character's evade after its own duration.

* Add it from the **Add Condition** menu, which lists the graph's int variables under **Ticks In State vs**.
* Change the variable from the dropdown in its row.

It points at the variable itself, the way Graph Toolkit's variable conditions do, so renaming the variable keeps it attached. Validation marks a deleted variable, one that's no longer an int, and one your context values don't declare.

## Empty rules

**An empty rule never fires.** Graph Toolkit already warns about a transition with no conditions, and the runtime agrees: an unfinished rule is not "always". The same goes for an empty And or Or group.
