using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>On a sub-machine's Entry: passes when the sub-machine is entered through one particular transition into its box.</summary>
    /// <remarks>
    /// <para>
    /// The incoming counterpart of <see cref="ExitedViaCondition"/>. Where Entered From tells callers apart by the
    /// state they leave, Entered Via tells apart the ways in themselves: two transitions from Grab into the Ledge box,
    /// one for a climb and one for a hang, can each lead to their own state inside, <c>Entry → Climb Over: Entered
    /// Via "Grab → Ledge #1"</c>. It also names ways in Entered From can't: from Any State, from the canvas's Entry,
    /// or from another sub-machine's box.
    /// </para>
    /// <para>
    /// Only a sub-machine's Entry can use it. It references the transition by its ID, so redrawing that transition
    /// detaches it: the row shows "(missing)" and the import reports it. Add it from the Add Condition menu, which
    /// lists the transitions into the box under <b>Entered Via</b>; the row's dropdown changes the transition.
    /// </para>
    /// </remarks>
    [Serializable]
    [Condition("Entered Via Transition")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class EnteredViaCondition : Condition<Hash128>
    {
        /// <summary>The row reads "Entered Via ▾ Grab → Ledge #1"; the longer name is for the Add Condition menu.</summary>
        public override string Title => "Entered Via";

        public override string Tooltip => "Sub-machine Entry only: passes when the sub-machine is entered through the chosen transition into its box.";

        /// <summary>A transition Entered Via can name, and how its row shows it.</summary>
        internal readonly struct Candidate
        {
            public readonly ITransition Transition;
            public readonly string Label;

            public Candidate(ITransition transition, string label)
            {
                Transition = transition;
                Label = label;
            }
        }

        /// <summary>
        /// The transitions into <paramref name="subMachine"/>'s box, in the order of the states they leave on its
        /// canvas, then their own order. A state with several of them gets them numbered: "Grab → Ledge #2".
        /// </summary>
        internal static List<Candidate> Candidates(StateMachineGraph subMachine)
        {
            var candidates = new List<Candidate>();
            if (subMachine == null || !TryFindBox(subMachine.FindRoot(), subMachine, out IState box, out Unity.GraphToolkit.Editor.StateMachine canvas))
                return candidates;

            foreach (IState from in canvas.GetStates())
            {
                List<ITransition> into = from.GetOutgoingTransitions().Where(t => t.ToState == box).ToList();
                for (int i = 0; i < into.Count; i++)
                    candidates.Add(new Candidate(into[i], Label(from, box, into.Count > 1 ? i + 1 : 0)));
            }

            return candidates;
        }

        /// <summary>"Grab → Ledge", or with <paramref name="number"/> above 0, "Grab → Ledge #2".</summary>
        internal static string Label(IState from, IState box, int number) =>
            $"{(from is AnyState ? "Any State" : from.Title)} → {box.Title}{(number > 0 ? $" #{number}" : string.Empty)}";

        /// <summary>The box that shows <paramref name="subMachine"/>, and the canvas it's on, searching from <paramref name="canvas"/> down.</summary>
        static bool TryFindBox(Unity.GraphToolkit.Editor.StateMachine canvas, Unity.GraphToolkit.Editor.StateMachine subMachine, out IState box, out Unity.GraphToolkit.Editor.StateMachine parent)
        {
            box = null;
            parent = null;
            if (canvas == null)
                return false;

            foreach (IState state in canvas.GetStates())
            {
                if (!(state is ISubgraphState subgraph))
                    continue;

                Unity.GraphToolkit.Editor.StateMachine inner = subgraph.GetSubgraphAsStateMachine();
                if (inner == null || inner.AssetGuid != default)
                    continue;
                if (inner.ID == subMachine.ID)
                {
                    box = state;
                    parent = canvas;
                    return true;
                }

                if (TryFindBox(inner, subMachine, out box, out parent))
                    return true;
            }

            return false;
        }

        /// <summary>One Add Condition entry per transition into the box of the sub-machine whose Entry the transition leaves.</summary>
        [ConditionMenu(typeof(StateMachineGraph))]
        static void AddEntries(ConditionMenuContext context)
        {
            if (context.Rule == null || !(context.Rule.RootCondition is IGroupCondition root))
                return;

            foreach (Candidate candidate in Candidates(EnteredFromCondition.SubMachineOf(context.Transition)))
            {
                Hash128 id = candidate.Transition.ID;
                string label = candidate.Label;
                context.AppendAction($"Entered Via/{label.Replace("/", "∕")}", () =>
                {
                    context.StateMachine.UndoBeginRecordStateMachine($"Add Entered Via {label}");
                    root.Add(new EnteredViaCondition { Value = id });
                    context.StateMachine.UndoEndRecordStateMachine();
                });
            }
        }
    }

    /// <summary>
    /// The condition's row: a dropdown of the transitions into the box in place of the raw value field, so the stored
    /// ID is never shown or typed. It shows the transition's current label, and "(missing)" once it's deleted or redrawn.
    /// </summary>
    sealed class EnteredViaConditionView : ConditionView<EnteredViaCondition>
    {
        internal const string Missing = "(missing)";

        // Graph Toolkit doesn't tell a condition's row when a transition elsewhere is added, deleted or reordered, so
        // the row checks while it's shown.
        const long RefreshMilliseconds = 250;

        readonly List<EnteredViaCondition.Candidate> _candidates = new List<EnteredViaCondition.Candidate>();
        readonly List<string> _labels = new List<string>();

        internal DropdownField Field { get; private set; }

        protected override bool DisplayValueField => false;

        public override void OnViewBuilt()
        {
            Field = new DropdownField { tooltip = "The transition into this sub-machine's box." };
            Field.AddToClassList("my-entered-via__field");
            // Labels can change while the row is shown, so the choices are read again just before the list opens.
            Field.RegisterCallback<PointerDownEvent>(_ => Refresh(), TrickleDown.TrickleDown);
            Field.RegisterValueChangedCallback(_ => Pick(Field.index));
            Field.schedule.Execute(Refresh).Every(RefreshMilliseconds);
            View.Root.Add(Field);
            Refresh();
        }

        public override void OnViewAttached() => Refresh();

        public override void OnConditionChanged() => Refresh();

        /// <summary>Reads the candidates and the referenced transition's label again, touching the field only when they changed.</summary>
        internal void Refresh()
        {
            if (Field == null || Condition == null)
                return;

            _candidates.Clear();
            _candidates.AddRange(EnteredViaCondition.Candidates(EnteredFromCondition.SubMachineOf(Condition.Rule?.Transition)));
            int current = _candidates.FindIndex(c => c.Transition.ID == Condition.Value);
            string shown = current >= 0 ? _candidates[current].Label : Missing;

            if (!_labels.SequenceEqual(_candidates.Select(c => c.Label)))
            {
                _labels.Clear();
                _labels.AddRange(_candidates.Select(c => c.Label));
                Field.choices = new List<string>(_labels);
            }

            if (Field.value != shown)
                Field.SetValueWithoutNotify(shown);
        }

        /// <summary>Points the condition at the transition at <paramref name="index"/> in the dropdown, as one undoable edit.</summary>
        internal void Pick(int index)
        {
            if (index < 0 || index >= _candidates.Count || _candidates[index].Transition.ID == Condition.Value)
                return;

            EnteredViaCondition.Candidate candidate = _candidates[index];
            Unity.GraphToolkit.Editor.StateMachine stateMachine = Condition.StateMachine;
            stateMachine.UndoBeginRecordStateMachine($"Route Entered Via {candidate.Label}");
            Condition.Value = candidate.Transition.ID;
            stateMachine.UndoEndRecordStateMachine();
        }
    }
}
