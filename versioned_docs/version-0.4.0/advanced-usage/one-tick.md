---
sidebar_position: 2
description: What happens in one fixed step, and which transition fires.
---

# One Tick

Each fixed step, for each machine:

1. **At most one transition.** The runner checks, from the most general to the most specific:
   - every **Any State** transition on the root canvas;
   - for each [sub-machine](./sub-machines.md) around the active state, outermost first: the transitions drawn from its box, then its own Any State;
   - the active state's own transitions, in the order they were created.

   The first rule that passes fires: its true conditions get `OnTaken`, the old state gets `OnExit`, the new state gets `OnEnter`. A transition into a sub-machine's box or an Exit continues through Entry or the box's routes in the same tick, and ends in a state.
2. **`OnTick`** for the hooks of the sub-machines around the active state, outermost first, then for the active state now active.

```mermaid
flowchart LR
    T([Fixed step]) --> A{Any State rule passes?}
    A -->|yes| F[Fire it]
    A -->|no| B{"Sub-machine rule passes?<br/>outermost first"}
    B -->|yes| F
    B -->|no| S{Own rule passes?<br/>in creation order}
    S -->|yes| F
    S -->|no| K
    F --> O["OnTaken → OnExit → OnEnter"]
    O --> K[OnTick]
```

Without sub-machines, the middle step is empty: Any State, then the state's own rules.

That's all a fixed step does. Presentation happens separately, in the active state's `OnFrame`, once per rendered frame: see [Simulation and Presentation](./simulation-and-presentation.md).

A state always gets one `OnTick` before it can be left, so no state is ever entered and exited without running. That includes the initial state: the first tick after `Start` only runs it.

## Why transitions come first

Reacting is what a player feels. A press or a hit is acted on in the step it arrives, and death interrupts before the old state acts again.

The price is that a state ending itself from its own `OnTick` takes effect one tick later, 20 ms at 50 Hz:

| Step | What happens |
|---|---|
| `T` | `Dashing.OnTick` finishes the dash and sets `Dash.Finished`. |
| `T + 1` | `Dashing → Idle` passes on `Dash Finished` and fires. `Idle.OnTick` runs. |

## A rule

A transition can hold several **rules**, and a rule several **conditions**, combined with Graph Toolkit's And and Or groups. A transition fires when **any** of its rules passes. So `Hurt → Locomotion` can leave after 22 ticks *or* as soon as there is move input once the knockback is over, as two rules on one transition.

When a rule fires, `OnTaken` runs only on its conditions that were true: every condition under an And, and the passing ones under an Or. In a rule `Attack Pressed` AND `Ticks In State ≥ 8`, the press gets `OnTaken` and is consumed. Every true condition is found first and only then told, so one condition consuming input can't change which of its siblings counted as true. Plain reads, like Ticks In State and [context values](./context-values.md), have nothing to consume.

An **empty rule never fires**. Graph Toolkit already warns about a transition with no conditions, and the runtime agrees: an unfinished rule is not "always".

## StateInfo

Every callback gets a `StateInfo`, passed with `in`, so reading it copies nothing and allocates nothing. It holds the machine's facts, never the game's:

| Member | |
|---|---|
| `Tick` | The fixed step being simulated. |
| `EnteredTick` | The step the active state was entered on. |
| `TicksInState` | How many steps have passed since the active state was entered. Zero on the step it was entered. |
| `Previous` | In `OnEnter`, the index of the state that was left, or `StateInfo.None` for the initial state. |
| `Next` | In `OnTaken` and `OnExit`, the index of the state about to be entered, or `StateInfo.None` when the machine stops. |

`Previous` and `Next` are indices into the asset; `StateMachineAsset.GetStateName(index)` turns one into the state's title, for debugging.

## Starting and stopping

**Start** checks Entry's transitions once, the same way as any other state's, and enters the state the first passing rule leads to, otherwise Entry's Always fallback, following sub-machines' Entries down to a state. The hooks of every sub-machine around it get `OnEnter`, outermost first, then the state gets `OnEnter` only; its first `OnTick` comes with the next step.

**Stop** calls the active state's `OnExit`, with `Next` set to `StateInfo.None`, then the hooks of the sub-machines around it, innermost first, and leaves the machine not running. `StateMachineHost` stops its machine when it is disabled. See [The Driver and the Clock](./driver-and-clock.md#running-a-machine-yourself).
