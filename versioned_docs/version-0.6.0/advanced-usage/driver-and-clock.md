---
sidebar_position: 6
description: Where machines tick in the player loop, the clock they are stamped with, and running one yourself.
---

# The Driver and the Clock

`StateMachineDriver` installs itself into the player loop, so there's no component to add and no script execution order to get right. It ticks every registered machine in **one pass**, right after scripts' `FixedUpdate` and before the physics step:

* anything that writes input in `FixedUpdate` has run by the time a machine reads it;
* whatever a state sets is simulated by physics in the same step.

It calls `OnFrame` right after scripts' `Update`, once per rendered frame, stamped with the last step simulated, including frames that ran no fixed step. See [Simulation and Presentation](./simulation-and-presentation.md).

```mermaid
flowchart LR
    subgraph Fixed["FixedUpdate phase, once per fixed step"]
        direction LR
        F1["Scripts' FixedUpdate<br/>writers set input"] --> F2["Driver<br/>every machine: transition, then OnTick"] --> F3["Physics<br/>simulates what states set"]
    end
    subgraph Frame["Update phase, once per frame"]
        direction LR
        U1["Scripts' Update"] --> U2["Driver<br/>every machine: OnFrame"]
    end
    Fixed --> Frame
```

One loop over every machine replaces a `FixedUpdate` per character. The order machines tick in is unspecified, so a machine never relies on another having ticked first this step. When two machines interact, one leaves something on the other's context that waits until it's taken, the way the [sample's](../samples/ellen-state-machine.md#the-breakable-boxes) boxes take pending damage.

A machine whose state throws logs the exception and keeps going on the next step; one broken state never freezes every other character.

## The clock

Ticks come from `StateMachineDriver.Clock`, an `IStateMachineClock`:

```cs
public interface IStateMachineClock
{
    uint Tick { get; }  // the step being simulated during the fixed phase; the next one outside it
}
```

The default, `CountingClock`, counts fixed steps and advances at the end of the fixed-update phase. Point the driver at a clock your project already owns, such as a netcode tick, so state machines and everything else agree on what "this step" is:

```cs
StateMachineDriver.Clock = myNetcodeClock;
```

When [fixed-input](./fixed-input.md) is installed, its clock is used automatically.

### Entering play mode

Entering play mode forgets every registered machine, resets the clock to the default and starts the count at `0`. That holds with **Enter Play Mode Options** and domain reload disabled too, so a previous session's machines and clock can never carry over.

So set a custom clock each session, before any machine starts, for example from a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]` method, the way the fixed-input integration does.

## Running a machine yourself

`StateMachineHost` is optional. Without it, do the same yourself:

```cs
var machine = new RuntimeStateMachine<CharacterContext>(asset, context);
machine.Start(StateMachineDriver.Clock.Tick);
StateMachineDriver.Register(machine);

// ...and when the character goes away:
StateMachineDriver.Unregister(machine);
machine.Stop(StateMachineDriver.Clock.Tick);
```

The constructor fails straight away, rather than on the first tick, if the asset was built for another context type.

A registered machine starts ticking on the next step, even when it is registered during a tick. `Unregister` is safe to call from a state callback, and for a machine that isn't registered. Once the registry has grown to its working size, registering and unregistering allocate nothing.

A machine that isn't registered can be ticked by hand, from a loop the project controls, a test, or a replay:

```cs
machine.Tick(tick);   // at most one transition, then OnTick
machine.Frame(tick);  // OnFrame only; never changes state
```

### RuntimeStateMachine

| Member | |
|---|---|
| `Start(tick)` | Enters the initial state, with `OnEnter` only. Throws if the machine is already running, or if Entry has nowhere to go. |
| `Tick(tick)` | One fixed step: at most one transition, then the active state's `OnTick`. |
| `Frame(tick)` | The active state's `OnFrame`. Does nothing when not running. |
| `Stop(tick)` | Leaves the active state with `OnExit`. Does nothing when not running. |
| `IsRunning` | Whether the machine has an active state. |
| `ActiveState` | The index of the active state in the asset, or `StateInfo.None`. |
| `ActiveStateName` | The title of the active state, for debugging. |
| `EnteredTick` | The tick the active state was entered on. |
| `IsRegistered` | Whether the driver is ticking this machine. |
| `Asset`, `Context` | What it was built with. |
| `Owner` | Who runs the machine, for diagnostics, such as the character's name. The host sets it. |
| `DebugContext` | The object diagnostics point at in the console, such as the character's GameObject. The host sets it. |

### StateMachineDriver

| Member | |
|---|---|
| `Register(machine)` | Ticks a running machine every fixed step, until it is unregistered. |
| `Unregister(machine)` | Stops ticking a machine. |
| `Clock` | The clock every tick is stamped with. Settable. Defaults to a `CountingClock`. |
| `HasCustomClock` | Whether a clock other than the default is in place. |
| `Count` | How many machines are registered. |
| `IsInstalled` | Whether the driver's entries are present in the player loop. |
| `Reinstall()` | Puts the driver's entries back into the current player loop. |

## When another package replaces the player loop

The driver reads the **current** player loop when it installs itself, so it keeps other packages' systems. If another package later replaces the loop with a copy taken before the driver installed, machines stop ticking: call `StateMachineDriver.Reinstall()` once the other package has installed itself.

Its entries are identified by `StateMachineDriver.StateMachineFixedTick`, `StateMachineFrame` and `StateMachineClockAdvance`, for a project that builds its player loop by hand.
