using System;
using System.Linq;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Compares how many fixed steps the active state has run with an int Blackboard variable, read from the
    /// context on every evaluation: Ticks In State for durations that differ per character.
    /// </summary>
    /// <remarks>
    /// Its value is the variable's name. With "EvadeTicks" bound to <c>c =&gt; c.Evade.DurationTicks</c>, "Ticks In
    /// State vs Variable ≥ EvadeTicks" ends an evade after each character's own duration, so characters that last
    /// different times can share one graph. Add it from the Add Condition menu, which lists the graph's int
    /// variables, then pick the comparison.
    /// </remarks>
    [Serializable]
    [Condition("Ticks In State vs Variable")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class TicksInStateVariableCondition : Condition<string>
    {
        public override string Tooltip => "How many fixed steps the active state has run, compared with the int Blackboard variable named here.";

        protected override bool DisplayComparisonDropdown => true;

        /// <summary>One Add Condition entry per int variable, so the name doesn't have to be typed.</summary>
        [ConditionMenu(typeof(StateMachineGraph))]
        static void AddEntries(ConditionMenuContext context)
        {
            if (context.Rule == null || !(context.Rule.RootCondition is IGroupCondition root))
                return;

            foreach (IVariable variable in context.StateMachine.GetVariables().Where(v => v.DataType == typeof(int)).OrderBy(v => v.Name))
            {
                string name = variable.Name;
                context.AppendAction($"Ticks In State vs/{name}", () =>
                {
                    context.StateMachine.UndoBeginRecordStateMachine($"Add Ticks In State vs {name}");
                    root.Add(new TicksInStateVariableCondition { Value = name });
                    context.StateMachine.UndoEndRecordStateMachine();
                });
            }
        }
    }
}
