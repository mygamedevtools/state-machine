---
sidebar_position: 1
description: The six rules every state and condition follows, and what breaks without each.
---

# The Contract

Six rules. Each one is short, and each one is load-bearing.

## 1. Runtime states and conditions hold configuration only

Per-object data lives in the context.

One instance of each is built per node in the graph and shared by every object that runs it. A field on a runtime state is a setting, like a speed or a damage, read from the node's options when the graph was imported:

```cs
[Serializable]
public sealed class Dashing : RuntimeState<CharacterContext>
{
    [SerializeField] float _speed;               // configuration: the same for everyone

    public Dashing(float speed) => _speed = speed;

    public override void OnTick(CharacterContext c, in StateInfo info) =>
        c.Dash.Step(_speed, info.TicksInState);  // progress: on this character's context
}
```

*Break it and* one character's dash progress shows up on every character running the same graph.

## 2. `Evaluate` peeks. `OnTaken` consumes

`Evaluate` must change nothing. `OnTaken` runs only on the conditions that were true in the rule that fired, which is the one place to consume input.

```cs
public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
```

*Break it and* consider two transitions out of `Attacking`: attack plus a timing window, then attack alone. Outside the window, a condition that consumed while merely testing would eat the press whenever its own second clause failed, and the second transition would never see it. [Overlap diagnostics](./diagnostics.md#at-runtime) also re-evaluate conditions, so a consuming `Evaluate` would use up input for a rule that never fired.

## 3. Simulate in `OnTick`, measured in ticks

`OnFrame` is presentation only. Durations come from `info.TicksInState`, not from `Time.deltaTime`.

*Break it and* behaviour depends on the frame rate. A dash that advances in `OnFrame` covers a different distance at 30 and at 144 frames per second, and the transition that ends it fires on a different step.

:::tip
`OnFrame` is the place to blend a visual between steps, or to play the active state's animation clip. It runs every rendered frame, stamped with the last step simulated, so it can read where the simulation is without changing it. See [Simulation and Presentation](./simulation-and-presentation.md).
:::

## 4. Change state through the graph, never from inside a callback

A state ends by changing something a condition reads, such as a flag on the context, and the next tick's transition does the rest.

```cs
public override void OnTick(CharacterContext c, in StateInfo info)
{
    if (c.Dash.Step(_speed, info.TicksInState))
        c.Dash.Finished = true;   // a condition reads this; the graph decides where to go
}
```

*Break it and* the machine throws: starting, ticking or stopping a machine from one of its own callbacks is refused, because nothing could say which state is active halfway through.

```
'Character' was started, ticked or stopped from inside one of its own callbacks.
Change state through conditions, and leave driving the machine to its owner.
```

## 5. When sibling rules pass together, creation order decides

Entry's `Always` and a sub-machine's plain exit routes are the only defaults.

When two rules out of the same state both pass, the one created first wins, and the graph shows that order nowhere. That's fine when either outcome is acceptable, such as two presses landing on the same step. When one of them must win, make the conditions exclusive. Entry's `Always` is different: it's checked last, whatever order it was drawn in. So is a sub-machine's plain exit route, Exited Via alone, which is checked after the routes that test more.

*Break it and* a transition you meant to win can lose to one that happened to be drawn earlier. The editor and development builds name both, once per pair:

```
[StateMachine] 'Character' on 'Player': 'Attacking → Combo' and 'Attacking → Moving' both passed at tick
4120. Took 'Attacking → Combo' (created first).
```

## 6. Every object `Build()` returns is `[Serializable]`, and built from options alone

The compiled asset stores runtime states and conditions with `[SerializeReference]`, so it keeps only what Unity can serialize, and `Build()` runs in the importer, where the only inputs are the node's options and its value.

*Break it and* the import fails with an error naming the state, because the compiled asset can't store an object Unity can't serialize.

```
Dashing, built by 'Dashing', isn't [Serializable], so the compiled asset can't store it. Mark the class [Serializable].
```
