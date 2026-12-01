using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Entry's fallback: the state the machine starts in when none of Entry's other rules passes.</summary>
    /// <remarks>
    /// Always must be the only condition in its rule, and only Entry can have it: Entry needs exactly one. On any
    /// other state it would be taken on the first tick no other rule passes, so the state would never last; to leave
    /// a state when it finishes, use When Done. An empty rule is not "always": it never fires.
    /// </remarks>
    [Serializable]
    [Condition("Always")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class AlwaysCondition : Condition
    {
        public override string Tooltip => "Entry only: the state to start in when none of Entry's other rules passes.";
    }
}
