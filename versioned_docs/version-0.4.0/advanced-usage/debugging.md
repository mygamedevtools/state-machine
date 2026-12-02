---
sidebar_position: 9
description: Watch a running machine in its graph, and read its values in the inspector.
---

# Debugging in Play Mode

## Live highlighting

In play mode, select a GameObject with a `StateMachineHost` and double-click the graph in its **State Machine** field.

| | Looks like |
|---|---|
| **The active state** | Outlined in amber. Its gray strip becomes a progress bar: the progress the state reports through [`Progress`](./built-in-nodes.md#when-done), or else its shortest exit on time alone, such as `Ticks In State ≥ 20`. |
| **A held state** | One with neither, which stays until something happens, shows amber stripes scrolling along its strip instead. |
| **The transition just taken** | Bold amber with a pulse running along it, for half a second after the state is entered. |
| **What was just left** | The state and the transition taken into it turn tomato and fade out over a second. |
| **Every other transition** | Steps back, dimmed, Any State's included. |

![Ellen's graph in play mode: Combo 2 is active, outlined in amber, with the transition from Combo 1 in amber. Combo 1 and the transition into it fade out in tomato.](/img/editor/ellen-graph-live.png)

It follows one machine at a time, the one on the selected GameObject, so a thousand running machines cost nothing here. It only reads the runner, and does nothing while the window is closed.

### Sub-machines

In a [sub-machine](./sub-machines.md), a transition that went through Entry or Exit nodes lights up every one of them, on whichever canvas they're drawn.

While the window shows a canvas the active state isn't on, such as the root while the character is inside Climb, the box of the sub-machine it's in gets the amber outline instead, with the scrolling stripes, since a sub-machine has no length of its own. A line in place of the box's subtitle names where inside the character is, such as `▸ Hang`. Moving between states inside keeps the box marked; leaving it fades the box out in tomato, as for a state.

### Following the active state

When a state becomes active out of view, the canvas pans to center it, at the same zoom, like the Animator window. It only moves when the active state changes, so you can pan around freely while a state is held, and a pan you start yourself wins.

Live highlighting and the follow are both toggled from the graph's canvas menu: right-click an empty spot of the canvas and choose **Turn Off Live Highlighting** or **Stop Following the Active State**, and the same entries turn them back on. The settings are kept in the Editor's preferences, so they survive restarts.

## The Info section

The Blackboard in the graph window only shows each variable's default; Graph Toolkit has no way to show a running machine's values. Those are on the host instead.

In play mode, every `StateMachineHost` inspector has an **Info** section, the way a Rigidbody's shows its velocity:

| Field | |
|---|---|
| **State** | The active state, with the sub-machines it's in, such as `Climb › Hang`. |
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
