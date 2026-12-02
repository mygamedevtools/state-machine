---
sidebar_position: 11
description: Build and edit graphs from code, for tools and tests, including sub-machines, titles and comparisons.
---

# Authoring from Code

Graph Toolkit's API builds most of a graph from code: `AddState`, `Connect`, a transition's rules and their conditions, and Blackboard variables. `StateMachineAuthoring`, in the package's editor assembly, adds what it leaves out, as extension methods:

| Method | Does |
|---|---|
| `graph.AddSubMachine(name, position)` | Adds an empty sub-machine and returns its box. |
| `graph.MoveIntoSubMachine(states, name, position)` | Moves states into a new sub-machine, keeping what the graph does. |
| `state.Rename(title)` | Titles a state so the title is saved. |
| `condition.SetComparison(comparison)` | Sets a condition's comparison, as its dropdown does. |

Make each edit inside the canvas's undo recording, as with `AddState`, then save the graph:

```cs
graph.UndoBeginRecordStateMachine("Add Climb");
IState climb = graph.AddSubMachine("Climb", new Vector2(400, 0));
graph.UndoEndRecordStateMachine();
StateMachineDatabase.SaveStateMachine(graph);
```

To check what you built, [validate it](./diagnostics.md#from-code).

## Adding a sub-machine

`AddSubMachine` is the canvas menu's **Create Local Subgraph**. The box's state machine starts empty: give it an Entry with an Always transition, and an Exit for each way out.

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

On the parent canvas, route the exit with [Exited Via](./built-in-nodes.md#exited-via). A sub-machine inside a sub-machine works the same way, from the inner canvas. The graph's declaration needs `StateMachineOptions.SupportsSubgraphs`; without it, `AddSubMachine` throws.

## Titles

Setting `State.Title` from code isn't saved, and on a state whose title the toolkit has already numbered, such as a second Exit's "Exit (1)", it doesn't change the title at all. `Rename` titles the state the way renaming it in the graph does. Call it before adding the state, as above, and the toolkit doesn't number it; or after, to rename one.

Name exits this way, so their Exited Via rows read "Exited Via Top" rather than "Exited Via Exit (1)".

## Comparisons

A condition with a comparison dropdown, such as [Ticks In State](./built-in-nodes.md#ticks-in-state), has no public setter for it, and stores one only once it's in a rule. Add it first:

```cs
var ticks = new TicksInStateCondition { Value = 1 };
((IGroupCondition)rule.RootCondition).Add(ticks);
ticks.SetComparison(ConditionComparison.GreaterOrEqual); // Ticks In State ≥ 1
```

`SetComparison` before the condition is in a rule throws. For Graph Toolkit's variable conditions, pass the comparison to `Condition.CreateVariableCondition` instead.

## Moving states into a sub-machine

**Create Local Subgraph** on a selection moves the states but changes what the graph does: transitions that crossed the selection's edge now start or end at the box, so one that left a single state fires from every state inside. `MoveIntoSubMachine` makes the same move, then rewires the graph so it does exactly what it did:

```cs
SubMachineMove move = graph.MoveIntoSubMachine(new[] { hang, shimmy, climbOver }, "Ledge", new Vector2(600, 0));
foreach (string note in move.Notes)
    Debug.LogWarning(note);
StateMachineDatabase.SaveStateMachine(graph);
```

* **Transitions between the moved states** move with them, conditions and all.
* **A transition out** to a state outside now leads to an Exit named after its target, with the same rules, and the box routes that Exit to the target with Exited Via. It still fires only from the state it was drawn from, and reaching the target still takes one transition.
* **A transition in** now enters the box, in the same place in its caller's list. The new Entry leads to that state with Always, or, when callers led to different states, routes each caller with [Entered From](./built-in-nodes.md#entered-from) and leads to the first one's state with Always. A way in Entered From can't tell apart, such as one of a caller's several ways to different states, or one from Any State, an Entry or a box, gets its own route with [Entered Via](./built-in-nodes.md#entered-via).
* **Variable conditions** keep working: the sub-machine's Blackboard gets a variable of the same name for each one they use, which binds to the same context value.
* **Every state keeps the order of its transitions**, which is their priority, inside the box and out. Left to itself, the toolkit's move would sort a moved state's transitions by target, put the transitions into the box at the end of their caller's list, in an order of its own, and drop a second transition between the same two moved states.

`SubMachineMove` returns:

| Property | Holds |
|---|---|
| `Box` | The new box, on the canvas the states were on. |
| `Inside` | The state machine inside the box. |
| `States` | The moved states, in the order given. They have new IDs, so use these from now on. |
| `Notes` | Anything it couldn't keep exactly, and what to check by hand. Empty when it kept everything. |

It moves states, not boxes, and refuses Entry, Any State and Exit, which belong to their canvas. The moved states get new IDs, and so do transitions it redraws to keep their order. Call it outside an undo recording: it records its own steps, so undoing it takes several.

## Graph Toolkit internals

These methods reach Graph Toolkit internals, the ones the graph window's own commands use, because the toolkit has no public API for them yet. The package keeps them working with each Editor it supports, and its tests fail if an update renames one.
