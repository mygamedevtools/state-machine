# State Machine

State machines authored in Unity's Graph Toolkit state machine editor, and run by a small, allocation-free
runtime that ticks once per fixed step.

```csharp
// Runtime: what a state does, and what a condition tests.
public sealed class Dashing : RuntimeState<CharacterContext>
{
    public override void OnTick(CharacterContext c, in StateInfo info) => c.Dash.Step(info.TicksInState);

    // Optional: how far through the dash it is, so a "When Done" transition can leave when it ends.
    public override float? Progress(CharacterContext c, in StateInfo info) => info.TicksInState / (float)c.Dash.DurationTicks;
}

public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
}
```

You draw the states and transitions in a graph. The importer compiles the graph into a
`StateMachineAsset`, and every object that uses it runs through it on its own: one shared asset, one
small runner per object, one loop for all of them.

Graph Toolkit owns authoring. This package adds only what the toolkit leaves out: a runtime, an importer,
`Entry` and `Any State`, the `Always` and `When Done` conditions, and the rules for which transition fires.

## Setting up a machine

A machine is built from five small pieces. Runtime classes go in a runtime assembly; everything that touches
Graph Toolkit goes in an editor assembly.

**1. A context**, the game's own class for everything a state needs to know about one object, such as a character. The package
never looks inside it.

```csharp
public sealed class CharacterContext
{
    public readonly CharacterInput Input;
    public readonly CombatController Combat;
    public readonly DashBehavior Dash;

    public CharacterContext(GameObject go)
    {
        Input  = go.GetComponent<CharacterInput>();   // fetched once, never per tick
        Combat = go.GetComponent<CombatController>();
        Dash   = go.GetComponent<DashBehavior>();
    }
}
```

**2. Runtime states and conditions**, as in the example above. Mark each one `[Serializable]`: the compiled
asset stores them by reference.

**3. Authoring classes**, the Graph Toolkit states and conditions designers see. Each is written the toolkit's
way and builds its runtime counterpart:

```csharp
[Serializable, State("Combat")]
class DashingState : State, IStateBuilder<CharacterContext>
{
    const string Speed = "Speed";

    protected override void OnDefineOptions(IOptionDefinitionContext context) =>
        context.AddOption<float>(Speed).WithDefaultValue(8f).WithTooltip("Units per second").Build();

    public RuntimeState<CharacterContext> Build() => new Dashing(this.Option<float>(Speed));
}

[Serializable, Condition("Attack Pressed")]
class AttackPressedCondition : Condition, IConditionBuilder<CharacterContext>
{
    public RuntimeCondition<CharacterContext> Build() => new AttackPressed();
}
```

Graph Toolkit draws its own icon on a state that doesn't name one. For the package's plain card, with no icon,
pass `StateMachineStyle.PlainState` as the `[State]` attribute's stylesheet: `State("Combat", null, "Dashing",
StateMachineStyle.PlainState)`.

`Build()` runs when the graph is imported, so it can read the state's options. A `Condition<T>` passes its
`Value`, and its `Comparison` if it shows the dropdown, to the object it builds.

**4. A graph type and its importer**, one line each:

```csharp
[Serializable, StateMachine("charfsm")]
class CharacterFsm : StateMachineGraph<CharacterContext>
{
    [MenuItem("Assets/Create/Character State Machine")]
    static void Create() => PromptInProjectBrowserToCreateNewAsset<CharacterFsm>();
}

[ScriptedImporter(1, "charfsm")]
class CharacterFsmImporter : StateMachineImporter<CharacterFsm> { }
```

The importer has to be your own class because Unity fixes an importer's file extension when it compiles.

`PromptInProjectBrowserToCreateNewAsset` is the graph base class's version of Graph Toolkit's method of the same
name: it names the new graph in the selected Project folder, and creates it with an **Entry** and an **Any State**
already placed. `StateMachineGraph.CreateAsset<CharacterFsm>(path)` does the same from code.

**5. Something to run it.** `StateMachineHost<TContext>` is the optional component for that:

```csharp
public sealed class CharacterStateMachine : StateMachineHost<CharacterContext>
{
    protected override CharacterContext CreateContext() => new CharacterContext(gameObject);
}
```

Add it to the GameObject, assign the graph, and press play. While enabled, it starts the machine and registers
it with the driver. When disabled, it unregisters the machine and calls the active state's `OnExit`, so a pooled
object comes back clean.

Without the component, do the same yourself:

```csharp
var machine = new RuntimeStateMachine<CharacterContext>(asset, context);
machine.Start(StateMachineDriver.Clock.Tick);
StateMachineDriver.Register(machine);
```

In the graph, give **Entry** a transition whose only condition is **Always**: that's where the machine starts.

## The contract

Six rules. Each one is short, and each one is load-bearing.

**1. Runtime states and conditions hold configuration only. Per-object data lives in the context.**

One instance of each is built per node in the graph and shared by every object that runs it.

*Break it and* one character's dash progress shows up on every character running the same graph.

**2. `Evaluate` peeks. `OnTaken` consumes.**

`Evaluate` must change nothing. `OnTaken` runs only on the conditions that were true in the rule that fired,
which is the one place to consume input.

*Break it and* consider two transitions out of `Attacking`: attack plus a timing window, then attack alone.
Outside the window, a condition that consumed while merely testing would eat the press whenever its own second
clause failed, and the second transition would never see it. Overlap diagnostics also re-evaluate conditions,
so a consuming `Evaluate` would use up input for a rule that never fired.

**3. Simulate in `OnTick`, measured in ticks. `OnFrame` is presentation only.**

Durations come from `info.TicksInState`, not from `Time.deltaTime`.

*Break it and* behaviour depends on the frame rate. A dash that advances in `OnFrame` covers a different
distance at 30 and at 144 frames per second, and the transition that ends it fires on a different step.

**4. Change state through the graph, never from inside a callback.**

A state ends by changing something a condition reads, such as a flag on the context, and the next tick's
transition does the rest.

*Break it and* the machine throws: starting, ticking or stopping a machine from one of its own callbacks is
refused, because nothing could say which state is active halfway through.

**5. When sibling rules pass together, creation order decides. Entry's `Always` is the only default.**

When two rules out of the same state both pass, the one created first wins, and the graph shows that order
nowhere. That's fine when either outcome is acceptable, such as two presses landing on the same step. When one of
them must win, make the conditions exclusive. Entry's `Always` is different: it's checked last, whatever order it
was drawn in.

*Break it and* a transition you meant to win can lose to one that happened to be drawn earlier. The editor and
development builds name both, once per pair:

```
[StateMachine] 'Character' on 'Player': 'Attacking → Combo' and 'Attacking → Moving' both passed at tick
4120. Took 'Attacking → Combo' (created first).
```

**6. Every object `Build()` returns is `[Serializable]`, and built from options alone.**

*Break it and* the import fails with an error naming the state, because the compiled asset can't store an
object Unity can't serialize.

## One tick

Each fixed step, for each machine:

1. **At most one transition.** The runner checks, from the most general to the most specific:
   - every **Any State** transition on the root canvas;
   - for each [sub-machine](#sub-machines) around the active state, outermost first: the transitions drawn from
     its box, then its own Any State;
   - the active state's own transitions, in the order they were created.

   The first rule that passes fires: its true conditions get `OnTaken`, the old state gets `OnExit`, the new
   state gets `OnEnter`.
2. **`OnTick`** for the hooks of the sub-machines around the active state, outermost first, then for the active
   state.

A state always gets one `OnTick` before it can be left, so no state is ever entered and exited without
running. That includes the initial state: the first tick after `Start` only runs it.

Transitions come first because reacting is what a player feels. A press or a hit is acted on in the step it
arrives, and death interrupts before the old state acts again. The price is that a state ending itself from its
own `OnTick` takes effect one tick later, 20 ms at 50 Hz.

## Entry, Any State and the built-in conditions

**Entry** picks the initial state. Its transitions are checked once, when the machine starts, the same way as
any other state's. So `Entry → Dying: Is Dead` before `Entry → Moving: Always` works as you'd expect. A graph
has exactly one Entry, and so does each [sub-machine](#sub-machines); each needs exactly one Always transition.

**Any State** transitions can fire from whichever state is active, and are checked before that state's own. By
default they never re-enter the state that is already active, so a death transition doesn't restart death every
tick. Turn on **Can Transition To Self** on an Any State node to let its transitions restart their target, for
example so a new hit restarts a stagger. A graph can have several Any State nodes, each with its own setting.

**Always** is Entry's fallback: the state the machine starts in when none of Entry's other rules passes. It must
be the only condition in its rule, and only Entry can have it. On any other state it would be taken on the first
tick no other rule passes, so the state would never last; to leave a state when it finishes, use When Done.

**When Done** passes once the active state has finished what it does. The state decides: its runtime class
overrides `Progress` when it knows its length, such as an attack that lasts thirty ticks, or `IsDone` when it
finishes on something else, such as a dash that has covered its distance. Both must only read, like a condition's
`Evaluate`, and get the context, so a length can differ per character:

```csharp
public override float? Progress(CharacterContext c, in StateInfo info) => info.TicksInState / (float)c.Combat.AttackTicks;
public override bool IsDone(CharacterContext c, in StateInfo info) => c.Dash.Covered >= c.Dash.Distance;
```

`IsDone` defaults to `Progress` reaching 1, so a state that overrides neither never finishes, and the importer
warns about a When Done rule that waits for one. When Done combines with other conditions like any other: `When
Done` AND `Grounded` waits for both. On an Any State transition it asks the active state, so `Any State → Idle:
When Done` sends every state that finishes to Idle. Entry can't use it: no state has run yet when Entry's rules
are checked.

**Ticks In State** compares how many fixed steps the active state has run with a number, counting from zero on
the step it was entered. It's the tick-based counterpart of an Animator's exit time: `Ticks In State ≥ 20` ends a
state after twenty steps, and `Attack Pressed` AND `Ticks In State ≥ 8` AND `Ticks In State < 30` makes a combo
window. On an Any State transition, it reads the active state's ticks. Like Always, it's offered to every graph.

**Ticks In State vs Variable** compares the same count with an int Blackboard variable instead of a number, read
from the context on every evaluation, so a duration can differ per character: with `EvadeTicks` bound to
`c => c.Evade.DurationTicks`, a transition reading `Ticks In State ≥ EvadeTicks` ends each character's evade after
its own duration. It points at the variable itself, the way Graph Toolkit's variable conditions do, so renaming the
variable keeps it attached. Add it from the Add Condition menu, which lists the graph's int variables under **Ticks
In State vs**, and change the variable from the dropdown in its row. Validation marks a deleted variable, one that's
no longer an int, and one your context values don't declare (see [Context values](#context-values)).

**An empty rule never fires.** Graph Toolkit already warns about a transition with no conditions, and the
runtime agrees: an unfinished rule is not "always".

## Sub-machines

A sub-machine is a box on the canvas with a state machine inside it: Graph Toolkit's subgraph state. Use one when
several states share transitions or setup, such as a climb with its grab, hang and climb-over: what applies to
the whole climb is drawn once, on the box, and the climb's wind-down lives in one place.

Turn sub-machines on in the graph's declaration, then use the canvas menu's **Create Local Subgraph**, or select
states and press Ctrl/Cmd+Shift+L:

```csharp
[Serializable, StateMachine("charfsm", StateMachineOptions.SupportsSubgraphs)]
class CharacterFsm : StateMachineGraph<CharacterContext> { }
```

Converting from a selection keeps the transitions that crossed its edge, but attaches them to the box, which
changes what they mean. Check each one: an incoming transition now enters through the sub-machine's Entry, and an
outgoing one now fires from every state inside (see below). It also changes priority: a moved state's transitions
are sorted by target, the incoming ones go to the end of their caller's list, in an order of their own, and a
second transition between the same two moved states is dropped. From code, `MoveIntoSubMachine` does the
conversion and keeps what each transition meant (see [Authoring from code](#authoring-from-code)).

Inside a sub-machine:

- **Entry** (required) picks where it starts, the same way the root Entry does, with an Always fallback. Its
  rules choose where a caller lands. **Entered From** routes by the state the transition left, with no game code:
  `Entry → Descend: Entered From "Ledge"` with `Entry → Grab: Always` starts a climb entered from Ledge in Descend,
  and in Grab from anywhere else. Add it from the Add Condition menu, which lists the states outside the
  sub-machine under **Entered From**. It names the state left even through nested Entries. **Entered Via** routes
  by the transition into the box instead, the incoming counterpart of Exited Via: when Grab has two transitions into
  Ledge, `Entry → Climb Over: Entered Via "Grab → Ledge #1"` sends the first one to Climb Over while the second
  lands wherever Always leads. It can also name a transition from Any State, from the canvas's Entry or from
  another box, which Entered From can't. Add it from the Add Condition menu, which lists the transitions into the
  box under **Entered Via**. It follows the transition by ID, so redrawing that transition detaches it, and the
  import reports it. Entry's rules can also read a context value, or, in your own conditions, `info.Previous`,
  the state being left.
- **Any State** (optional) applies only to the states inside this sub-machine.
- **Exit** leaves the sub-machine. Rename Exit nodes to tell them apart, such as **Top** and **Drop**. Exits are
  red, with an arrow leaving a bracket; the box itself is teal on its parent's canvas.

On the parent canvas, transitions drawn from the box mean:

- **A conditional rule fires from any state inside the sub-machine.** It's an Any State scoped to the box, drawn
  where its target is visible: `Ground → Drown: Deep Water` applies whether the character is walking, approaching
  a ledge or waiting at an edge.
- **A rule with Exited Via** routes an exit: it's taken when the sub-machine reaches that Exit, and is never
  checked otherwise. Add it from the Add Condition menu, which lists the box's exits under **Exited Via**, and change
  the exit from the dropdown in its row. It follows the Exit by ID, so renaming the Exit keeps its routes attached. Every exit needs one whose only condition is Exited Via, such as
  `Climb → Ground: Exited Via "Top"` and `Climb → Drop: Exited Via "Drop"`: where that exit leads. A route that
  tests more, such as `Exited Via "Drop"` AND `Over Water`, is checked first, wherever it was drawn, and the plain
  one is the default.
- **When Done can't be used on a box.** A box's rules fire from whichever state is active inside, so When Done
  would fire as soon as that one finished, Grab before the climb even reached Hang. A sub-machine is finished when
  its states lead to an Exit.

A transition into a box continues through its Entry, and a transition into an Exit continues through the box's
routes, in the same tick: the whole chain is one transition, ending in a state, and its conditions all get
`OnTaken` once it's resolved. Sub-machines nest, and a box's transition can lead to an Exit on its own canvas, so
`Ledge → Drop` inside Climb can leave Ledge and Climb in one go.

**Hooks.** Code that belongs to the whole sub-machine goes on a custom Entry. Derive from `Entry` and implement
`IStateBuilder`; the runtime state it builds gets `OnEnter` when a transition crosses into the sub-machine,
`OnTick` and `OnFrame` while any state inside it is active, and `OnExit` when a transition leaves it:

```csharp
[Serializable, State("Climb", StateMachineStyle.EntryIcon, "Climb Entry")]
public sealed class ClimbEntry : Entry, IStateBuilder<CharacterContext>
{
    public RuntimeState<CharacterContext> Build() => new ClimbHooks();
}

[Serializable]
public sealed class ClimbHooks : RuntimeState<CharacterContext>
{
    public override void OnExit(CharacterContext c, in StateInfo info) => c.Climb.End(); // however the climb is left
}
```

Leaving, the state's `OnExit` runs first, then the hooks of each sub-machine being left, innermost first. Entering,
the hooks of each sub-machine being entered run outermost first, then the state's `OnEnter`. Moving between states
inside a sub-machine runs no hooks. In hooks, `info.Previous` and `info.Next` are the states at either end of the
transition, and `info.TicksInState` counts time in the sub-machine. A custom Entry on the root canvas gives the
whole machine hooks, from `Start` to `Stop`. Give a custom Entry its own `[State]` attribute, as above, so the Add
menu lists it by its own name.

**Blackboard.** Each sub-machine has a Blackboard of its own, and its conditions use its variables, not the root's:
that's how Graph Toolkit's subgraphs work. A variable binds to a context value by name, so a copy on a
sub-machine's Blackboard reads the same value as the root's. On an empty spot of the sub-machine's canvas, the
menu's **Add Context Values** creates every one it doesn't have yet.

**Ticks In Sub-Machine** counts how long a sub-machine has been active, without resetting as its states change: on
a box's transition or its Any State, that sub-machine's time; on a state's own transition, the time of the
sub-machine it sits in. In code, `machine.IsInSubMachine(asset.IndexOfSubMachine("Climb"))` tells whether the
character is climbing, and `asset.GetStatePath(state)` names a state with its sub-machines, such as
`Climb › Ledge › Hang`.

Sub-machines stored in another graph file aren't supported yet: unpack them to local subgraphs.

## Context values

Most conditions are plain reads: is attacking, is dashing, health at zero. Instead of a class for each,
declare what the context can supply, once, in a runtime assembly:

```csharp
[Serializable]
public sealed class CharacterValues : ContextValues<CharacterContext>
{
    protected override void Define(Builder b)
    {
        b.Bool ("IsAttacking", c => c.Combat.State.IsAttacking);
        b.Int  ("Health",      c => c.Combat.State.Health);
        b.Float("DashSpeed",   c => c.Dash.Speed);
        b.Enum ("Stance",      c => c.Combat.State.Stance);
    }
}
```

The graph's Blackboard then offers exactly those types. Create a variable with a value's name, and use it in
Graph Toolkit's built-in variable condition, comparison dropdown included. The canvas menu's **Add Context
Values** creates every missing one at once.

A variable binds to the value with the same name and type, and validation marks every comparison whose variable
doesn't match one. These are
bindings, not copies: each comparison calls a getter shared by every machine, at about the cost of a
condition class, and nothing is copied into a per-machine store.

Input presses aren't values. They have to be consumed, so they stay conditions with `OnTaken`.

## One graph, many characters

Characters that behave alike should share a graph, even when their details differ. Put what differs on the
context, not in the graph:

- **A state that varies per character** delegates to a component on the context. One **Skill** state can start,
  run and end whatever skill the character has, a stomp, a dash or a projectile, so three enemies share one graph
  instead of keeping three that differ in a single state.
- **A duration that varies per character** comes from the context through **Ticks In State vs Variable**, rather
  than a number fixed in the graph.

The graph stays the shared behaviour; the context is the character. That's rule 1 of the contract, applied to a
whole cast.

## Driving an Animator

The graph decides what a character is doing; its Animator controller decides how that looks, with the states,
transitions and blend trees it already has. States tell the Animator through parameters, and nothing reads the
Animator back, so the simulation never depends on it:

- **What the graph decided, in `OnEnter` and `OnExit`.** Set the parameters that mirror the state when it's entered,
  and clear them when it's left: a `Grounded` bool, a `ComboStep` int.
- **Continuous values, in `OnFrame`.** Feed blend trees every frame: a `Speed` from the move input, a
  `VerticalSpeed` from the body.

```csharp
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

A few things keep the two in step:

- **Prefer mirrored bools and ints to triggers.** Several ticks can run between two Animator updates, so a state can
  be entered and left before the Animator looks: a bool set and cleared in between is never seen, which is fine,
  but a trigger stays set and fires after the fact. Reset a trigger in `OnExit`.
- **The Animator must allow what the graph allows, when it allows it.** If the graph lets a character attack the
  tick it lands, the controller's landing state needs a transition to the attack. And the graph never waits for a
  blend to finish, so set the blends' interruption source to Next State: then the next state's transitions can cut
  them short. Otherwise the Animator finishes a blend first, by which time the graph may be two states further on,
  somewhere the Animator has no transition to, and an attack plays out on an idle pose.
- **Gameplay timing stays in the graph.** Windows and exits are Ticks In State; an Animator exit time only shapes
  the visuals, and never ends a state.
- **Read what the simulation read.** `OnFrame` reads the same intent `OnTick` used, from the context, rather than the
  device, so the visual follows the tick's input. Input-driven values are intent, not motion: pushing against a wall
  shows running in place, which most games accept. Use the body's measured velocity where you want motion.

Ellen's states in the sample work this way. Her controller lands on its own, restarts the hit reaction on its `Hit`
trigger, and follows `ComboStep` through the combo.

## The driver and the clock

`StateMachineDriver` installs itself into the player loop, so there's no component to add and no script
execution order to get right. It ticks every registered machine in one pass, right after scripts' `FixedUpdate`
and before the physics step:

- anything that writes input in `FixedUpdate` has run by the time a machine reads it;
- whatever a state sets is simulated by physics in the same step.

It calls `OnFrame` right after scripts' `Update`, stamped with the last step simulated.

Ticks come from `StateMachineDriver.Clock`, an `IStateMachineClock`. The default counts fixed steps. Point it at
a clock your project already owns, such as a netcode tick, so state machines and everything else agree on what
"this step" is:

```csharp
StateMachineDriver.Clock = myNetcodeClock;
```

The driver reads the current player loop when it installs itself, so it keeps other packages' systems. If
another package later replaces the loop with a copy taken before the driver installed, machines stop ticking:
call `StateMachineDriver.Reinstall()`.

### With fixed-input

This package doesn't depend on [fixed-input](https://github.com/mygamedevtools/fixed-input), but they're made for
each other. When fixed-input is installed, an extra assembly compiles itself in and points the driver's clock at
`MyFixedTick`, so `info.Tick` is the same step fixed-input stamped intents with. `Evaluate` peeks an intent,
`OnTaken` consumes it, and nothing else is needed.

## Diagnostics

**In the graph.** Validation runs on every edit and puts a marker on the state or transition concerned:

- no Entry, or more than one, on the root canvas or in a sub-machine;
- an Entry without an Always transition, with more than one, or leading straight to an Exit;
- an Always transition anywhere but an Entry;
- a When Done transition on an Entry or on a sub-machine's box;
- an Exit on the root canvas, two Exits with one title in a sub-machine (a warning), or an Exit nothing is sure to
  lead on from: its box has no
  transition whose only condition is Exited Via naming it, or has two, of which only the first is ever taken;
- Exited Via with no Exit picked, naming a deleted Exit or another box's, or used anywhere but on a box's
  transition;
- Entered From with no state picked, naming a deleted state or one inside its own sub-machine, or used anywhere
  but on a sub-machine's Entry;
- Entered Via with no transition picked, naming one that was deleted, redrawn or no longer leads into the box, or
  used anywhere but on a sub-machine's Entry;
- a sub-machine's Entry rule that's never taken, because an earlier one tests only the same way in, such as a
  second `Entered From "Grab"` (a warning);
- Ticks In Sub-Machine on an Entry, where the sub-machine hasn't started;
- an empty rule, which never fires;
- Always mixed with other conditions in one rule;
- a state or condition that doesn't build for the graph's context;
- a variable comparison whose variable isn't a context value, or has the wrong type.

While the graph's window is open, Graph Toolkit also prints each new marker to the console once, prefixed
with the asset path.

**In the console.** The importer logs every error, prefixed with the asset path and, inside a sub-machine,
its path, such as `in 'Climb › Ledge':`. An error means something was left out of the compiled asset, or that
it can't start, so a graph saved with one, or reimported with one after a package upgrade, is never silent.
While the window is open, an error can therefore show twice: once as Graph Toolkit's marker, once from the
import. Structural warnings stay on the graph. A new graph that has only its Entry and Any State reports
nothing.

The importer also reports what only running your code can find: a `Build()` that throws or returns null, or a
runtime object that isn't `[Serializable]`, as errors, and a When Done transition on a state whose runtime class
overrides neither `Progress` nor `IsDone`, so never finishes, as a warning.

**From code.** `graph.Validate()`, or `StateMachineGraph.Validate(path)`, returns everything the importer
finds, warnings included, without importing. Each `StateMachineDiagnostic` has its `Message`, `IsError`,
`SubMachine` path and the Graph Toolkit object it's on. A test can keep a graph clean:

```csharp
[Test]
public void PlayerGraph_HasNoErrors() =>
    Assert.IsEmpty(StateMachineGraph.Validate("Assets/Characters/Player.charfsm").Where(d => d.IsError));
```

**At runtime, in the editor and development builds.** Overlapping siblings are named once each (rule 5), and a
machine that can't start says why, naming the asset.

**Reimporting.** Editing a `Build()` method or a runtime class reimports every graph on its own, so a compiled
asset never runs stale code. That includes moving a runtime class to another assembly.

## Live highlighting

In play mode, select a GameObject with a `StateMachineHost` and double-click the graph in its State Machine field.
The active state is outlined in amber, and its gray strip becomes a progress bar: the progress the state reports
through `Progress`, or else its shortest exit on time alone, such as `Ticks In State ≥ 20`. A held state, one with
neither, which stays until something happens, shows scrolling stripes instead. Every transition steps back, except
for a moment after a state is entered, when the transition just taken is drawn bold in amber with a pulse running
along it. The state just left and the transition taken into it turn tomato and fade out over a second.

In a [sub-machine](#sub-machines), a transition that went through Entry or Exit nodes lights up every one of them,
on whichever canvas they're drawn. While the window shows a canvas the active state isn't on, such as the root
while the character is inside Climb, the box of the sub-machine it's in gets the outline instead, with the
scrolling stripes, since a sub-machine has no length of its own, and a line under its title naming where inside
the character is, such as `▸ Hang`. Moving between states inside keeps the box marked; leaving it fades the box
out in tomato, as for a state.

When a state becomes active out of view, the canvas pans to center it, at the same zoom, like the Animator window.
It only moves when the active state changes, so you can pan around freely while a state is held.

It follows one machine at a time, only reads the runner, and does nothing while the window is closed. Turn it off
and on from the canvas menu, and the following too.

The Blackboard in the graph window only shows each variable's default; Graph Toolkit has no way to show a running
machine's values. Those are on the host instead: in play mode, every `StateMachineHost` inspector has an **Info**
section with the active state with the sub-machines around it, its ticks in state, and each context value as the graph's conditions see it, enums
by name. It refreshes ten times a second and only reads. A host with its own custom editor replaces it.

## Performance

A thousand machines, each checking about six conditions per tick, cost 0.13 ms per tick in the editor,
under 1% of a 20 ms step, and allocate nothing. That measurement includes the overlap checks, which compile out
of release builds. Everything heavy lives in the shared asset; each machine costs one small runner. Measured
with the package's performance test in the Unity 6000.7.0b9 editor on an Apple M5 Pro; player builds haven't been measured.

Sub-machines cost little: the same machine with every state two sub-machines deep, each with hooks, measured up to
about a quarter slower than the flat one in the same session, and still allocates nothing. A machine without
sub-machines runs the same loops as before.

Past ten thousand machines, the answer is ECS with Burst and unmanaged states: a different runtime, out of
scope here.

## Sample

**Ellen State Machine** is the 3D Game Kit's Ellen, rebuilt around a graph. Import it from the package's
`Samples` tab, open `Scenes/EllenStateMachine`, and press play: WASD to move, Space to jump, J to attack (press
again in the window for the next hit), and H to take a hit. Select Ellen and double-click the graph in the State
Machine component to watch the graph follow her. Hit a box three times to break it; it grows back five seconds
later.

Ellen's graph shows most of the package in one place:

- **Entry** starts her in **Locomotion**, with an **Always** transition.
- **Combo 1** to **Combo 4** are one runtime state, `MeleeAttack`, used four times with different options. Each
  chain is *Attack Pressed* AND *Ticks In State ≥ open* AND *Ticks In State < exit*, and each exit is
  *Ticks In State ≥ exit*: the 3D Game Kit Animator's state-time windows and exit times, in fixed steps.
- **Airborne → Locomotion** waits for the `IsGrounded` Blackboard variable, so she can act the moment she lands.
  The landing itself is her Animator controller's: it plays out standing still and gives way when she moves.
- **Any State → Death** when `Health ≤ 0`, and a second **Any State (Re-entry)** → **Hurt** on *Was Hit*
  AND `Health > 0`, with Can Transition To Self on, so every hit restarts the stagger.
- **Hurt → Locomotion** after 22 ticks, or as soon as `HasMoveInput` is true once the 10-tick knockback is over:
  two rules on one transition.

Everything that moves Ellen happens in `OnTick`, from her input surface, in fixed steps. The keyboard writer only
writes intents. Her Animator controller keeps its own states and transitions, and her states drive it through
parameters, as in [Driving an Animator](#driving-an-animator). The clips' root motion is flattened, and each attack's
lunge is simulated instead, so a player and a replay travel the same distance.

The **breakable boxes** run a second graph type, `BoxGraph`, so one scene shows two machines with different
contexts side by side. Every box shares the compiled `Box` graph, each with its own runner:

```
Entry → Intact ──PendingDamage > 0──▶ Struck ──Ticks In State ≥ 6──▶ Intact
Any State ──Health ≤ 0──▶ Broken ──Ticks In State ≥ 250──▶ Respawning ──Ticks In State ≥ 25──▶ Intact
```

Each combo node has a hit window, a reach and a damage. During the window, Ellen's `MeleeAttack` finds boxes in
front of her and adds to each one's pending damage, once per swing. That's all she does: the box's graph reads
`PendingDamage` as a Blackboard variable, and **Struck** takes it. Pending damage waits until the box takes it, so
the order machines tick in doesn't matter, and a hit that lands while the box is still shaking counts once it's
back to Intact.

The readout in the corner shows the active state, how long it has run, Ellen's health and the controls. It's a UI
Toolkit screen built with the My Gamedev Tools UI kit, which ships inside the sample, in
`Scripts/Runtime/MyGamedevToolsUI`; games never depend on it.

The sample requires [fixed-input](https://github.com/mygamedevtools/fixed-input): its scripts compile only when
fixed-input is installed. Its art comes from Unity's 3D Game Kit under the Unity Companion License, not MIT; see
`Samples/EllenStateMachine/3D Game Kit License.md`. The materials use the built-in Standard shader, and importing the
sample into a URP or HDRP project offers to upgrade them.

## Authoring from code

Graph Toolkit's API builds most of a graph: `AddState`, `Connect`, a transition's rules and their conditions, and
Blackboard variables. `StateMachineAuthoring` adds what it leaves out, as extension methods. Make each edit inside
the canvas's undo recording, as with `AddState`, then save the graph:

```csharp
graph.UndoBeginRecordStateMachine("Add Climb");
IState climb = graph.AddSubMachine("Climb", new Vector2(400, 0));        // an empty box
graph.UndoEndRecordStateMachine();

var inside = ((ISubgraphState)climb).GetSubgraphAsStateMachine();
inside.UndoBeginRecordStateMachine("Exits");
var top = new Exit();
top.Rename("Top");                                                         // saved, unlike State.Title
inside.AddState(top);
inside.UndoEndRecordStateMachine();

var ticks = new TicksInStateCondition { Value = 1 };
root.Add(ticks);                                                           // in a rule first, then
ticks.SetComparison(ConditionComparison.GreaterOrEqual);                   // Ticks In State ≥ 1

StateMachineDatabase.SaveStateMachine(graph);
```

**Moving states into a sub-machine.** `MoveIntoSubMachine` does what **Create Local Subgraph** does on a selection,
then the rewiring the window leaves to you, so the graph does exactly what it did:

```csharp
SubMachineMove move = graph.MoveIntoSubMachine(new[] { hang, shimmy, climbOver }, "Ledge", new Vector2(600, 0));
foreach (string note in move.Notes)
    Debug.LogWarning(note);                                                // anything it couldn't keep exactly
StateMachineDatabase.SaveStateMachine(graph);
```

- Transitions between the moved states move with them, conditions and all.
- A transition from a moved state to one outside now leads to an Exit named after its target, with the same
  rules, and the box routes that Exit there with Exited Via. It still fires only from its own state.
- A transition into a moved state now enters the box, in the same place in its caller's list. The new Entry leads
  to that state with Always, or, when callers led to different states, routes each caller with Entered From. A way
  in Entered From can't tell apart, such as one of a caller's ways to different states, or one from Any State,
  an Entry or a box, gets its own route with Entered Via.
- Variable conditions keep working: the sub-machine's Blackboard gets a copy of each variable they use.
- Every state keeps the order of its transitions, so their priority is unchanged, inside the box and out.

Moving boxes isn't supported yet. The moved states get new IDs, and so do transitions the move redraws to keep
their order. Call it outside an undo recording: it records
its own steps.

These reach toolkit internals that the graph window's own commands use. The package keeps them working with each
Editor it supports, and its tests fail if an update renames one.

## Known issues (Unity 6000.7)

These are in Graph Toolkit, not this package. Last checked in 6000.7.0f1, except the two
that need a graph window open (the exception below, and graphs flagged as unsaved), which were seen in the beta:

- Opening a graph window can occasionally throw a `NullReferenceException` inside the toolkit
  (`PublicDatabaseProviderImp.get_AvailableVariableTypes`), seen on the first window opened after the Editor
  starts and while an asset is being imported. The window works anyway, and reopening it is clean.
- Setting `State.Title` from code isn't saved, and on a state the toolkit has numbered, such as "Exit (1)", it
  doesn't change. Use the package's `state.Rename(title)` (see [Authoring from code](#authoring-from-code)).
- Saving a graph that has a sub-machine logs "The type … SubgraphStateModelImp is being serialized by
  [SerializeReference], but is missing the [Serializable] attribute". The graph saves and loads correctly.
- The toolkit's state machine API has no public way to create a sub-machine, or to set a condition's
  comparison. The package's authoring API does both through the toolkit's internals.
- Saving a graph writes each Blackboard variable's type with CoreCLR's assembly name, such as `System.Int32,
  System.Private.CoreLib`. On every script reload, the toolkit's `GraphObjectStartupMigrator` rewrites graph files
  on disk to Mono's name, `System.Int32, mscorlib`. Both forms load the same type. Commit graphs in the `mscorlib`
  form a reload produces, so only real edits show up as changes. A graph left open in the window through play mode
  and script reloads can also end up flagged as unsaved with nothing edited, which prompts to save when entering
  play mode; answering the prompt either way is safe. Reported to Unity.

## Requirements

Unity 6000.7 or newer. No package dependencies; fixed-input is optional for the package, and required by the
sample.
