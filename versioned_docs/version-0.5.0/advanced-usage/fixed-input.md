---
sidebar_position: 7
description: Use fixed-input intents in conditions, with one clock for both packages.
---

# With fixed-input

This package doesn't depend on [fixed-input](https://fixed-input.mygamedevtools.com), but they're made for each other. fixed-input gives a press a fixed step to be consumed in; this package gives that step a state machine to consume it.

When fixed-input is installed, an extra assembly, `MyGameDevTools.StateMachine.FixedInput`, compiles itself in and points the driver's clock at `MyFixedTick`. So `info.Tick` is the same step fixed-input stamped intents with, and nothing else is needed.

## A press condition

`Evaluate` peeks an intent, `OnTaken` consumes it:

```cs
[Serializable]
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    [SerializeField] uint _window;

    public AttackPressed(uint window) => _window = window;

    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick, _window);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick, _window);
}
```

That's [rule 2](./the-contract.md#2-evaluate-peeks-ontaken-consumes) of this package's contract, and it's what fixed-input's peek/consume split was made for. The window is fixed-input's per-read buffering window, so the same press can be frame-exact for one transition and lenient for another. Expose it as the condition's value, the way the sample does:

```cs
[Serializable, Condition("Attack Pressed")]
class AttackPressedCondition : Condition<int>, IConditionBuilder<CharacterContext>
{
    public override string Tooltip => "An attack press, usable for this many fixed steps after it was made.";

    public RuntimeCondition<CharacterContext> Build() => new AttackPressed((uint)Math.Max(0, Value));
}
```

## The input surface is the context's

A machine is a **reader** in fixed-input's terms: it acts on the input surface and reads nothing else. So the context holds the surface, and conditions read it from there:

```cs
public sealed class CharacterContext
{
    public readonly CharacterInput Input;   // the input surface

    public CharacterContext(GameObject go) => Input = go.GetComponent<CharacterInput>();
}
```

Every writer, a keyboard or a scripted agent, fills the same surface, and the graph can't tell which one is live. See fixed-input's [input surface](https://fixed-input.mygamedevtools.com/docs/advanced-usage/input-surface).

:::tip
Machines affect each other through state their graphs read, not through input. A press is player intent; a hit that one machine lands on another is a fact on the other's context, that waits until it is taken.
:::

## Why the steps line up

fixed-input's tick advances at the **end** of the fixed phase, and the driver runs in the **middle** of it, right after scripts' `FixedUpdate`. So while a machine ticks, `MyFixedTick.Current` is the step being simulated:

| Writer runs in | Stamps | Consumed by a machine in |
|---|---|---|
| `FixedUpdate` | `T`, the step it is inside | step `T`, later in the same phase |
| `Update` | `T + 1`, because step `T` has closed | step `T + 1` |

Both positions are correct without either knowing about the other, and neither needs a script execution order: the driver always runs after every script's `FixedUpdate`.

## A clock of your own

The integration installs fixed-input's clock at startup, and only when no custom clock is in place yet. A clock the project sets itself always wins, whichever runs first. But to run both packages off a netcode tick, point **fixed-input** at it, with `MyFixedTick.Source`, and this package follows, because its clock reads `MyFixedTick.Current`. See fixed-input's [tick sources](https://fixed-input.mygamedevtools.com/docs/advanced-usage/tick-sources).
