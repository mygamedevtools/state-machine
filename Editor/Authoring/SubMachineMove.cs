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

        /// <summary>Anything the move couldn't keep exactly as it was, and what to check by hand. Empty when it kept everything.</summary>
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
    /// <remarks>
    /// The toolkit's move doesn't keep a state's transition order, which is their priority: it sorts a moved state's
    /// transitions by target, drops a second transition between the same two states, and appends the transitions
    /// into the box to the end of their caller's list, in an order of its own. So the mover records every order
    /// first, keeps the callers' transitions out of the move, and redraws what the move changed.
    /// </remarks>
    sealed class SubMachineMover
    {
        const float Spacing = 280f;

        readonly Unity.GraphToolkit.Editor.StateMachine _parent;
        readonly List<State> _moved;
        readonly HashSet<IState> _movedSet;
        readonly List<string> _notes = new List<string>();

        /// <summary>Per moved state, its outgoing transitions in their order.</summary>
        readonly List<List<Way>> _ways = new List<List<Way>>();

        /// <summary>Per target outside, the Exit its transitions now lead to, in the order they were made.</summary>
        readonly List<(IState Target, Exit Exit)> _exits = new List<(IState, Exit)>();

        /// <summary>
        /// Exits that only carry a second transition between the same two states through the move, which the toolkit
        /// would otherwise drop. They're removed inside once the transition is back on its target.
        /// </summary>
        readonly List<Exit> _carriers = new List<Exit>();

        /// <summary>Each state outside that leads into the moved ones, in canvas order.</summary>
        readonly List<Caller> _callers = new List<Caller>();

        /// <summary>Where the callers' transitions into the moved states wait during the move, so the toolkit leaves them alone.</summary>
        Exit _parking;

        /// <summary>Every variable condition, and Ticks In State vs Variable, on a transition that moves inside, by where it sits.</summary>
        readonly List<Binding> _bindings = new List<Binding>();

        /// <summary>One outgoing transition of a moved state.</summary>
        sealed class Way
        {
            public ITransition Original;

            /// <summary>False for a transition into Entry or Any State, which the move leaves to the toolkit.</summary>
            public bool Moves;

            /// <summary>Where it ends up, in the selection: the moved state it led to, or the Exit for its target outside.</summary>
            public State Final;

            /// <summary>Where it leads during the move: <see cref="Final"/>, or a carrier Exit when the state already leads there.</summary>
            public State During;
        }

        /// <summary>A state outside with transitions into the moved states.</summary>
        sealed class Caller
        {
            public IState From;

            /// <summary>Per transition of the caller, in order, whether it led into a moved state.</summary>
            public List<bool> LedIn;

            /// <summary>Which moved state each of its transitions into the moved states led to, in order.</summary>
            public List<int> Ways;

            /// <summary>The transitions into the box that replaced <see cref="Ways"/>, in the same order; null when they couldn't be redrawn.</summary>
            public List<ITransition> IntoBox;

            /// <summary>Entered From can name a state, but not Any State, an Entry or a box.</summary>
            public bool Nameable => !(From is AnyState) && !(From is Entry) && !(From is ISubgraphState);
        }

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

        /// <summary>A transition as it should be drawn: where it leads, and its rules in order.</summary>
        readonly struct Drawn
        {
            public readonly IState To;
            public readonly IReadOnlyList<ITransitionRule> Rules;

            public Drawn(IState to, IReadOnlyList<ITransitionRule> rules)
            {
                To = to;
                Rules = rules;
            }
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
            // Everything that can fail on the package's side happens before the first edit.
            GraphToolkitInternals.RequireSubMachineFromStates();
            RecordWays();
            RecordCallers();
            RecordBindings();

            _parent.UndoBeginRecordStateMachine($"Prepare {name}");
            try
            {
                LeadOutgoingToExits();
                ParkCallers();
            }
            finally
            {
                _parent.UndoEndRecordStateMachine();
            }

            List<State> selection = _moved.Concat(_exits.Select(e => (State)e.Exit)).Concat(_carriers).ToList();
            var before = new HashSet<IState>(_parent.GetStates());
            _parent.UndoBeginRecordStateMachine($"Move into {name}");
            try
            {
                GraphToolkitInternals.CreateSubMachineFromStates(_parent, selection, name, position);
            }
            finally
            {
                _parent.UndoEndRecordStateMachine();
            }

            IState box = _parent.GetStates().Single(s => s is ISubgraphState && !before.Contains(s));
            var inside = (StateMachineGraph)((ISubgraphState)box).GetSubgraphAsStateMachine();
            List<IState> moved = MatchMoved(inside, selection);
            List<List<Drawn>> order = InsideOrder(moved, selection);

            inside.UndoBeginRecordStateMachine($"Set up {name}");
            try
            {
                for (int i = 0; i < _exits.Count; i++)
                    ((Exit)moved[_moved.Count + i]).Rename(_exits[i].Target.Title); // the move numbers titles again
                for (int s = 0; s < _moved.Count; s++)
                    Redraw(inside, moved[s], order[s]);
                foreach (IState carrier in moved.Skip(_moved.Count + _exits.Count))
                    inside.RemoveState(carrier);
                Rebind(inside, moved);
            }
            finally
            {
                inside.UndoEndRecordStateMachine();
            }

            _parent.UndoBeginRecordStateMachine($"Route {name}");
            try
            {
                LeadCallersIntoBox(box);
                foreach ((IState target, Exit exit) in _exits)
                {
                    ITransition route = _parent.Connect(box, target);
                    ((IGroupCondition)route.GetRule(0).RootCondition).Add(new ExitedViaCondition { Value = moved[selection.IndexOf(exit)].ID });
                }
            }
            finally
            {
                _parent.UndoEndRecordStateMachine();
            }

            // Last, so Entered Via can name the callers' transitions into the box as they were finally drawn.
            inside.UndoBeginRecordStateMachine($"Enter {name}");
            try
            {
                AddEntry(inside, moved);
            }
            finally
            {
                inside.UndoEndRecordStateMachine();
            }

            return new SubMachineMove(box, inside, moved.Take(_moved.Count).ToList(), _notes);
        }

        void RecordWays()
        {
            foreach (State state in _moved)
            {
                var ways = new List<Way>();
                foreach (ITransition transition in state.GetOutgoingTransitions())
                {
                    IState target = transition.ToState;
                    ways.Add(new Way { Original = transition, Moves = target != null && !(target is Entry) && !(target is AnyState) }); // never entered, and already reported
                }

                _ways.Add(ways);
            }
        }

        void RecordCallers()
        {
            foreach (IState state in _parent.GetStates())
            {
                if (_movedSet.Contains(state))
                    continue;

                var ledIn = new List<bool>();
                var ways = new List<int>();
                foreach (ITransition transition in state.GetOutgoingTransitions())
                {
                    bool into = transition.ToState is State target && _movedSet.Contains(target);
                    ledIn.Add(into);
                    if (into)
                        ways.Add(_moved.IndexOf((State)transition.ToState));
                }

                if (ways.Count > 0)
                    _callers.Add(new Caller { From = state, LedIn = ledIn, Ways = ways });
            }
        }

        /// <summary>
        /// Each transition from a moved state to one outside is redrawn to an Exit for its target, rules and all, so
        /// it moves inside with the states and keeps firing from the state it was drawn from. The box then routes
        /// each Exit to its target. Left to the toolkit, these transitions would attach to the box and fire from
        /// every state inside. A second transition to the same state, or to the same Exit, is carried through the
        /// move on an Exit of its own, which the toolkit keeps.
        /// </summary>
        void LeadOutgoingToExits()
        {
            for (int s = 0; s < _moved.Count; s++)
            {
                State state = _moved[s];
                var led = new HashSet<IState>();
                var drawn = new List<Drawn>();
                foreach (Way way in _ways[s])
                {
                    List<ITransitionRule> rules = way.Original.GetRules().ToList();
                    if (!way.Moves)
                    {
                        drawn.Add(new Drawn(way.Original.ToState, rules));
                        continue;
                    }

                    IState target = way.Original.ToState;
                    way.Final = _movedSet.Contains(target) ? (State)target : ExitFor(target, state);
                    way.During = led.Add(way.Final) ? way.Final : Carrier(state);
                    drawn.Add(new Drawn(way.During, rules));
                }

                Redraw(_parent, state, drawn);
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

        Exit Carrier(State near)
        {
            var carrier = new Exit { Position = near.Position + new Vector2(Spacing, Spacing * 0.5f) };
            _parent.AddState(carrier);
            _carriers.Add(carrier);
            return carrier;
        }

        void RecordBindings()
        {
            for (int s = 0; s < _moved.Count; s++)
            {
                List<Way> ways = _ways[s].Where(w => w.Moves).ToList();
                for (int t = 0; t < ways.Count; t++)
                {
                    ITransition transition = ways[t].Original;
                    for (int r = 0; r < transition.RuleCount; r++)
                    {
                        if (transition.GetRule(r).RootCondition is IGroupCondition root)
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

        const string MovedDifferently =
            "Graph Toolkit moved the states into the sub-machine differently than the package expects, so it can't finish the move. " +
            "Undo, and report it with your Unity version.";

        /// <summary>The moved states inside the box, matched to the selection. The toolkit keeps their order; this checks it did.</summary>
        static List<IState> MatchMoved(StateMachineGraph inside, List<State> selection)
        {
            List<IState> states = inside.GetStates().ToList();
            bool same = states.Count == selection.Count;
            for (int i = 0; same && i < states.Count; i++)
                same = states[i].GetType() == selection[i].GetType() && (states[i] is Exit || states[i].Title == selection[i].Title);

            if (!same)
                throw new InvalidOperationException(MovedDifferently);
            return states;
        }

        /// <summary>
        /// Each moved state's transitions inside, in the order they had: the move left one transition per target,
        /// sorted by target, and this checks it did before anything inside changes.
        /// </summary>
        List<List<Drawn>> InsideOrder(List<IState> moved, List<State> selection)
        {
            var order = new List<List<Drawn>>();
            for (int s = 0; s < _moved.Count; s++)
            {
                List<ITransition> inside = moved[s].GetOutgoingTransitions().ToList();
                List<Way> ways = _ways[s].Where(w => w.Moves).ToList();
                if (inside.Count != ways.Count)
                    throw new InvalidOperationException(MovedDifferently);

                var drawn = new List<Drawn>();
                foreach (Way way in ways)
                {
                    IState during = moved[selection.IndexOf(way.During)];
                    List<ITransition> carried = inside.Where(t => t.ToState == during).ToList();
                    if (carried.Count != 1)
                        throw new InvalidOperationException(MovedDifferently);
                    drawn.Add(new Drawn(moved[selection.IndexOf(way.Final)], carried[0].GetRules().ToList()));
                }

                order.Add(drawn);
            }

            return order;
        }

        /// <summary>
        /// Leads each caller's transitions into the moved states to a parking Exit, in place, rules and all. Left to
        /// the toolkit, they'd be appended to the caller's list in an order of its own, which can't be undone by
        /// matching: the transitions it draws into the box have new rules.
        /// </summary>
        void ParkCallers()
        {
            if (_callers.Count == 0)
                return;

            _parking = new Exit();
            _parent.AddState(_parking);
            foreach (Caller caller in _callers)
            {
                List<ITransition> current = caller.From.GetOutgoingTransitions().ToList();
                Redraw(_parent, caller.From, current.Select((t, i) => new Drawn(caller.LedIn[i] ? _parking : t.ToState, t.GetRules().ToList())).ToList());
            }
        }

        /// <summary>
        /// Leads each parked transition into the box, where the transition to the moved state was, so a caller tries
        /// its ways in the order it did, and records which transition into the box is which way in.
        /// </summary>
        void LeadCallersIntoBox(IState box)
        {
            if (_parking == null)
                return;

            foreach (Caller caller in _callers)
            {
                IState from = caller.From;
                List<ITransition> current = from.GetOutgoingTransitions().ToList();
                bool same = current.Count == caller.LedIn.Count;
                for (int i = 0; same && i < current.Count; i++)
                    same = (current[i].ToState == _parking) == caller.LedIn[i];
                if (!same)
                {
                    _notes.Add($"'{Describe(from)}' has a different set of transitions after the move than before, so they weren't all led into the box. Check its transitions, and where the Entry of the box leads each of them.");
                    continue;
                }

                Redraw(_parent, from, current.Select(t => new Drawn(t.ToState == _parking ? box : t.ToState, t.GetRules().ToList())).ToList());
                caller.IntoBox = from.GetOutgoingTransitions().Where(t => t.ToState == box).ToList(); // redrawn transitions are new ones
            }

            _parent.RemoveState(_parking);
        }

        /// <summary>
        /// Redraws the transitions of <paramref name="from"/> so they come in the order of <paramref name="wanted"/>,
        /// each with its rules. Every rule in <paramref name="wanted"/> must be on one of its transitions.
        /// </summary>
        /// <remarks>
        /// Graph Toolkit only appends a transition, and its Disconnect removes every transition between the two
        /// states, so everything from the first transition out of place is redrawn: the rules are parked on a
        /// transition to a temporary Exit, the old transitions go, and new ones are drawn in order. The rules move,
        /// so they keep their conditions and IDs. The transitions get new IDs.
        /// </remarks>
        static void Redraw(Unity.GraphToolkit.Editor.StateMachine canvas, IState from, IReadOnlyList<Drawn> wanted)
        {
            List<ITransition> current = from.GetOutgoingTransitions().ToList();
            int keep = 0;
            while (keep < current.Count && keep < wanted.Count && current[keep].ToState == wanted[keep].To && SameRules(current[keep], wanted[keep].Rules))
                keep++;
            if (keep == current.Count && keep == wanted.Count)
                return;

            // A transition that stays can't share its target with one redrawn: the redraw disconnects that pair.
            while (keep > 0)
            {
                var redrawn = new HashSet<IState>(current.Skip(keep).Select(t => t.ToState));
                int shared = current.FindIndex(0, keep, t => redrawn.Contains(t.ToState));
                if (shared < 0)
                    break;
                keep = shared;
            }

            var holder = new Exit();
            canvas.AddState(holder);
            ITransition parked = canvas.Connect(from, holder); // its own first rule stays, so it's never emptied
            foreach (ITransition transition in current.Skip(keep))
                transition.AddRule(); // the toolkit won't move a transition's last rule; the transition goes anyway
            foreach (Drawn drawn in wanted.Skip(keep))
                foreach (ITransitionRule rule in drawn.Rules)
                    parked.AddRule(rule);
            foreach (IState to in current.Skip(keep).Select(t => t.ToState).Distinct().ToList())
                canvas.Disconnect(from, to);

            List<ITransitionRule> rules = parked.GetRules().Skip(1).ToList();
            int next = 0;
            foreach (Drawn drawn in wanted.Skip(keep))
            {
                ITransition transition = canvas.Connect(from, drawn.To);
                ITransitionRule placeholder = transition.GetRule(0);
                for (int i = 0; i < drawn.Rules.Count; i++)
                    transition.AddRule(rules[next++]);
                if (drawn.Rules.Count > 0)
                    transition.RemoveRule(placeholder);
            }

            canvas.RemoveState(holder);
        }

        static bool SameRules(ITransition transition, IReadOnlyList<ITransitionRule> rules)
        {
            if (transition.RuleCount != rules.Count)
                return false;
            for (int i = 0; i < rules.Count; i++)
                if (!transition.GetRule(i).ID.Equals(rules[i].ID))
                    return false;
            return true;
        }

        /// <summary>
        /// Each canvas has a Blackboard of its own, and the toolkit moves variable conditions without their variables.
        /// The sub-machine gets a variable of the same name and type for each, which binds to the same context value,
        /// and the conditions are pointed at it. It runs once each moved state's transitions are back in their order,
        /// so a transition is where it was recorded.
        /// </summary>
        void Rebind(StateMachineGraph inside, List<IState> moved)
        {
            foreach (Binding binding in _bindings)
            {
                IVariable variable = inside.GetVariables().FirstOrDefault(v => v.Name == binding.Variable && v.DataType == binding.DataType)
                    ?? inside.CreateVariable(binding.Variable, binding.DataType, DefaultOf(binding.DataType), VariableKind.Local);

                ITransitionRule rule = moved[binding.State].GetOutgoingTransitions().ElementAt(binding.Transition).GetRule(binding.Rule);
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
        /// The sub-machine's Entry. Always leads where the first way in went. A caller whose ways in all led to one
        /// other state is routed there with Entered From. Each way in Entered From can't tell apart, such as one of
        /// a caller's several ways to different states, or one from Any State or a box, is routed with Entered Via.
        /// </summary>
        /// <remarks>
        /// Every route is exact, so their order only matters for Any State: it fires while some state outside is
        /// active, which an Entered From route would also match. Entered Via routes come first, and Any State gets
        /// one even to the Always state whenever there are Entered From routes.
        /// </remarks>
        void AddEntry(StateMachineGraph inside, List<IState> moved)
        {
            Rect bounds = Bounds(moved.Take(_moved.Count));
            var entry = new Entry { Position = new Vector2(bounds.xMin - Spacing, bounds.center.y) };
            inside.AddState(entry);

            int fallback = _callers.Count > 0 ? _callers[0].Ways[0] : 0;
            var byFrom = new List<(IState From, int Moved)>();
            var byWay = new List<(ITransition Way, int Moved)>();
            var anyState = new List<(ITransition Way, int Moved)>();
            foreach (Caller caller in _callers)
            {
                int[] targets = caller.Ways.Distinct().ToArray();
                if (caller.Nameable && targets.Length == 1)
                {
                    if (targets[0] != fallback)
                        byFrom.Add((caller.From, targets[0]));
                    continue;
                }

                if (caller.IntoBox == null)
                {
                    // The ways in couldn't be led into the box; LeadCallersIntoBox noted it.
                    foreach (int target in targets.Where(t => t != fallback))
                        _notes.Add($"'{Describe(caller.From)} → {_moved[target].Title}' now enters the box, which can't tell it apart from the other ways in. Give the Entry an Entered Via rule that leads to '{_moved[target].Title}'.");
                    continue;
                }

                for (int i = 0; i < caller.Ways.Count; i++)
                {
                    if (caller.From is AnyState)
                        anyState.Add((caller.IntoBox[i], caller.Ways[i]));
                    else if (caller.Ways[i] != fallback)
                        byWay.Add((caller.IntoBox[i], caller.Ways[i]));
                }
            }

            foreach ((ITransition way, int target) in anyState)
            {
                if (target != fallback || byFrom.Count > 0)
                    Route(new EnteredViaCondition { Value = way.ID }, target);
            }

            foreach ((ITransition way, int target) in byWay)
                Route(new EnteredViaCondition { Value = way.ID }, target);
            foreach ((IState from, int target) in byFrom)
                Route(new EnteredFromCondition { Value = from.ID }, target);

            ITransition always = inside.Connect(entry, moved[fallback]);
            ((IGroupCondition)always.GetRule(0).RootCondition).Add(new AlwaysCondition());

            void Route(ICondition condition, int target)
            {
                ITransition route = inside.Connect(entry, moved[target]);
                ((IGroupCondition)route.GetRule(0).RootCondition).Add(condition);
            }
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
