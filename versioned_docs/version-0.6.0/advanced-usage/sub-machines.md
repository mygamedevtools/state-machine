---
sidebar_position: 4.5
description: Group states under one box, with its own Entry, Any State and exits, and code that runs as it's entered and left.
---

# Sub-Machines

A **sub-machine** is a box on the canvas with a state machine inside it: Graph Toolkit's subgraph state. Use one when several states share transitions or setup, such as a climb with its grab, hang and climb-over:

* a transition that applies to the whole climb is drawn once, on the box, instead of from every state inside;
* the climb's setup and wind-down live in one place, however the climb is entered or left.

On the root canvas, Climb is one box:

```mermaid
flowchart LR
    W[Walk] -->|"Climb Pressed"| C[["Climb"]]
    C -->|"Exited Via Drop"| F[Fall]
    C -->|"Exited Via Top"| W
```

Inside it, its own Entry picks where the climb starts, and two exits lead out:

```mermaid
flowchart LR
    E([Entry]) -->|"Entered From Ledge"| D[Descend]
    E -->|"Always"| G[Grab]
    G -->|"When Done"| H[Hang]
    D -->|"When Done"| H
    H -->|"Down Pressed"| X1(["Exit: Drop"])
    H -->|"Up Pressed"| O[Climb Over]
    O -->|"When Done"| X2(["Exit: Top"])
```

## Creating one

Turn sub-machines on in the graph's declaration:

```cs
[Serializable, StateMachine("charfsm", StateMachineOptions.SupportsSubgraphs)]
class CharacterFsm : StateMachineGraph<CharacterContext> { }
```

Then right-click the canvas and choose **Create Local Subgraph**, or select states and press `Ctrl/Cmd+Shift+L` to move them into one. Double-click the box to open it; the breadcrumbs at the top of the window lead back. Rename the box in the Graph Inspector.

:::warning[Converting a selection]
Creating a sub-machine from a selection keeps the transitions that crossed its edge, but attaches them to the box, and that changes what they mean. Check each one:

* a transition that led **into** one of the moved states now enters through the sub-machine's Entry;
* a transition that left **from** one of them now fires from every state inside (see [below](#transitions-drawn-from-the-box));
* the order of transitions, which is their priority, changes: a moved state's transitions are sorted by target, the transitions into the box go to the end of their caller's list, in an order of their own, and a second transition between the same two moved states is dropped.

From code, `MoveIntoSubMachine` does the conversion and keeps what each transition meant: see [Authoring from Code](./authoring-from-code.md#moving-states-into-a-sub-machine).
:::

## Inside a sub-machine

| Node | |
|---|---|
| **Entry** | Required, with an Always fallback, like the root's. Its rules choose where a caller lands: see [below](#where-a-caller-lands). |
| **Any State** | Optional. Applies only to the states inside this sub-machine. |
| **Exit** | Leaves the sub-machine. A sub-machine can have several; rename them in the graph to tell them apart, such as **Top** and **Drop**. |

Exits are red, with an arrow leaving a bracket. On the parent's canvas, the box itself is teal.

## Where a caller lands

A transition into the box enters through the sub-machine's Entry, and Entry's rules pick the state. They're checked in the same tick, as part of the same transition:

* **Entered From** routes by the state the transition left, with no game code: `Entry → Descend: Entered From Ledge` starts the climb in Descend when it's entered from Ledge, and `Entry → Grab: Always` in Grab from anywhere else. The **Add Condition** menu lists the states outside the sub-machine under **Entered From**. It names the state left even through nested Entries.
* **Entered Via** routes by the transition into the box, for a caller with several ways in: when Grab has two transitions into Ledge, `Entry → Hang: Entered Via Grab → Ledge #2` sends the second one to Hang, and the first lands wherever Always leads. It can also name a way in from Any State, from the canvas's Entry or from another box. The **Add Condition** menu lists the transitions into the box under **Entered Via**.
* **A context value** routes by anything the game knows, such as `At Top Edge`.
* **Your own conditions** can read `info.Previous`: on a sub-machine's Entry, it's the state the transition is leaving.

## Transitions drawn from the box

On the parent's canvas, a box's transitions come in two kinds.

**A conditional rule fires from any state inside the sub-machine.** It's an Any State scoped to the box, drawn where its target is visible: `Ground → Drown: Deep Water` applies whether the character is walking, approaching a ledge or waiting at an edge.

**A rule with Exited Via routes an exit.** It's taken when the sub-machine reaches that Exit, and never checked otherwise.

* Every exit needs a route whose **only** condition is Exited Via picking it: where that exit leads, such as `Climb → Fall: Exited Via Drop`. Validation marks an exit without one.
* A route that tests more, such as `Exited Via Drop` AND `Over Water`, is checked **before** the plain ones, whatever order they were drawn in. So the plain route is that exit's default.
* Add Exited Via from the **Add Condition** menu, which lists the box's exits under **Exited Via**, and change the exit from the dropdown in its row. It follows the Exit itself, not its title, so renaming an Exit keeps its routes attached.

Two conditions can't be used on a box:

* **Always**, which only Entry can have. A box routes its exits with Exited Via instead.
* **When Done**. A box's rules fire from whichever state is active inside, so When Done would fire as soon as that one finished: Grab, before the climb even reached Hang. A sub-machine is finished when its states lead to an Exit.

## One transition, through every node

A transition into a box continues through its Entry, and a transition into an Exit continues through the box's routes, in the **same tick**. The whole chain is one transition, ending in a state:

```mermaid
flowchart LR
    H[Hang] -->|"Down Pressed"| X(["Exit: Drop"])
    X -.->|"same tick"| R{"Climb's routes"}
    R -->|"Exited Via Drop"| F[Fall]
```

Every condition along the chain is found true first, and only then gets `OnTaken`. So an Entry rule can test the same press as the transition that led into the box, without the press being consumed in between.

Sub-machines nest, and a box's transition can lead to an Exit on its own canvas. With a Ledge sub-machine inside Climb, `Ledge → Drop` drawn inside Climb, to Climb's own Exit, leaves Ledge and Climb in one go, and only from the ledge states.

## Which transition fires

From the most general to the most specific (see [One Tick](./one-tick.md)):

1. the root canvas's Any State;
2. for each sub-machine around the active state, outermost first: the conditional rules drawn from its box, then its own Any State;
3. the active state's own transitions.

A box's exit routes aren't in this list: they're only checked when one of its exits is reached.

## Code for the whole sub-machine

Code that belongs to the whole sub-machine goes on a **custom Entry**. Derive from `Entry`, give it a `[State]` attribute of its own so the Add menu lists it by name, and implement `IStateBuilder`:

```cs
[Serializable, State("Climb", StateMachineStyle.EntryIcon, "Climb Entry")]
public sealed class ClimbEntry : Entry, IStateBuilder<CharacterContext>
{
    public RuntimeState<CharacterContext> Build() => new ClimbHooks();
}

[Serializable]
public sealed class ClimbHooks : RuntimeState<CharacterContext>
{
    public override void OnEnter(CharacterContext c, in StateInfo info) => c.Motor.Declare(Mode.Climb);
    public override void OnExit(CharacterContext c, in StateInfo info) => c.Climb.End(); // however the climb is left
}
```

Place it inside the sub-machine in place of the plain Entry. The runtime state it builds is the sub-machine's **hooks**:

| Callback | Runs |
|---|---|
| `OnEnter` | When a transition crosses into the sub-machine. |
| `OnTick`, `OnFrame` | While any state inside it is active, before that state's own. |
| `OnExit` | When a transition leaves it. |

Leaving, the state's `OnExit` runs first, then the hooks of each sub-machine being left, innermost first. Entering, the hooks of each sub-machine being entered run outermost first, then the state's `OnEnter`. Moving between states inside a sub-machine runs no hooks.

In hooks, `info.Previous` and `info.Next` are the states at either end of the transition, and `info.TicksInState` counts time in the sub-machine. A custom Entry on the root canvas gives the whole machine hooks, from `Start` to `Stop`.

## Time in a sub-machine

**Ticks In Sub-Machine** counts how long a sub-machine has been active, without resetting as its states change, such as time on the climb for a stamina drain:

* on a box's transition, or on its Any State, it reads that sub-machine's time;
* on a state's own transition, the time of the sub-machine the state sits in, or, on the root canvas, the time since the machine started.

It can't be used on Entry, before the sub-machine has started.

## Reading where the machine is

The active state is always a state, never a box: the machine is in a sub-machine by being in one of its states.

```cs
int climb = asset.IndexOfSubMachine("Climb");          // once
bool climbing = machine.IsInSubMachine(climb);         // directly, or in a sub-machine nested inside it
string path = asset.GetStatePath(machine.ActiveState); // "Climb › Ledge › Hang"
```

The host's **Info** section shows the active state with its path, and [live highlighting](./debugging.md#sub-machines) marks the box the character is in.

## Blackboard variables

Each canvas has its own Blackboard: the root's variables aren't visible inside a sub-machine, and the other way around. Since a variable binds to a [context value](./context-values.md) by name, a `Health` variable on the root canvas and one inside Climb read the same value. Create the variables a sub-machine's conditions need on its own canvas, for example with **Add Context Values** from its canvas menu.

## Limits

* Only sub-machines stored in the graph's own file, Graph Toolkit's **local** subgraphs, are supported. Validation asks to unpack a subgraph from another file into a local one.
* From code, sub-machines are created with the package's [authoring API](./authoring-from-code.md), since Graph Toolkit has no public one. Moving a box into another sub-machine from code isn't supported yet.
