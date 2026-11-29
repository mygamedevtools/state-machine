using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Compares how many fixed steps the active state has run with a number: the tick-based counterpart of an
    /// Animator's exit time and of a "state time" window.
    /// </summary>
    /// <remarks>
    /// Zero on the step the state was entered. "Ticks In State ≥ 20" ends a state after twenty steps, and
    /// "Attack Pressed" AND "Ticks In State ≥ 8" AND "Ticks In State &lt; 30" makes a combo window. On an Any State
    /// transition it reads the active state's ticks.
    /// </remarks>
    [Serializable]
    [Condition("Ticks In State")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class TicksInStateCondition : Condition<int>
    {
        public override string Tooltip => "How many fixed steps the active state has run, counting from zero on the step it was entered.";

        protected override bool DisplayComparisonDropdown => true;
    }
}
