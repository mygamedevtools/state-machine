---
sidebar_position: 8
description: Graph markers, import errors, validating from code, overlap warnings, and when each one runs.
---

# Diagnostics

Each problem is reported where it can be fixed: on the graph for what's drawn, in the console for anything that leaves something out of the compiled asset, and at runtime for what only playing can show.

## In the graph

Validation runs on every edit and puts a marker on the state or transition concerned:

| Marker | Severity |
|---|---|
| No Entry, or more than one, on the root canvas or in a sub-machine | Error |
| An Entry without an Always transition, with more than one, or leading straight to an Exit | Error |
| An Always transition anywhere but Entry | Error |
| A When Done transition on Entry or on a sub-machine's box | Error |
| An Exit on the root canvas | Error |
| An Exit nothing is sure to lead on from: its box has no transition whose only condition is Exited Via picking it | Error |
| A sub-machine stored in another graph file | Error |
| A state that doesn't build for the graph's context | Error |
| An empty rule or group, which never fires | Warning |
| Always mixed with other conditions in one rule | Warning |
| A condition that doesn't build for the graph's context | Warning |
| A variable comparison whose variable isn't a context value, or has the wrong type | Warning |
| Ticks In State against a negative number | Warning |
| Exited Via with no exit picked, picking a deleted exit or another box's, or used anywhere but on a box's transition | Warning |
| Entered From with no state picked, picking a deleted state or one inside its own sub-machine, or used anywhere but on a sub-machine's Entry | Warning |
| Entered Via with no transition picked, picking one that was deleted, redrawn or no longer leads into the box, or used anywhere but on a sub-machine's Entry | Warning |
| A sub-machine's Entry rule that's never taken, because an earlier one tests only the same way in, such as a second Entered From Grab | Warning |
| A second transition routing the same exit with Exited Via alone, which is never taken | Warning |
| Two exits with one title in a sub-machine | Warning |
| Ticks In Sub-Machine on an Entry | Warning |
| A transition into Entry or Any State, which can't be entered | Warning |

A **warning** means the importer skips that rule or transition and compiles the rest. An **error** means the graph can't run as drawn. Each message says what to do:

```
Entry needs a transition whose only condition is Always, so the machine always has a state to start in.
```

A sub-machine is validated with the graph around it, so each marker shows on the canvas its state or transition is drawn on.

While the graph's window is open, Graph Toolkit also prints each new marker to the console once, prefixed with the asset path.

## In the console

**Every error.** The importer logs each error, prefixed with the asset path and, inside a sub-machine, its path. An error means something was left out of the compiled asset, or that it can't start, so a graph saved with one is never silent. Nor is one that a package upgrade breaks: upgrading reimports every graph.

```
Assets/Characters/Player.charfsm: in 'Climb': 'Hang' can't have an Always transition ('Hang → Over'): only Entry can. To leave the state when it finishes, use When Done.
```

While the window is open, an error can show twice: once as Graph Toolkit's marker, once from the import. Warnings stay on the graph. A new graph that has only its Entry and Any State reports nothing.

**What only running your code can find**, as well:

* a `Build()` that throws, with the exception's message;
* a `Build()` that returns null;
* a runtime object that isn't `[Serializable]`;
* as a warning, a [When Done](./built-in-nodes.md#when-done) transition on a state whose runtime class overrides neither `Progress` nor `IsDone`, so it never finishes.

```
Assets/Characters/Player.charfsm: Build() on 'Dashing' returned null instead of a runtime state.
```

## From code

`graph.Validate()`, or `StateMachineGraph.Validate(path)`, returns everything the importer finds, warnings included, without importing. Each `StateMachineDiagnostic` has its `Message`, `IsError`, the `SubMachine` path, and the Graph Toolkit object it's on. A test can keep a graph free of errors:

```cs
[Test]
public void PlayerGraph_HasNoErrors() =>
    Assert.IsEmpty(StateMachineGraph.Validate("Assets/Characters/Player.charfsm").Where(d => d.IsError));
```

Like the importer, it runs your `Build()` methods, so it also reports a build that throws.

## At runtime

In the editor and in development builds, which define `UNITY_ENABLE_CHECKS`:

* **Overlapping siblings** are named once each. When a rule fires, the runner checks whether a later sibling with another destination would also have passed, and if so says which won and why ([rule 5](./the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides)):

  ```
  [StateMachine] 'Character' on 'Player': 'Attacking → Combo' and 'Attacking → Moving' both passed at tick
  4120. Took 'Attacking → Combo' (created first).
  ```

  The check re-evaluates conditions, which is one more reason `Evaluate` must never consume. It compiles out of release builds.

In every build:

* **A machine that can't start** throws when it's created, naming the asset and what's wrong, rather than failing on its first tick:

  ```
  'Character' can't run with a EnemyContext context: state 'Dashing' is a Dashing, built for a CharacterContext context.
  ```

  The same goes for a state whose type was renamed or deleted since the graph was imported, and for a variable comparison the context values no longer declare.

* **Driving a machine from its own callbacks** throws: starting, ticking or stopping it from inside `OnEnter`, `OnTick`, `OnFrame`, `OnExit` or a condition ([rule 4](./the-contract.md#4-change-state-through-the-graph-never-from-inside-a-callback)).

* **An exception in a state or condition** is logged, and the driver moves on to the next machine.

A rule turned off in Graph Toolkit is skipped silently, as the toolkit intends.

## Reimporting

Editing a `Build()` method or a runtime class reimports every graph on its own, so a compiled asset never runs stale code. That includes moving a runtime class to another assembly.
