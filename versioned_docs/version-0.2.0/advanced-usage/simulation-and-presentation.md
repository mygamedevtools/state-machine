---
sidebar_position: 3
description: OnTick simulates once per fixed step; OnFrame presents once per rendered frame.
---

# Simulation and Presentation

A state has two places to do work, and they run at different rates:

| Callback | Runs | For |
|---|---|---|
| `OnTick` | Once per **fixed step**, right after scripts' `FixedUpdate` and before physics | Simulation: movement, timers, hits, anything a transition reads |
| `OnFrame` | Once per **rendered frame**, right after scripts' `Update` | Presentation: animation, visual smoothing, effects, UI |

Both belong to the active state, and both are called by the same driver from the player loop, so there is still no component per machine and no script execution order to get right. See [The Driver and the Clock](./driver-and-clock.md).

Transitions only happen in the fixed step. `OnFrame` never changes state, it shows the state the simulation is in.

## Why two rates

The simulation runs at a fixed rate, 50 Hz by default, so it behaves the same at any frame rate: a dash covers the same distance, and a combo window opens on the same step, at 30 and at 144 frames per second. That's [rule 3](./the-contract.md#3-simulate-in-ontick-measured-in-ticks) of the contract.

The screen doesn't run at that rate. At 144 frames per second there are about three frames per fixed step, and at 30 there are frames with two steps in them. A character drawn only where the last step left it moves in visible jumps. `OnFrame` runs every frame, so it is where the visual catches up with the simulation smoothly.

```mermaid
flowchart LR
    subgraph Frame["One rendered frame"]
        direction LR
        F["Fixed steps<br/>(zero, one or several)<br/>transition, then OnTick"] --> U["Scripts' Update"] --> P["OnFrame<br/>once"]
    end
```

A frame with no fixed step in it, which is common at high frame rates, still gets its `OnFrame`.

## What OnFrame receives

`OnFrame` gets the same `StateInfo` as every other callback, stamped with the **last step simulated**:

* `info.Tick` is the last fixed step that ran, so a presenter can tell when a new step has landed.
* `info.EnteredTick` and `info.TicksInState` say how long the active state has been running, in steps, so an effect can follow the state's own timeline.

It's called only while the machine is running, and for the active state only.

## What belongs in OnFrame

* **Playing the state's animation.** The sample's states all share one `OnFrame` that plays their Animator state, and restart it when the state is re-entered.
* **Smoothing the visual between steps.** The simulated body moves once per step; a visual child is drawn between the last two positions.
* **Effects that follow the state.** The sample's boxes shake while **Struck** and scatter debris while **Broken**, driven by `info.TicksInState`.
* **UI** that shows the state, a cooldown or a charge.

What doesn't: anything a condition reads, anything physics needs, anything that has to come out the same in a replay. Moving the simulated body, counting down a timer or landing a hit in `OnFrame` makes them depend on the frame rate.

`OnFrame` can't drive the machine either: starting, ticking or stopping it from inside `OnFrame` throws, the same as from any other callback ([rule 4](./the-contract.md#4-change-state-through-the-graph-never-from-inside-a-callback)).

## An example

From the sample, simplified. Every Ellen state plays its Animator state in `OnFrame`:

```cs
[Serializable]
public abstract class EllenState : RuntimeState<EllenContext>
{
    [SerializeField] string _animatorState;

    protected EllenState(string animatorState) => _animatorState = animatorState;

    public override void OnFrame(EllenContext c, in StateInfo info) => c.Presenter.Present(_animatorState, info);
}
```

The presenter lives on the context, because it remembers things per character: the last two positions, and the clip it is showing. It blends the visual between the body's last two steps:

```cs
public void Present(string animatorState, in StateInfo info)
{
    if (info.Tick != _lastTick)                 // a new step has landed
    {
        _from = _to;
        _to = _body.position;
        _stepStartedAt = Time.time;
        _lastTick = info.Tick;
    }

    float alpha = Mathf.Clamp01((Time.time - _stepStartedAt) / Time.fixedDeltaTime);
    _visual.position = Vector3.Lerp(_from, _to, alpha);

    // A new entry, including re-entering the same state, restarts its clip.
    if (animatorState != _shownState || info.EnteredTick != _shownEnteredTick)
    {
        _animator.CrossFadeInFixedTime(animatorState, 0.08f);
        _shownState = animatorState;
        _shownEnteredTick = info.EnteredTick;
    }
}
```

`OnTick` moves the body; `OnFrame` only reads it. The visual is drawn up to one step behind the simulation, which is the price of smooth motion from a fixed-rate body, and the clips carry no root motion, so the Animator never moves the body either.

:::tip
Per-character presentation state, like the last positions or the clip being shown, goes on the context, the same as simulation state. Runtime states are shared by every character running the graph ([rule 1](./the-contract.md#1-runtime-states-and-conditions-hold-configuration-only)).
:::

## When time stops

With `Time.timeScale` at `0`, no fixed steps run, so no machine ticks or changes state. `OnFrame` keeps running every frame, so a paused character is still drawn, and a machine that drives a pause menu can still present it, using unscaled time.
