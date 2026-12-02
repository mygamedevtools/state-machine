using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>On a sub-machine's Entry: passes when the transition entering the sub-machine left one particular state.</summary>
    /// <remarks>
    /// <para>
    /// Routes a caller by where it comes from, with no context value to tell callers apart: <c>Entry → Descend:
    /// Entered From "Ledge"</c> starts a climb in Descend when it's entered from Ledge, and the Always fallback covers
    /// every other way in. It names the state left even through nested Entries, so a sub-machine inside another sees
    /// the state outside both.
    /// </para>
    /// <para>
    /// Only a sub-machine's Entry can use it: the root's Entry runs when the machine starts, when no state has been
    /// left. It references the state by its ID, so renaming the state keeps it attached. Add it from the Add
    /// Condition menu, which lists the states outside the sub-machine under <b>Entered From</b>; the row's dropdown
    /// changes the state.
    /// </para>
    /// </remarks>
    [Serializable]
    [Condition("Entered From State")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class EnteredFromCondition : Condition<Hash128>
    {
        /// <summary>The row reads "Entered From ▾ Ledge"; the longer name is for the Add Condition menu.</summary>
        public override string Title => "Entered From";

        public override string Tooltip => "Sub-machine Entry only: passes when the transition into the sub-machine left the chosen state.";

        /// <summary>A state Entered From can name, and how its row shows it: its title, after the sub-machines around it.</summary>
        internal readonly struct Candidate
        {
            public readonly IState State;
            public readonly string Path;

            public Candidate(IState state, string path)
            {
                State = state;
                Path = path;
            }
        }

        /// <summary>The canvas whose Entry <paramref name="transition"/> leaves, when that's a sub-machine's Entry; otherwise null.</summary>
        internal static StateMachineGraph SubMachineOf(ITransition transition) =>
            transition?.FromState is Entry entry && entry.StateMachine is StateMachineGraph canvas && canvas.FindRoot() != canvas ? canvas : null;

        /// <summary>The states a transition into <paramref name="subMachine"/> can leave: every state of the graph outside it, in path order.</summary>
        internal static List<Candidate> Candidates(StateMachineGraph subMachine)
        {
            var candidates = new List<Candidate>();
            if (subMachine == null)
                return candidates;

            Collect(subMachine.FindRoot(), string.Empty, subMachine, candidates);
            candidates.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            return candidates;
        }

        static void Collect(Unity.GraphToolkit.Editor.StateMachine canvas, string path, Unity.GraphToolkit.Editor.StateMachine excluded, List<Candidate> into)
        {
            if (canvas == null || canvas.ID == excluded.ID)
                return;

            foreach (IState state in canvas.GetStates())
            {
                switch (state)
                {
                    case Entry _:
                    case AnyState _:
                    case Exit _:
                        break;
                    case ISubgraphState box:
                        Unity.GraphToolkit.Editor.StateMachine inner = box.GetSubgraphAsStateMachine();
                        if (inner != null && inner.AssetGuid == default)
                            Collect(inner, path + box.Title + " › ", excluded, into);
                        break;
                    default:
                        into.Add(new Candidate(state, path + state.Title));
                        break;
                }
            }
        }

        /// <summary>One Add Condition entry per state outside the sub-machine whose Entry the transition leaves.</summary>
        [ConditionMenu(typeof(StateMachineGraph))]
        static void AddEntries(ConditionMenuContext context)
        {
            if (context.Rule == null || !(context.Rule.RootCondition is IGroupCondition root))
                return;

            foreach (Candidate candidate in Candidates(SubMachineOf(context.Transition)))
            {
                Hash128 id = candidate.State.ID;
                string path = candidate.Path;
                context.AppendAction($"Entered From/{path.Replace(" › ", "/")}", () =>
                {
                    context.StateMachine.UndoBeginRecordStateMachine($"Add Entered From {path}");
                    root.Add(new EnteredFromCondition { Value = id });
                    context.StateMachine.UndoEndRecordStateMachine();
                });
            }
        }
    }

    /// <summary>
    /// The condition's row: a dropdown of the states outside the sub-machine in place of the raw value field, so the
    /// stored ID is never shown or typed. It shows the state's current path, and "(missing)" once the state is deleted.
    /// </summary>
    sealed class EnteredFromConditionView : ConditionView<EnteredFromCondition>
    {
        internal const string Missing = "(missing)";

        // Graph Toolkit doesn't tell a condition's row when a state elsewhere is renamed, added or deleted, so the
        // row checks while it's shown.
        const long RefreshMilliseconds = 250;

        readonly List<EnteredFromCondition.Candidate> _candidates = new List<EnteredFromCondition.Candidate>();
        readonly List<string> _paths = new List<string>();

        internal DropdownField Field { get; private set; }

        protected override bool DisplayValueField => false;

        public override void OnViewBuilt()
        {
            Field = new DropdownField { tooltip = "The state the transition into this sub-machine leaves." };
            Field.AddToClassList("my-entered-from__field");
            // Titles can change while the row is shown, so the choices are read again just before the list opens.
            Field.RegisterCallback<PointerDownEvent>(_ => Refresh(), TrickleDown.TrickleDown);
            Field.RegisterValueChangedCallback(_ => Pick(Field.index));
            Field.schedule.Execute(Refresh).Every(RefreshMilliseconds);
            View.Root.Add(Field);
            Refresh();
        }

        public override void OnViewAttached() => Refresh();

        public override void OnConditionChanged() => Refresh();

        /// <summary>Reads the candidates and the referenced state's path again, touching the field only when they changed.</summary>
        internal void Refresh()
        {
            if (Field == null || Condition == null)
                return;

            _candidates.Clear();
            _candidates.AddRange(EnteredFromCondition.Candidates(EnteredFromCondition.SubMachineOf(Condition.Rule?.Transition)));
            int current = _candidates.FindIndex(c => c.State.ID == Condition.Value);
            string shown = current >= 0 ? _candidates[current].Path : Missing;

            if (!_paths.SequenceEqual(_candidates.Select(c => c.Path)))
            {
                _paths.Clear();
                _paths.AddRange(_candidates.Select(c => c.Path));
                Field.choices = new List<string>(_paths);
            }

            if (Field.value != shown)
                Field.SetValueWithoutNotify(shown);
        }

        /// <summary>Points the condition at the state at <paramref name="index"/> in the dropdown, as one undoable edit.</summary>
        internal void Pick(int index)
        {
            if (index < 0 || index >= _candidates.Count || _candidates[index].State.ID == Condition.Value)
                return;

            EnteredFromCondition.Candidate candidate = _candidates[index];
            Unity.GraphToolkit.Editor.StateMachine stateMachine = Condition.StateMachine;
            stateMachine.UndoBeginRecordStateMachine($"Route Entered From {candidate.Path}");
            Condition.Value = candidate.State.ID;
            stateMachine.UndoEndRecordStateMachine();
        }
    }
}
