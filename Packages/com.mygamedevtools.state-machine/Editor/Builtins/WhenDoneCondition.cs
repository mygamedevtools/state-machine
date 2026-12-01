using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Passes once the active state has finished what it does: the way to leave a state when it's done.</summary>
    /// <remarks>
    /// <para>
    /// The state decides. Its runtime state overrides <see cref="RuntimeState{TContext}.Progress"/> when it knows its
    /// length, such as an attack that lasts thirty ticks, or <see cref="RuntimeState{TContext}.IsDone"/> when it
    /// finishes on something else, such as a dash that has covered its distance. A state that overrides neither never
    /// finishes, and the importer warns about When Done rules that wait for one.
    /// </para>
    /// <para>
    /// It combines with other conditions like any other: "When Done" AND "Grounded" waits for both. On an Any State
    /// transition it asks the active state, so "Any State → Idle: When Done" sends every state that finishes to Idle.
    /// Entry can't use it, since no state has run yet when Entry's rules are checked.
    /// </para>
    /// </remarks>
    [Serializable]
    [Condition("When Done")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class WhenDoneCondition : Condition
    {
        public override string Tooltip => "Passes once the active state has finished what it does.";
    }
}
