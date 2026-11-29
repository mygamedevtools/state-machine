using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Compares how many fixed steps the active state has run with an int Blackboard variable, read from the
    /// context on every evaluation: Ticks In State for durations that differ per character.
    /// </summary>
    /// <remarks>
    /// It references the variable by its ID, the way Graph Toolkit's own variable conditions do, so renaming the
    /// variable keeps the condition attached. With "EvadeTicks" bound to <c>c =&gt; c.Evade.DurationTicks</c>, a row
    /// reading "Ticks In State ≥ EvadeTicks" ends an evade after each character's own duration, so characters that
    /// last different times can share one graph. Add it from the Add Condition menu, which lists the graph's int
    /// variables, then pick the comparison; the row's dropdown changes the variable.
    /// </remarks>
    [Serializable]
    [Condition("Ticks In State vs Variable")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class TicksInStateVariableCondition : Condition<Hash128>
    {
        static readonly ConditionComparison[] s_comparisons = (ConditionComparison[])Enum.GetValues(typeof(ConditionComparison));

        /// <summary>The row reads "Ticks In State ≥ EvadeTicks"; the longer name is for the Add Condition menu.</summary>
        public override string Title => "Ticks In State";

        public override string Tooltip => "How many fixed steps the active state has run, compared with the chosen int Blackboard variable.";

        protected override bool DisplayComparisonDropdown => true;

        /// <summary>
        /// Every comparison, as for a number. Graph Toolkit derives the choices from the value's type, and this value
        /// is a variable's ID, so it would otherwise not offer ordering comparisons.
        /// </summary>
        protected override IReadOnlyList<ConditionComparison> SupportedComparisons => s_comparisons;

        /// <summary>The graph's int variables, in name order: the ones this condition can compare with.</summary>
        internal static List<IVariable> IntVariables(Unity.GraphToolkit.Editor.StateMachine stateMachine) =>
            stateMachine.GetVariables().Where(v => v.DataType == typeof(int)).OrderBy(v => v.Name, StringComparer.Ordinal).ToList();

        /// <summary>One Add Condition entry per int variable.</summary>
        [ConditionMenu(typeof(StateMachineGraph))]
        static void AddEntries(ConditionMenuContext context)
        {
            if (context.Rule == null || !(context.Rule.RootCondition is IGroupCondition root))
                return;

            foreach (IVariable variable in IntVariables(context.StateMachine))
            {
                Hash128 id = variable.ID;
                string name = variable.Name;
                context.AppendAction($"Ticks In State vs/{name}", () =>
                {
                    context.StateMachine.UndoBeginRecordStateMachine($"Add Ticks In State vs {name}");
                    root.Add(new TicksInStateVariableCondition { Value = id });
                    context.StateMachine.UndoEndRecordStateMachine();
                });
            }
        }
    }

    /// <summary>
    /// The condition's row: a dropdown of the graph's int variables in place of the raw value field, so the stored ID
    /// is never shown or typed. It shows the variable's current name, and "(missing)" once the variable is deleted.
    /// </summary>
    sealed class TicksInStateVariableConditionView : ConditionView<TicksInStateVariableCondition>
    {
        internal const string Missing = "(missing)";

        // Graph Toolkit doesn't tell a condition's row when a Blackboard variable is renamed, added or deleted, so
        // the row checks while it's shown.
        const long RefreshMilliseconds = 250;

        readonly List<IVariable> _variables = new List<IVariable>();
        readonly List<string> _names = new List<string>();

        internal DropdownField Field { get; private set; }

        protected override bool DisplayValueField => false;

        public override void OnViewBuilt()
        {
            Field = new DropdownField { tooltip = "The int Blackboard variable to compare with." };
            Field.AddToClassList("my-ticks-in-state-variable__field");
            // Names can change while the row is shown, so the choices are read again just before the list opens.
            Field.RegisterCallback<PointerDownEvent>(_ => Refresh(), TrickleDown.TrickleDown);
            Field.RegisterValueChangedCallback(OnPicked);
            Field.schedule.Execute(Refresh).Every(RefreshMilliseconds);
            View.Root.Add(Field);
            Refresh();
        }

        public override void OnViewAttached() => Refresh();

        public override void OnConditionChanged() => Refresh();

        /// <summary>Reads the int variables and the referenced one's name again, touching the field only when they changed.</summary>
        internal void Refresh()
        {
            if (Field == null || Condition?.StateMachine == null)
                return;

            _variables.Clear();
            _variables.AddRange(TicksInStateVariableCondition.IntVariables(Condition.StateMachine));
            IVariable current = _variables.FirstOrDefault(v => v.ID == Condition.Value);
            string shown = current != null ? current.Name : Missing;

            if (!_names.SequenceEqual(_variables.Select(v => v.Name)))
            {
                _names.Clear();
                _names.AddRange(_variables.Select(v => v.Name));
                Field.choices = new List<string>(_names);
            }

            if (Field.value != shown)
                Field.SetValueWithoutNotify(shown);
        }

        void OnPicked(ChangeEvent<string> change) => Pick(Field.index);

        /// <summary>Points the condition at the variable at <paramref name="index"/> in the dropdown, as one undoable edit.</summary>
        internal void Pick(int index)
        {
            if (index < 0 || index >= _variables.Count || _variables[index].ID == Condition.Value)
                return;

            IVariable variable = _variables[index];
            Unity.GraphToolkit.Editor.StateMachine stateMachine = Condition.StateMachine;
            stateMachine.UndoBeginRecordStateMachine($"Compare Ticks In State with {variable.Name}");
            Condition.Value = variable.ID;
            stateMachine.UndoEndRecordStateMachine();
        }
    }
}
