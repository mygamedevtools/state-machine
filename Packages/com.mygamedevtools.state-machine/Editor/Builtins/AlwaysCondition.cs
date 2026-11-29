using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Makes a transition the fallback: taken only when none of the state's other rules passes.</summary>
    /// <remarks>
    /// Always must be the only condition in its rule. A state has at most one fallback, Entry needs exactly one, and
    /// Any State can't have one, since it would fire from every state on every tick. An empty rule is not "always":
    /// it never fires.
    /// </remarks>
    [Serializable]
    [Condition("Always")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class AlwaysCondition : Condition
    {
        public override string Tooltip => "Taken only when none of this state's other rules passes.";
    }
}
