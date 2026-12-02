---
sidebar_position: 3.5
description: Keep your Animator controller's states and transitions, and drive it through parameters.
---

# Driving an Animator

The graph decides what a character is doing; its **Animator controller** decides how that looks, with the states, transitions and blend trees it already has. You don't rebuild a controller around the graph, and nothing plays Animator states by name.

States tell the Animator through **parameters**, and nothing reads the Animator back, so the simulation never depends on it.

| Where | What | Example |
|---|---|---|
| `OnEnter` and `OnExit` | What the graph decided: parameters that mirror the state, set when it's entered and cleared when it's left. | A `Grounded` bool, a `ComboStep` int. |
| `OnFrame` | Continuous values for blend trees, every frame. | A `Speed` from the move input, a `VerticalSpeed` from the body. |

```cs
public sealed class Airborne : RuntimeState<CharacterContext>
{
    public override void OnEnter(CharacterContext c, in StateInfo info) => c.Animator.SetBool(Grounded, false);
    public override void OnExit(CharacterContext c, in StateInfo info) => c.Animator.SetBool(Grounded, true);
}

public sealed class Locomotion : RuntimeState<CharacterContext>
{
    public override void OnFrame(CharacterContext c, in StateInfo info) =>
        c.Animator.SetFloat(Speed, c.Input.Move.magnitude * RunSpeed, 0.08f, Time.deltaTime);
}
```

`OnEnter` and `OnExit` run in the fixed step, and the Animator picks the values up on its next update, which is all presentation needs. Setting a parameter changes nothing a condition reads, so it doesn't break [the contract](./the-contract.md): the simulation stays in `OnTick`, and `OnFrame` stays presentation only.

## Keeping the two in step

### Prefer mirrored bools and ints to triggers

Several ticks can run between two Animator updates, so a state can be entered and left before the Animator looks. A bool set and cleared in between is simply never seen, which is fine. A trigger stays set, and fires after its state is gone.

When a trigger is the right tool, such as restarting a hit reaction on every new hit, set it in `OnEnter` and reset it in `OnExit`:

```cs
public override void OnEnter(CharacterContext c, in StateInfo info)
{
    c.Animator.SetBool(Hurt, true);    // mirrors the state
    c.Animator.SetTrigger(Hit);        // restarts the reaction, re-entries included
}

public override void OnExit(CharacterContext c, in StateInfo info)
{
    c.Animator.SetBool(Hurt, false);
    c.Animator.ResetTrigger(Hit);      // one the Animator hasn't consumed can't replay after she's recovered
}
```

### The Animator must allow what the graph allows, when it allows it

If the graph lets a character attack the tick it lands, from a press buffered in the air, the controller's landing state needs a transition to the attack.

And the graph never waits for a blend to finish. Set your transitions' **Interruption Source** to **Next State**, so the destination's own transitions can cut a blend short. Otherwise the Animator finishes the blend first, by which time the graph may be two states further on, somewhere the Animator has no transition to, and an attack plays out on an idle pose.

### Gameplay timing stays in the graph

Combo windows, hit windows and exits are [Ticks In State](./built-in-nodes.md#ticks-in-state) and [When Done](./built-in-nodes.md#when-done). An Animator exit time only shapes the visuals, such as a landing settling into idle. It never ends a state.

### Read what the simulation read

`OnFrame` reads the same intent `OnTick` used, from the context, rather than the device, so the visual follows the tick's input.

Input-driven values are intent, not motion: pushing against a wall shows running in place, which most games accept. Use the body's measured velocity where you want motion, such as a vertical speed for falling and landing. And give a parameter only to the states that read it: an attack that roots the character ignores a high `Speed`, as long as only the locomotion blend tree reads it.

## In the sample

[Ellen's](../samples/ellen-state-machine.md#her-animator) states work this way:

| Parameter | Type | Set by |
|---|---|---|
| `Grounded` | Bool | Airborne: false on enter, true on exit. |
| `ComboStep` | Int | Each combo hit: its step on enter, 0 on exit. A chained hit leaves and enters on the same tick, so the Animator only sees the next step. |
| `Hurt` | Bool | Hurt: true on enter, false on exit. |
| `Hit` | Trigger | Hurt: set on enter, reset on exit. |
| `Dead` | Bool | Death: true on enter, false on exit. |
| `Speed` | Float | Locomotion's `OnFrame`, from the move input. 0 in every other state. |
| `VerticalSpeed` | Float | Every state's `OnFrame`, from the body's measured velocity. |

Her controller lands on its own, with a landing that plays out standing still and gives way when she moves, jumps or attacks. It follows `ComboStep` through the combo, and every transition can be interrupted by its destination's.
