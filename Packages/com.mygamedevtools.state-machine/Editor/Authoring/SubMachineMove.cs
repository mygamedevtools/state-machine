using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>What <see cref="StateMachineAuthoring.MoveIntoSubMachine"/> made: the new box, its state machine, and what to check by hand.</summary>
    public sealed class SubMachineMove
    {
        /// <summary>The new sub-machine's box, on the canvas the states were on.</summary>
        public IState Box { get; }

        /// <summary>The state machine inside the box, holding the moved states.</summary>
        public StateMachineGraph Inside { get; }

        /// <summary>The moved states, inside the box, in the order they were given. They have new IDs.</summary>
        public IReadOnlyList<IState> States { get; }

        /// <summary>Anything the move couldn't keep exactly as it was, such as a way in Entered From can't tell apart. Empty when it kept everything.</summary>
        public IReadOnlyList<string> Notes { get; }

        internal SubMachineMove(IState box, StateMachineGraph inside, IReadOnlyList<IState> states, IReadOnlyList<string> notes)
        {
            Box = box;
            Inside = inside;
            States = states;
            Notes = notes;
        }
    }

    /// <summary>The steps of <see cref="StateMachineAuthoring.MoveIntoSubMachine"/>, around the toolkit's own "Create Local Subgraph" from a selection.</summary>
    sealed class SubMachineMover
    {
        const float Spacing = 280f;

        readonly Unity.GraphToolkit.Editor.StateMachine _parent;
        readonly List<State> _moved;
        readonly HashSet<IState> _movedSet;
        readonly List<string> _notes = new List<string>();

        /// <summary>Per target outside, the Exit its transitions now lead to, in the order they were made.</summary>
        readonly List<(IState Target, Exit Exit)> _exits = new List<(IState, Exit)>();

        /// <summary>Transitions from outside into a moved state: where a caller came from, and which moved state it led to.</summary>
        readonly List<(IState From, int Moved)> _incoming = new List<(IState, int)>();

        /// <summary>Every variable condition, and Ticks In State vs Variable, on a transition that moves inside, by where it sits.</summary>
        readonly List<Binding> _bindings = new List<Binding>();

        sealed class Binding
        {
            public int State;
            public int Transition;
            public int Rule;
            public int[] Path;
            public string Variable;
            public Type DataType;
            public object Operand;
            public ConditionComparison Comparison;
            public bool TicksVsVariable;
        }

        SubMachineMover(Unity.GraphToolkit.Editor.StateMachine parent, List<State> moved)
        {
            _parent = parent;
            _moved = moved;
            _movedSet = new HashSet<IState>(moved);
        }

        internal static SubMachineMove Move(Unity.GraphToolkit.Editor.StateMachine parent, IEnumerable<IState> states, string name, Vector2 position)
        {
            List<State> moved = Validate(parent, states);
            return new SubMachineMover(parent, moved).Run(name, position);
        }

        static List<State> Validate(Unity.GraphToolkit.Editor.StateMachine parent, IEnumerable<IState> states)
        {
            if (states == null)
                throw new ArgumentNullException(nameof(states));

            var moved = new List<State>();
            foreach (IState state in states.Distinct())
            {
                if (state == null)
                    throw new ArgumentException("A state to move is null.", nameof(states));
                if (state.StateMachine == null || state.StateMachine.ID != parent.ID)
                    throw new ArgumentException($"'{state.Title}' isn't on the canvas the sub-machine is added to.", nameof(states));
                if (state is Entry || state is AnyState || state is Exit)
                    throw new ArgumentException($"'{state.Title}' is a {state.GetType().Name}, which belongs to its canvas: only states can move into a sub-machine.", nameof(states));
                if (state is ISubgraphState || !(state is State plain))
                    throw new ArgumentException($"'{state.Title}' is a sub-machine's box. Moving boxes into a sub-machine isn't supported yet: move its states, or nest it in the window.", nameof(states));
                moved.Add(plain);
            }

            if (moved.Count == 0)
                throw new ArgumentException("There are no states to move.", nameof(states));
            return moved;
        }

        SubMachineMove Run(string name, Vector2 position)
        {
            _parent.UndoBeginRecordStateMachine($"Prepare {name}");
            LeadOutgoingToExits();
            _parent.UndoEndRecordStateMachine();

            List<State> selection = _moved.Concat(_exits.Select(e => (State)e.Exit)).ToList();
            RecordIncoming();
            RecordBindings(selection);

            var before = new HashSet<IState>(_parent.GetStates());
            _parent.UndoBeginRecordStateMachine($"Move into {name}");
            GraphToolkitInternals.CreateSubMachineFromStates(_parent, selection, name, position);
            _parent.UndoEndRecordStateMachine();

            IState box = _parent.GetStates().Single(s => s is ISubgraphState && !before.Contains(s));
            var inside = (StateMachineGraph)((ISubgraphState)box).GetSubgraphAsStateMachine();
            List<IState> moved = MatchMoved(inside, selection);

            inside.UndoBeginRecordStateMachine($"Set up {name}");
            for (int i = _moved.Count; i < selection.Count; i++)
                ((Exit)moved[i]).Rename(_exits[i - _moved.Count].Target.Title); // the move numbers titles again
            Rebind(inside, moved);
            AddEntry(inside, moved);
            inside.UndoEndRecordStateMachine();

            _parent.UndoBeginRecordStateMachine($"Route {name}");
            foreach ((IState target, Exit exit) in _exits)
            {
                ITransition route = _parent.Connect(box, target);
                ((IGroupCondition)route.GetRule(0).RootCondition).Add(new ExitedViaCondition { Value = moved[selection.IndexOf(exit)].ID });
            }
            _parent.UndoEndRecordStateMachine();

            return new SubMachineMove(box, inside, moved.Take(_moved.Count).ToList(), _notes);
        }

        /// <summary>
        /// Each transition from a moved state to one outside is redrawn to an Exit for its target, rules and all, so
        /// it moves inside with the states and keeps firing from the state it was drawn from. The box then routes
        /// each Exit to its target. Left to the toolkit, these transitions would attach to the box and fire from
        /// every state inside.
        /// </summary>
        void LeadOutgoingToExits()
        {
            foreach (State state in _moved)
            {
                var targets = new List<IState>();
                foreach (ITransition transition in state.GetOutgoingTransitions().ToList())
                {
                    IState target = transition.ToState;
                    if (target == null || _movedSet.Contains(target))
                        continue;
                    if (target is Entry || target is AnyState)
                        continue; // never entered, and already reported

                    Exit exit = ExitFor(target, state);
                    ITransition redrawn = _parent.Connect(state, exit);
                    ITransitionRule placeholder = redrawn.GetRule(0);
                    List<ITransitionRule> rules = transition.GetRules().ToList();
                    transition.AddRule(); // the toolkit won't move a transition's last rule; the old transition goes anyway
                    foreach (ITransitionRule rule in rules)
                        redrawn.AddRule(rule); // moves the rule, conditions and all
                    redrawn.RemoveRule(placeholder);
                    if (!targets.Contains(target))
                        targets.Add(target);
                }

                foreach (IState target in targets)
                    _parent.Disconnect(state, target);
            }
        }

        Exit ExitFor(IState target, State near)
        {
            foreach ((IState known, Exit exit) in _exits)
                if (known == target)
                    return exit;

            var created = new Exit { Position = near.Position + new Vector2(Spacing, 0f) };
            _parent.AddState(created);
            created.Rename(target.Title); // after adding: the toolkit numbers a title that repeats a sibling's
            _exits.Add((target, created));
            return created;
        }

        void RecordIncoming()
        {
            foreach (IState state in _parent.GetStates())
            {
                if (_movedSet.Contains(state))
                    continue;
                foreach (ITransition transition in state.GetOutgoingTransitions())
                {
                    if (transition.ToState is State target && _movedSet.Contains(target))
                        _incoming.Add((state, _moved.IndexOf(target)));
                }
            }
        }

        /// <summary>The transitions of <paramref name="state"/> that stay inside the selection, in the order the move keeps.</summary>
        static List<ITransition> InnerTransitions(IState state, ICollection<IState> selection) =>
            state.GetOutgoingTransitions().Where(t => t.ToState != null && selection.Contains(t.ToState)).ToList();

        void RecordBindings(List<State> selection)
        {
            var set = new HashSet<IState>(selection);
            for (int s = 0; s < selection.Count; s++)
            {
                List<ITransition> transitions = InnerTransitions(selection[s], set);
                for (int t = 0; t < transitions.Count; t++)
                {
                    for (int r = 0; r < transitions[t].RuleCount; r++)
                    {
                        if (transitions[t].GetRule(r).RootCondition is IGroupCondition root)
                            RecordBindings(root, new List<int>(), s, t, r);
                    }
                }
            }
        }

        void RecordBindings(IGroupCondition group, List<int> path, int state, int transition, int rule)
        {
            for (int i = 0; i < group.Count; i++)
            {
                ICondition condition = group.Get(i);
                var at = new List<int>(path) { i };
                switch (condition)
                {
                    case IGroupCondition nested:
                        RecordBindings(nested, at, state, transition, rule);
                        break;

                    case TicksInStateVariableCondition ticks:
                        IVariable compared = _parent.GetVariables().FirstOrDefault(v => v.ID == ticks.Value);
                        if (compared != null)
                            _bindings.Add(new Binding { State = state, Transition = transition, Rule = rule, Path = at.ToArray(), Variable = compared.Name, DataType = compared.DataType, TicksVsVariable = true });
                        break;

                    case IVariableCondition variable when variable.Variable != null:
                        _bindings.Add(new Binding
                        {
                            State = state, Transition = transition, Rule = rule, Path = at.ToArray(),
                            Variable = variable.Variable.Name, DataType = variable.Variable.DataType,
                            Operand = variable.Value, Comparison = variable.Comparison,
                        });
                        break;
                }
            }
        }

        /// <summary>The moved states inside the box, matched to the selection. The toolkit keeps their order; this checks it did.</summary>
        static List<IState> MatchMoved(StateMachineGraph inside, List<State> selection)
        {
            List<IState> states = inside.GetStates().ToList();
            bool same = states.Count == selection.Count;
            for (int i = 0; same && i < states.Count; i++)
                same = states[i].GetType() == selection[i].GetType() && (states[i] is Exit || states[i].Title == selection[i].Title);

            if (!same)
                throw new InvalidOperationException(
                    "Graph Toolkit moved the states into the sub-machine differently than the package expects, so it can't finish the move. " +
                    "Undo, and report it with your Unity version.");
            return states;
        }

        /// <summary>
        /// Each canvas has a Blackboard of its own, and the toolkit moves variable conditions without their variables.
        /// The sub-machine gets a variable of the same name and type for each, which binds to the same context value,
        /// and the conditions are pointed at it.
        /// </summary>
        void Rebind(StateMachineGraph inside, List<IState> moved)
        {
            var set = new HashSet<IState>(moved);
            foreach (Binding binding in _bindings)
            {
                IVariable variable = inside.GetVariables().FirstOrDefault(v => v.Name == binding.Variable && v.DataType == binding.DataType)
                    ?? inside.CreateVariable(binding.Variable, binding.DataType, DefaultOf(binding.DataType), VariableKind.Local);

                ITransitionRule rule = InnerTransitions(moved[binding.State], set)[binding.Transition].GetRule(binding.Rule);
                var group = (IGroupCondition)rule.RootCondition;
                for (int i = 0; i < binding.Path.Length - 1; i++)
                    group = (IGroupCondition)group.Get(binding.Path[i]);
                int index = binding.Path[binding.Path.Length - 1];
                ICondition condition = group.Get(index);

                if (binding.TicksVsVariable)
                {
                    ((TicksInStateVariableCondition)condition).Value = variable.ID;
                    continue;
                }

                group.Insert(index, Condition.CreateVariableCondition(variable, Operand(binding), binding.Comparison));
                group.Remove(condition);
            }
        }

        static object DefaultOf(Type type) => type.IsValueType ? Activator.CreateInstance(type) : null;

        /// <summary>The operand as the variable's own type: the toolkit stores an enum operand as an internal reference to its integer.</summary>
        static object Operand(Binding binding)
        {
            if (binding.DataType != null && binding.DataType.IsEnum && !(binding.Operand is Enum) && ContextValueBinding.TryGetEnumInt(binding.Operand, out int value))
                return Enum.ToObject(binding.DataType, value);
            return binding.Operand;
        }

        /// <summary>
        /// The sub-machine's Entry. With one way in, Always leads to it. With several, Entered From tells callers on the
        /// parent canvas apart, and Always leads where the first transition in went.
        /// </summary>
        void AddEntry(StateMachineGraph inside, List<IState> moved)
        {
            Rect bounds = Bounds(moved.Take(_moved.Count));
            var entry = new Entry { Position = new Vector2(bounds.xMin - Spacing, bounds.center.y) };
            inside.AddState(entry);

            int fallback = _incoming.Count > 0 ? _incoming[0].Moved : 0;
            var routed = new HashSet<(IState, int)>();
            foreach ((IState from, int target) in _incoming)
            {
                if (target == fallback || !routed.Add((from, target)))
                    continue;

                if (from is AnyState || from is Entry || from is ISubgraphState)
                {
                    _notes.Add($"'{Describe(from)} → {_moved[target].Title}' now enters the box, and lands in '{_moved[fallback].Title}': " +
                        $"Entered From can't name {(from is ISubgraphState ? "a sub-machine" : $"{from.Title}")}. Give the Entry a rule that leads to '{_moved[target].Title}'.");
                    continue;
                }

                if (_incoming.Any(i => i.From == from && i.Moved != target))
                    _notes.Add($"'{from.Title}' led to several of the moved states, so Entered From can't tell its ways in apart: it lands in '{_moved[target].Title}' or '{_moved[fallback].Title}' by rule order. Check the Entry's rules.");

                ITransition route = inside.Connect(entry, moved[target]);
                ((IGroupCondition)route.GetRule(0).RootCondition).Add(new EnteredFromCondition { Value = from.ID });
            }

            ITransition always = inside.Connect(entry, moved[fallback]);
            ((IGroupCondition)always.GetRule(0).RootCondition).Add(new AlwaysCondition());
        }

        static string Describe(IState state) => state is AnyState ? "Any State" : state.Title;

        static Rect Bounds(IEnumerable<IState> states)
        {
            bool first = true;
            var rect = new Rect();
            foreach (IState state in states)
            {
                Vector2 p = state.Position;
                if (first)
                {
                    rect = new Rect(p, Vector2.zero);
                    first = false;
                }
                else
                {
                    rect.xMin = Mathf.Min(rect.xMin, p.x);
                    rect.yMin = Mathf.Min(rect.yMin, p.y);
                    rect.xMax = Mathf.Max(rect.xMax, p.x);
                    rect.yMax = Mathf.Max(rect.yMax, p.y);
                }
            }

            return rect;
        }
    }
}
