using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Picks the initial state. Its transitions are checked once, when the machine starts.</summary>
    /// <remarks>
    /// A graph has exactly one Entry, and Entry needs exactly one transition whose only condition is Always: the
    /// state the machine starts in when none of Entry's other rules pass.
    /// </remarks>
    [Serializable]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    [State("", StateMachineStyle.EntryIcon, "Entry")]
    public sealed class Entry : State { }
}
