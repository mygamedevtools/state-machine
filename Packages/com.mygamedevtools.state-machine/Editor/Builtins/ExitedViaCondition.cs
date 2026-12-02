using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Passes while the sub-machine the transition leaves is being left through one particular <see cref="Exit"/>.</summary>
    /// <remarks>
    /// <para>
    /// Only meaningful on a transition drawn from a sub-machine's box. A rule with Exited Via is an exit route: it's
    /// checked only when the sub-machine reaches one of its exits, never while it's running. Rules without it are
    /// checked on every tick, from whichever state inside the sub-machine is active. Every exit needs a route whose
    /// only condition is Exited Via naming it, its default; routes that test more, such as Exited Via "Drop" AND
    /// Over Water, are checked before the defaults, wherever they were drawn.
    /// </para>
    /// <para>
    /// It references the Exit by its ID, so renaming the Exit keeps its routes attached. Add it from the Add Condition
    /// menu, which lists the box's exits under <b>Exited Via</b>; the row's dropdown changes the exit.
    /// </para>
    /// </remarks>
    [Serializable]
    [Condition("Exited Via Exit")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class ExitedViaCondition : Condition<Hash128>
    {
        /// <summary>The row reads "Exited Via ▾ Drop"; the longer name is for the Add Condition menu.</summary>
        public override string Title => "Exited Via";

        public override string Tooltip => "Taken only when the sub-machine reaches the chosen Exit.";

        /// <summary>The Exit nodes inside the sub-machine whose box <paramref name="transition"/> leaves, in title order; empty when it leaves a state.</summary>
        internal static List<Exit> ExitsOf(ITransition transition)
        {
            Unity.GraphToolkit.Editor.StateMachine inside = (transition?.FromState as ISubgraphState)?.GetSubgraphAsStateMachine();
            return inside == null
                ? new List<Exit>()
                : inside.GetStates().OfType<Exit>().OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
        }

        /// <summary>One Add Condition entry per exit of the box the transition leaves.</summary>
        [ConditionMenu(typeof(StateMachineGraph))]
        static void AddEntries(ConditionMenuContext context)
        {
            if (context.Rule == null || !(context.Rule.RootCondition is IGroupCondition root))
                return;

            foreach (Exit exit in ExitsOf(context.Transition))
            {
                Hash128 id = exit.ID;
                string name = exit.Name;
                context.AppendAction($"Exited Via/{name}", () =>
                {
                    context.StateMachine.UndoBeginRecordStateMachine($"Add Exited Via {name}");
                    root.Add(new ExitedViaCondition { Value = id });
                    context.StateMachine.UndoEndRecordStateMachine();
                });
            }
        }
    }

    /// <summary>
    /// The condition's row: a dropdown of the box's exits in place of the raw value field, so the stored ID is never
    /// shown or typed. It shows the exit's current title, and "(missing)" once the exit is deleted.
    /// </summary>
    sealed class ExitedViaConditionView : ConditionView<ExitedViaCondition>
    {
        internal const string Missing = "(missing)";

        // Graph Toolkit doesn't tell a condition's row when a state inside a sub-machine is renamed, added or deleted,
        // so the row checks while it's shown.
        const long RefreshMilliseconds = 250;

        readonly List<Exit> _exits = new List<Exit>();
        readonly List<string> _names = new List<string>();

        internal DropdownField Field { get; private set; }

        protected override bool DisplayValueField => false;

        public override void OnViewBuilt()
        {
            Field = new DropdownField { tooltip = "The Exit of this sub-machine the route is for." };
            Field.AddToClassList("my-exited-via__field");
            // Titles can change while the row is shown, so the choices are read again just before the list opens.
            Field.RegisterCallback<PointerDownEvent>(_ => Refresh(), TrickleDown.TrickleDown);
            Field.RegisterValueChangedCallback(_ => Pick(Field.index));
            Field.schedule.Execute(Refresh).Every(RefreshMilliseconds);
            View.Root.Add(Field);
            Refresh();
        }

        public override void OnViewAttached() => Refresh();

        public override void OnConditionChanged() => Refresh();

        /// <summary>Reads the box's exits and the referenced one's title again, touching the field only when they changed.</summary>
        internal void Refresh()
        {
            if (Field == null || Condition == null)
                return;

            _exits.Clear();
            _exits.AddRange(ExitedViaCondition.ExitsOf(Condition.Rule?.Transition));
            Exit current = _exits.FirstOrDefault(e => e.ID == Condition.Value);
            string shown = current != null ? current.Name : Missing;

            if (!_names.SequenceEqual(_exits.Select(e => e.Name)))
            {
                _names.Clear();
                _names.AddRange(_exits.Select(e => e.Name));
                Field.choices = new List<string>(_names);
            }

            if (Field.value != shown)
                Field.SetValueWithoutNotify(shown);
        }

        /// <summary>Points the condition at the exit at <paramref name="index"/> in the dropdown, as one undoable edit.</summary>
        internal void Pick(int index)
        {
            if (index < 0 || index >= _exits.Count || _exits[index].ID == Condition.Value)
                return;

            Exit exit = _exits[index];
            Unity.GraphToolkit.Editor.StateMachine stateMachine = Condition.StateMachine;
            stateMachine.UndoBeginRecordStateMachine($"Route Exited Via {exit.Name}");
            Condition.Value = exit.ID;
            stateMachine.UndoEndRecordStateMachine();
        }
    }
}
