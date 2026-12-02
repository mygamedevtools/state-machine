using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Leaves the sub-machine it's in. A transition into it continues through the routes drawn from the sub-machine's box.</summary>
    /// <remarks>
    /// Rename it in the graph to tell exits apart, such as "Top" or "Drop"; routes follow it by ID, so renaming keeps
    /// them attached. A sub-machine can have several exits. On the parent canvas, the box needs a transition whose
    /// only condition is an <see cref="ExitedViaCondition"/> picking each exit: where that exit leads. A transition that adds conditions to
    /// Exited Via, such as Exited Via "Drop" AND Over Water, is checked first, and the plain one is the default. The
    /// whole chain, from the state inside to the state it leads to outside, is one transition, taken in one tick.
    /// </remarks>
    [Serializable]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    [State("", StateMachineStyle.ExitIcon, "Exit")]
    public sealed class Exit : State
    {
        /// <summary>The exit's name, for diagnostics and Exited Via's row: its title, trimmed.</summary>
        public string Name => Title?.Trim() ?? string.Empty;
    }
}
