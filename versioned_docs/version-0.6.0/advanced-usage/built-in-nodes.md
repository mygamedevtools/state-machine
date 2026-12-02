---
sidebar_position: 4
description: Entry, Any State, Exit, Always, When Done, Exited Via, Entered From, Entered Via, Ticks In State, Ticks In Sub-Machine and Ticks In State vs Variable.
---

# Built-in Nodes

Every graph is offered three states and eight conditions of the package's own, whatever its context type. Exit, Exited Via, Entered From, Entered Via and Ticks In Sub-Machine belong to [sub-machines](./sub-machines.md).

## Entry

**Entry** picks the initial state. Its transitions are checked once, when the machine starts, the same way as any other state's. So `Entry → Dying: Is Dead` before `Entry → Moving: Always` works as you'd expect.

A graph has exactly one Entry, and so does each [sub-machine](./sub-machines.md), where it picks where a caller lands, for example with [Entered From](#entered-from) or [Entered Via](#entered-via). Each needs exactly one Always transition, so there's always a state to start in.

Derive from Entry and implement `IStateBuilder` to run code as its machine or sub-machine is entered, ticked and left: see [Code for the whole sub-machine](./sub-machines.md#code-for-the-whole-sub-machine).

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

**Always** is Entry's fallback: the state the machine starts in when none of Entry's other rules passes.

* It must be the only condition in its rule.
* Only Entry can have it, and every Entry, the root's and each sub-machine's, needs exactly one.

On any other state, a fallback would be taken on the first tick no other rule passes, so the state would never last. Validation marks Always anywhere but Entry as an error, and points to [When Done](#when-done), the way to leave a state when it's finished. A sub-machine's box routes its exits with [Exited Via](#exited-via) instead.

Always is checked **last**, whatever order it was drawn in. It's the one exception to [creation order](./the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides).

## When Done

**When Done** passes once the active state has finished what it does. The state decides, through two optional overrides on its runtime class:

| Override | For a state that | Example |
|---|---|---|
| `Progress` | Knows its length. Returns how far through it is, from 0 to 1. | An attack that lasts thirty ticks. |
| `IsDone` | Finishes on something other than time. | A dash that has covered its distance. |

```cs
public override float? Progress(CharacterContext c, in StateInfo info) => info.TicksInState / (float)c.Combat.AttackTicks;

public override bool IsDone(CharacterContext c, in StateInfo info) => c.Dash.Covered >= c.Dash.Distance;
```

`IsDone` defaults to `Progress` reaching 1, so a state that overrides neither never finishes, and When Done never passes for it. Both must only read, like a condition's `Evaluate`, and they get the context, so a length can differ per character. A state that reports `Progress` also gets an exact progress bar in [live highlighting](./debugging.md#live-highlighting).

* It combines with other conditions like any other: `When Done` AND `Grounded` waits for both.
* On an Any State transition it asks the active state, so `Any State → Idle: When Done` sends every state that finishes to Idle.
* Entry can't use it, the root's or a sub-machine's: no state inside has run yet when Entry's rules are checked. Validation marks it as an error.
* A sub-machine's box can't use it either: its rules fire from whichever state is active inside, so it would fire as soon as that one finished. A sub-machine is finished when it reaches an [Exit](#exit).
* When the graph is imported, a When Done rule on a state whose runtime class overrides neither `Progress` nor `IsDone` is reported as a warning in the console. Validation runs no game code, so it can't tell.

## Exit

**Exit** leaves the [sub-machine](./sub-machines.md) it's in. A transition into it continues, in the same tick, through the routes drawn from the sub-machine's box. A sub-machine can have several; rename them in the graph to tell them apart. Validation marks an Exit on the root canvas, which has nothing to exit to.

## Exited Via

**Exited Via** passes while a sub-machine is being left through the Exit it picks. It only works on a transition drawn from a sub-machine's box, where it makes that transition an exit route, checked only when the exit is reached.

* Every exit needs a route whose only condition is Exited Via picking it. A route that tests more is checked before the plain ones, whatever order they were drawn in.
* Add it from the **Add Condition** menu, which lists the box's exits under **Exited Via**, and change the exit from the dropdown in its row.
* It follows the Exit itself, so renaming the Exit keeps it attached. Validation marks one with no exit picked, one whose exit was deleted, and one picking another box's exit.

See [Transitions drawn from the box](./sub-machines.md#transitions-drawn-from-the-box).

## Entered From

**Entered From** passes when the transition entering a sub-machine left the state it picks. It only works on a sub-machine's Entry, where it routes callers by where they come from, with no context value to tell them apart:

| Rule | Means |
|---|---|
| `Entry → Descend: Entered From Ledge` | Entered from Ledge, the climb starts in Descend. |
| `Entry → Grab: Always` | Entered from anywhere else, it starts in Grab. |

* It names the state left even through nested Entries, so a sub-machine inside another sees the state outside both.
* Add it from the **Add Condition** menu, which lists the states outside the sub-machine under **Entered From**, and change the state from the dropdown in its row.
* It follows the state itself, so renaming the state keeps it attached. Validation marks one with no state picked, one whose state was deleted, one picking a state inside its own sub-machine, and one used anywhere but on a sub-machine's Entry. The root's Entry runs when the machine starts, when no state has been left.

See [Where a caller lands](./sub-machines.md#where-a-caller-lands).

## Entered Via

**Entered Via** passes when a sub-machine is entered through the transition it picks, one of the transitions into its box. It's the incoming counterpart of [Exited Via](#exited-via), and only works on a sub-machine's Entry. Where Entered From tells callers apart by the state they leave, Entered Via tells apart the ways in themselves, such as Grab's two transitions into the Ledge box:

| Rule | Means |
|---|---|
| `Entry → Hang: Entered Via Grab → Ledge #2` | Entered through Grab's second transition into Ledge, the ledge starts in Hang. |
| `Entry → Climb Over: Always` | Entered any other way, including Grab's first transition, it starts in Climb Over. |

* It can also pick a transition from Any State, from the canvas's Entry or from another sub-machine's box, which Entered From can't name.
* On a sub-machine inside another, it picks a transition into its own box, on the canvas around it. Entered From, by contrast, names the state left outside both.
* Add it from the **Add Condition** menu, which lists the transitions into the box under **Entered Via**, and change the transition from the dropdown in its row. A state with several transitions into the box gets them numbered in their order: "Grab → Ledge #1", "Grab → Ledge #2".
* It follows the transition itself, so redrawing that transition detaches it, and its row shows "(missing)". Validation marks one with no transition picked, one whose transition was deleted, redrawn or no longer leads into the box, and one used anywhere but on a sub-machine's Entry.

See [Where a caller lands](./sub-machines.md#where-a-caller-lands).

## Ticks In State

**Ticks In State** compares how many fixed steps the active state has run with a number, counting from zero on the step it was entered. It's the tick-based counterpart of an Animator's exit time:

| Rule | Means |
|---|---|
| `Ticks In State ≥ 20` | End a state after twenty steps. |
| `Attack Pressed` AND `Ticks In State ≥ 8` AND `Ticks In State < 30` | A combo window, open from step 8 until step 30. |

On an Any State transition, it reads the active state's ticks.

Validation marks a comparison with a negative number, since a state can't have run for a negative number of ticks.

## Ticks In Sub-Machine

**Ticks In Sub-Machine** compares how many fixed steps a [sub-machine](./sub-machines.md) has been active with a number, without resetting as its states change. On a box's transition or its Any State, it reads that sub-machine's time; on a state's own transition, the time of the sub-machine the state sits in. It can't be used on Entry. See [Time in a sub-machine](./sub-machines.md#time-in-a-sub-machine).

## Ticks In State vs Variable

**Ticks In State vs Variable** compares the same count with an **int Blackboard variable** instead of a number, read from the context on every evaluation, so a duration can differ per character.

With `EvadeTicks` bound to `c => c.Evade.DurationTicks` as a [context value](./context-values.md), a transition reading `Ticks In State ≥ EvadeTicks` ends each character's evade after its own duration.

* Add it from the **Add Condition** menu, which lists the graph's int variables under **Ticks In State vs**.
* Change the variable from the dropdown in its row.

It points at the variable itself, the way Graph Toolkit's variable conditions do, so renaming the variable keeps it attached. Validation marks a deleted variable, one that's no longer an int, and one your context values don't declare.

## Empty rules

**An empty rule never fires.** Graph Toolkit already warns about a transition with no conditions, and the runtime agrees: an unfinished rule is not "always". The same goes for an empty And or Or group.
