---
sidebar_position: 5
---

# Troubleshooting

## The machine never starts

```
'Character' has no initial state: no Entry rule passed and Entry has no Always fallback.
```

Entry needs a transition whose only condition is **Always**, so there is always a state to start in. The graph marks a missing one as an error; fix the marker on **Entry** and save. See [Entry](./advanced-usage/built-in-nodes.md#entry).

If the host logs `No state machine assigned`, its **State Machine** field is empty.

A [sub-machine](./advanced-usage/sub-machines.md) needs the same: an Entry with an Always transition. A missing one is marked on the sub-machine's box or its Entry.

## A graph logs errors after saving or upgrading

```
Assets/Characters/Player.charfsm: 'Hang' can't have an Always transition ('Hang → Over'): only Entry can. To leave the state when it finishes, use When Done.
```

The importer logs every error, so a graph that an upgrade made invalid says so as soon as it's reimported. Each error left something out of the compiled asset, or stops the machine from starting; the message names the state or transition, and, inside a sub-machine, its path. Open the graph, fix the marker, and save.

Before 0.5.0, some of these errors were only marked on the graph, so a graph that imported quietly then may log one now. A common one is an Always transition out of a state other than Entry, an error since 0.3.0: to leave a state as soon as it has run once, use Ticks In State ≥ 1; to leave it when it finishes, use [When Done](./advanced-usage/built-in-nodes.md#when-done).

To find every graph with errors without opening each one, [validate them from code](./advanced-usage/diagnostics.md#from-code).

## A sub-machine leaves to the wrong place, or throws when it leaves

```
'Character': 'Climb' was left through Exit 'Drop', but no route from its box passed: give the box a transition whose only condition is Exited Via 'Drop'.
```

Every exit needs a route whose only condition is Exited Via picking it, and validation marks an exit without one. A route that tests more is checked before the plain one, so add conditions there rather than to the plain route. See [Transitions drawn from the box](./advanced-usage/sub-machines.md#transitions-drawn-from-the-box).

A transition drawn from the box without Exited Via fires from **every** state inside, not when the sub-machine finishes. To leave when it's done, lead its states to an Exit.

## A machine doesn't tick

Work through the causes in order:

1. **It isn't registered.** A machine you [run yourself](./advanced-usage/driver-and-clock.md#running-a-machine-yourself) needs `StateMachineDriver.Register` as well as `Start`. A `StateMachineHost` does both while it's enabled.
2. **Another package replaced the player loop.** If `StateMachineDriver.IsInstalled` is `false` in play mode, a package called `PlayerLoop.SetPlayerLoop` with a copy taken before the driver installed. Call `StateMachineDriver.Reinstall()` once it has installed itself.
3. **There is no fixed step.** The driver ticks from the fixed-update phase. With `Time.timeScale` at `0`, no fixed steps run, so no machine ticks; `OnFrame` keeps running.

If the console says the player loop has no FixedUpdate or Update phase, the project builds its own loop: tick machines with `RuntimeStateMachine.Tick` from a loop it controls.

## A transition never fires

* **The rule is empty.** An empty rule, or an empty And or Or group, never fires. The transition has a warning marker.
* **The rule was skipped.** Any warning marker on the transition means the importer left that rule out. The message says why, such as a variable that isn't a context value.
* **An earlier sibling won.** Two rules out of the same state passed together and the one created first fired. The console names both. Make the conditions exclusive. See [rule 5](./advanced-usage/the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides).
* **It's an Any State transition to the active state.** Any State never re-enters the state already active, unless **Can Transition To Self** is on.
* **The state was just entered.** A state always gets one `OnTick` before it can be left, so a transition out of it fires on the following step at the earliest.

## A press is used up by the wrong transition

A condition is consuming in `Evaluate`. Move the consume to `OnTaken`, and keep `Evaluate` to a peek. See [rule 2](./advanced-usage/the-contract.md#2-evaluate-peeks-ontaken-consumes).

## One character's state shows up on another

A runtime state or condition is holding per-character data in a field. One instance is shared by every character running the graph; move that data onto the context. See [rule 1](./advanced-usage/the-contract.md#1-runtime-states-and-conditions-hold-configuration-only).

## A state behaves differently at different frame rates

It's simulating in `OnFrame`, or measuring with `Time.deltaTime`. Simulate in `OnTick`, and measure durations with `info.TicksInState`. See [rule 3](./advanced-usage/the-contract.md#3-simulate-in-ontick-measured-in-ticks).

## Starting, ticking or stopping a machine throws

```
'Character' was started, ticked or stopped from inside one of its own callbacks.
Change state through conditions, and leave driving the machine to its owner.
```

A state or condition called `Start`, `Tick` or `Stop` on its own machine, or disabled the host that runs it, from inside a callback. Change something a condition reads instead, and let the graph change state on the next tick. See [rule 4](./advanced-usage/the-contract.md#4-change-state-through-the-graph-never-from-inside-a-callback).

## The import fails

The importer names the state or condition whose `Build()` threw, returned null, or returned an object that isn't `[Serializable]`. Mark every runtime state and condition `[Serializable]`, and build it from the node's options alone. See [rule 6](./advanced-usage/the-contract.md#6-every-object-build-returns-is-serializable-and-built-from-options-alone).

An option name that doesn't match, or holds another type, throws from `this.Option<T>(name)`, naming the state. Share a `const` between `OnDefineOptions` and `Build`.

## The Blackboard offers no types

The graph finds its types from your `ContextValues<TContext>` class. With none, or with more than one for the same context, it offers nothing. Declare exactly one, in a runtime assembly, marked `[Serializable]`. See [Context Values](./advanced-usage/context-values.md).

## A machine can't run with its context

```
'Character' can't run with a EnemyContext context: state 'Dashing' is a Dashing, built for a CharacterContext context.
```

The asset was built for a different context type than the host or `RuntimeStateMachine` that runs it. Assign a graph of the right type.

If the message says a state **is missing**, its runtime class was renamed or deleted since the graph was imported. Reimport the graph.

## info.Tick doesn't match fixed-input's tick

The fixed-input integration installs its clock only when no custom clock is in place. If the project sets `StateMachineDriver.Clock` itself, that clock wins. Point fixed-input at the project's clock instead, and leave the driver's alone. See [With fixed-input](./advanced-usage/fixed-input.md#a-clock-of-your-own).

## Known issues in Graph Toolkit

These are in Graph Toolkit in the Unity `6000.7` beta, not in this package:

* **A `NullReferenceException` when opening a graph window.** It's thrown inside the toolkit (`PublicDatabaseProviderImp.get_AvailableVariableTypes`), on the first window opened after the Editor starts and while an asset is being imported. The window works anyway, and reopening it is clean.
* **A state title set from code isn't saved.** Titles renamed in the graph are. Use the package's [`Rename`](./advanced-usage/authoring-from-code.md#titles) instead.
* **Saving a graph that has a sub-machine logs a warning:** "The type … SubgraphStateModelImp is being serialized by [SerializeReference], but is missing the [Serializable] attribute". The graph saves and loads correctly.
* **There's no public API to create a sub-machine from code,** or to set a condition's comparison. The package's [authoring methods](./advanced-usage/authoring-from-code.md) do both through toolkit internals.
* **The toolkit ignores a color set on a sub-machine's box;** the package colors the box in the window instead.
* **Graph files change on every script reload.** Saving a graph writes each Blackboard variable's type with CoreCLR's assembly name, such as `System.Int32, System.Private.CoreLib`. On every script reload, the toolkit's `GraphObjectStartupMigrator` rewrites graph files on disk to Mono's name, `System.Int32, mscorlib`. Both forms load the same type. Commit graphs in the `mscorlib` form a reload produces, so only real edits show up as changes.
* **A graph is flagged as unsaved with nothing edited.** A graph left open in the window through play mode and script reloads can end up flagged as unsaved, which prompts to save when entering play mode. Answering the prompt either way is safe. This and the type-name rewrite have been reported to Unity.
