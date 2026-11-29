---
sidebar_position: 9
description: Watch a running machine in its graph, and read its values in the inspector.
---

# Debugging in Play Mode

## Live highlighting

In play mode, select a GameObject with a `StateMachineHost` and double-click the graph in its **State Machine** field.

* The active state's accent animates.
* The transition it took last is drawn in green.

![Ellen's graph in play mode: Combo 2 is active, and the transition from Combo 1 to Combo 2 is drawn in green.](/img/editor/ellen-graph-live.png)

It follows one machine at a time, the one on the selected GameObject, so a thousand running machines cost nothing here. It only reads the runner, and does nothing while the window is closed.

Turn it off and on from the graph's canvas menu: right-click an empty spot of the canvas and choose **Turn Off Live Highlighting** or **Turn On Live Highlighting**. The setting is kept in the Editor's preferences, so it survives restarts.

## The Info section

The Blackboard in the graph window only shows each variable's default; Graph Toolkit has no way to show a running machine's values. Those are on the host instead.

In play mode, every `StateMachineHost` inspector has an **Info** section, the way a Rigidbody's shows its velocity:

| Field | |
|---|---|
| **State** | The active state. |
| **Ticks In State** | How many fixed steps it has run, as Ticks In State sees it. |
| One field per [context value](./context-values.md) | The value as the graph's conditions see it right now, enums by name. |

It refreshes ten times a second and only reads. A getter that throws shows the error in its field's tooltip instead of breaking the inspector. A host with its own custom editor replaces it.

## Naming the machine

Diagnostics name the machine by its asset and its owner:

```
[StateMachine] 'Character' on 'Player': ...
```

`StateMachineHost` sets `Owner` to the GameObject's name and `DebugContext` to the GameObject, so clicking the message in the console selects it. A machine you [run yourself](./driver-and-clock.md#running-a-machine-yourself) can set both:

```cs
var machine = new RuntimeStateMachine<CharacterContext>(asset, context)
{
    Owner = name,
    DebugContext = gameObject,
};
```
