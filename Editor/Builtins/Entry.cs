using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Picks the state a machine, or a sub-machine, starts in. Its transitions are checked whenever it's entered.</summary>
    /// <remarks>
    /// <para>
    /// Every machine and every sub-machine has exactly one Entry, and Entry needs exactly one transition whose only
    /// condition is Always: where the machine starts when none of Entry's other rules pass. In a sub-machine, its
    /// rules choose where a caller lands, for example by reading a context value.
    /// </para>
    /// <para>
    /// Derive from Entry and implement <see cref="IStateBuilder{TContext}"/> to give its sub-machine code that runs
    /// as it's entered, ticked and left: the runtime state it builds gets <c>OnEnter</c> when a transition crosses
    /// into the sub-machine, <c>OnTick</c> and <c>OnFrame</c> while any state inside it is active, before that state's,
    /// and <c>OnExit</c> when a transition leaves it. On the root canvas, those hooks cover the whole machine, from
    /// <c>Start</c> to <c>Stop</c>.
    /// <code>
    /// [Serializable, State("Climb", StateMachineStyle.EntryIcon, "Climb Entry")]
    /// class ClimbEntry : Entry, IStateBuilder&lt;CharacterContext&gt;
    /// {
    ///     public RuntimeState&lt;CharacterContext&gt; Build() =&gt; new ClimbHooks(); // OnExit ends the climb, however it's left
    /// }
    /// </code>
    /// </para>
    /// </remarks>
    [Serializable]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    [State("", StateMachineStyle.EntryIcon, "Entry")]
    public class Entry : State { }
}
