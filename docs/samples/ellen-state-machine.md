---
sidebar_position: 1
description: Learn with the Ellen State Machine sample.
---

# Ellen State Machine

This sample is the 3D Game Kit's Ellen, rebuilt around a graph: locomotion, a jump, a four-hit combo with Ticks In State windows, hits and death through Any State, and respawn. Breakable boxes run a second graph type beside her, so one scene shows two machines with different contexts.

Everything that moves Ellen happens in `OnTick`, from her input surface, in fixed steps. The keyboard writer only writes intents, and her Animator controller keeps its own states and transitions, driven by parameters her states set.

## Installation

Import the sample through the **Package Manager**.

1. Open `Window/Package Manager`.
2. Select `My State Machine` from the `In Project` list.
3. In the right panel, select the **Samples** tab.
4. Click on the `Import` button on the `Ellen State Machine` item.

The sample assets will be installed to `Samples/My State Machine/<version>/Ellen State Machine`.

The sample needs [fixed-input](https://fixed-input.mygamedevtools.com) and the **Input System**: its scripts compile only when fixed-input is installed. See [Compatibility](../getting-started/compatibility.md#samples).

## Scriptable Render Pipeline Compatibility

The materials use the built-in Standard shader, so they render in the built-in pipeline as they are. When importing the sample into a project with an active **Scriptable Render Pipeline**, a dialog will appear asking if you want to automatically upgrade the sample materials.
It can upgrade them for either **URP** or **HDRP**.

## Playing the Sample

Open `Scenes/EllenStateMachine` and enter play mode.

| Key | Action |
|---|---|
| <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> or arrows | Move |
| <kbd>Space</kbd> | Jump |
| <kbd>J</kbd> or left click | Attack. Press again in the window for the next hit. |
| <kbd>H</kbd> | Take a hit |

Select Ellen and double-click the graph in the **State Machine** component to watch the graph follow her: the active state is outlined in amber with its progress on its strip, the transition she just took pulses in amber, and where she just was fades out in tomato. See [Debugging in Play Mode](../advanced-usage/debugging.md).

Hit a box three times to break it; it grows back five seconds later.

The readout in the corner shows the active state, how long it has run, Ellen's health and the controls. It's a UI Toolkit screen built with the My Gamedev Tools UI kit, which ships inside the sample, in `Scripts/Runtime/MyGamedevToolsUI`; games never depend on it.

## Ellen's graph

Ellen's graph shows most of the package in one place. It's drawn here in three parts, which all meet at **Locomotion**; in the editor it's one graph.

### Moving and jumping

**Entry** starts her in **Locomotion**, with an **Always** transition. **Airborne → Locomotion** waits for the `IsGrounded` Blackboard variable, so she can act the moment she lands. The landing itself is her Animator controller's to show: see [Her Animator](#her-animator).

```mermaid
flowchart LR
    E([Entry]) -->|Always| L[Locomotion]
    L -->|Jump Pressed| A[Airborne]
    A -->|IsGrounded| L
```

### The combo

**Combo 1** to **Combo 4** are one runtime state, `MeleeAttack`, used four times with different options: a combo step, a lunge, a hit window and a damage. Each chain is *Attack Pressed* AND *Ticks In State ≥ open* AND *Ticks In State < exit*, and each exit is *Ticks In State ≥ exit*: the 3D Game Kit Animator's state-time windows and exit times, in fixed steps.

```mermaid
flowchart TD
    L[Locomotion] -->|Attack Pressed| C1[Combo 1]
    C1 -->|"Attack Pressed<br/>AND window"| C2[Combo 2]
    C2 -->|"Attack Pressed<br/>AND window"| C3[Combo 3]
    C3 -->|"Attack Pressed<br/>AND window"| C4[Combo 4]
    C1 & C2 & C3 & C4 -->|"Ticks In State ≥ exit"| L
```

### Hits and death

**Any State → Death** when `Health ≤ 0`, and a second **Any State (Re-entry)** → **Hurt** on *Was Hit* AND `Health > 0`, with Can Transition To Self on, so every hit restarts the stagger. Death leads back to **Locomotion** through **Respawn**, after a number of ticks.

**Hurt** leaves after 22 ticks, or as soon as `HasMoveInput` is true once the 10-tick knockback is over: two rules on one transition, so moving cuts the rest of the stagger short.

```mermaid
flowchart LR
    AS([Any State]) -->|"Health ≤ 0"| D[Death]
    D -->|Ticks In State| R[Respawn]
    R -->|Ticks In State| L[Locomotion]
    AR(["Any State (Re-entry)"]) -->|"Was Hit AND<br/>Health > 0"| H[Hurt]
    H -->|"Ticks In State ≥ 22<br/>or HasMoveInput AND Ticks In State ≥ 10"| L
```

### The input surface

Ellen's states and conditions read input from `EllenInput`, a fixed-input surface, and nothing else:

```cs
public sealed class EllenInput : MonoBehaviour
{
    public Vector2 Move;                                 // a direction, not a movement
    [FixedInputWindow(8)] public FixedInputEvent Attack;
    [FixedInputWindow(6)] public FixedInputEvent Jump;
    public FixedInputEvent Hit;                          // written by whatever hurts her
}
```

*Attack Pressed*, *Jump Pressed* and *Was Hit* are `Condition<int>` nodes whose value is the buffering window: each peeks its intent in `Evaluate` and consumes it in `OnTaken`. A keyboard writer fills the surface in this sample, but a scripted agent, a replay or a network message could, and the graph would read it the same way. See [With fixed-input](../advanced-usage/fixed-input.md).

### Context values

The plain reads are context values, not condition classes:

```cs
[Serializable]
public sealed class EllenValues : ContextValues<EllenContext>
{
    protected override void Define(Builder b)
    {
        b.Bool("IsGrounded", c => c.Body.IsGrounded);
        b.Bool("HasMoveInput", c => c.Input.Move.sqrMagnitude > 0.01f);
        b.Int("Health", c => c.Body.Health);
    }
}
```

### Simulation and presentation

`OnTick` simulates and `OnFrame` presents. `OnFrame` blends the visual between steps and feeds the Animator its continuous parameters. The clips' root motion is flattened, and each attack's lunge is simulated instead, so a player and a replay travel the same distance.

### Her Animator

Ellen's Animator controller is an ordinary one, with its own states and transitions, as any character's would be. Her states drive it through parameters, and nothing reads it back:

* **On enter and exit:** Airborne sets `Grounded`, each combo hit sets `ComboStep`, Hurt sets `Hurt` and fires a `Hit` trigger it resets on exit, and Death sets `Dead`.
* **Every frame:** `Speed` from the move input, and `VerticalSpeed` from the body.

The controller lands on its own: Airborne → Landing on `Grounded`, then Landing settles into Locomotion, or gives way at once when she moves, jumps or attacks. It follows `ComboStep` through the combo, and every transition's interruption source is Next State, so the Animator never falls behind the graph. See [Driving an Animator](../advanced-usage/driving-an-animator.md).

## The breakable boxes

The boxes run a second graph type, `BoxGraph`, for a `BoxContext`. Every box shares the compiled `Box` graph, each with its own runner:

```mermaid
flowchart TD
    E([Entry]) -->|Always| I[Intact]
    I -->|"PendingDamage > 0"| S[Struck]
    S -->|"Ticks In State ≥ 6"| I
    AS([Any State]) -->|"Health ≤ 0"| B[Broken]
    B -->|"Ticks In State ≥ 250"| R[Respawning]
    R -->|"Ticks In State ≥ 25"| I
```

Each combo node has a hit window, a reach and a damage. During the window, Ellen's `MeleeAttack` finds boxes in front of her and adds to each one's pending damage, once per swing. That's all she does: the box's graph reads `PendingDamage` as a Blackboard variable, and **Struck** takes it.

Pending damage waits until the box takes it, so the order machines tick in doesn't matter, and a hit that lands while the box is still shaking counts once it's back to Intact. That's how machines affect each other: through state the other's graph reads, never by driving it.

### Two graph types in one assembly

Ellen's and the boxes' graph types share an assembly, so both turn off auto-inclusion and name their graph on each node. Otherwise each graph's Add menu would offer the other's states:

```cs
[Serializable]
[StateMachine(Extension, StateMachineOptions.DisableAutoInclusionOfStatesFromStateMachineAssembly)]
public sealed class EllenGraph : StateMachineGraph<EllenContext>
{
    public const string Extension = "ellenfsm";
    // ...
}

[Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Melee Attack", StateMachineStyle.PlainState)]
public sealed class MeleeAttackNode : State, IStateBuilder<EllenContext> { /* ... */ }
```

## License

The sample's art comes from Unity's 3D Game Kit under the Unity Companion License, not MIT; see `Samples/EllenStateMachine/3D Game Kit License.md` in the package.
