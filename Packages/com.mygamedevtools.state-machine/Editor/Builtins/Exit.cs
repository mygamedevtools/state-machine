using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Leaves the sub-machine it's in. A transition into it continues through the routes drawn from the sub-machine's box.</summary>
    /// <remarks>
    /// The node's title is the exit's name: rename it in the graph, such as "Top" or "Drop". A sub-machine can have
    /// several exits, each with its own name. On the parent canvas, a transition from the box with an
    /// <see cref="ExitedViaCondition"/> naming an exit is taken when that exit is reached, and the box's Always
    /// transition is taken for any exit no such transition handles. The whole chain, from the state inside to the
    /// state it leads to outside, is one transition, taken in one tick.
    /// </remarks>
    [Serializable]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class Exit : State
    {
        /// <summary>The exit's name: its title, trimmed.</summary>
        public string Name => Title?.Trim() ?? string.Empty;
    }
}
