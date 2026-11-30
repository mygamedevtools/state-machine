using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>A fallback taken at a moment: where Entry starts, or where a sub-machine's box goes for an exit.</summary>
    /// <remarks>
    /// Always must be the only condition in its rule. Every Entry, the root's and each sub-machine's, needs exactly
    /// one: the state it starts in when none of its other rules passes. A sub-machine's box can have one: where it
    /// goes when one of its exits is reached and no Exited Via rule routes it. No state can have one: it would be
    /// taken on the first tick no other rule passes, so the state would never last; to leave a state when it
    /// finishes, use When Done. An empty rule is not "always": it never fires.
    /// </remarks>
    [Serializable]
    [Condition("Always")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class AlwaysCondition : Condition
    {
        public override string Tooltip => "On Entry, where to start when no other rule passes; on a sub-machine's box, where to go for an exit no Exited Via rule routes.";
    }
}
