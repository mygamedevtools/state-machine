using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Compares how many fixed steps a sub-machine has been active with a number: Ticks In State for a whole sub-machine.</summary>
    /// <remarks>
    /// Zero on the step the sub-machine was entered; moving between states inside it doesn't reset it. On a
    /// transition drawn from a sub-machine's box, and on its Any State, it reads that sub-machine's time; on a
    /// state's own transition, the time of the sub-machine the state sits in, or, on the root canvas, the time since
    /// the machine started. It can't be used on Entry, before the sub-machine has started.
    /// </remarks>
    [Serializable]
    [Condition("Ticks In Sub-Machine")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class TicksInSubMachineCondition : Condition<int>
    {
        public override string Tooltip => "How many fixed steps the sub-machine has been active, counting from zero on the step it was entered.";

        protected override bool DisplayComparisonDropdown => true;
    }
}
