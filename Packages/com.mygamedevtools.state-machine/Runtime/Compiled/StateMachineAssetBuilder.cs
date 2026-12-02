using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>Where a rule is drawn from: a state, or the Entry, Any State or box of a sub-machine.</summary>
    internal readonly struct RuleSource
    {
        public enum SourceKind : byte
        {
            State,
            Entry,
            AnyState,

            /// <summary>The sub-machine's box, on its parent's canvas.</summary>
            SubMachine,
        }

        public readonly SourceKind Kind;
        public readonly int Index;

        RuleSource(SourceKind kind, int index)
        {
            Kind = kind;
            Index = index;
        }

        public static RuleSource State(int index) => new RuleSource(SourceKind.State, index);
        public static RuleSource EntryOf(int subMachine) => new RuleSource(SourceKind.Entry, subMachine);
        public static RuleSource AnyStateOf(int subMachine) => new RuleSource(SourceKind.AnyState, subMachine);
        public static RuleSource SubMachine(int subMachine) => new RuleSource(SourceKind.SubMachine, subMachine);
    }

    /// <summary>Assembles a <see cref="StateMachineAsset"/>. Used by the importer, and by tests to build machines without a graph.</summary>
    /// <remarks>
    /// Rules are added in evaluation order. Entry's fallback is stored apart from its conditional rules and is only
    /// taken when none of them passes, whatever order it was added in; nothing else has one. A sub-machine's exit
    /// routes are checked with the ones that test something besides Exited Via first, so an exit's plain route,
    /// Exited Via alone, is its default wherever it was drawn. The root machine is sub-machine <see cref="Root"/>;
    /// <see cref="AddSubMachine"/> nests others inside it.
    /// </remarks>
    internal sealed class StateMachineAssetBuilder
    {
        /// <summary>Pass as a rule's source to add a root Any State rule.</summary>
        public const int AnyState = -2;

        /// <summary>Pass as a rule's source to add a root Entry rule.</summary>
        public const int Entry = -3;

        /// <summary>The root machine's sub-machine index.</summary>
        public const int Root = 0;

        sealed class RuleList
        {
            public readonly List<CompiledRule> Rules = new List<CompiledRule>();
            public RuleTarget Fallback = RuleTarget.None;
            public Hash128 FallbackId;
        }

        sealed class SubMachineData
        {
            public string Name;
            public Hash128 StateId;
            public int Parent;
            public int Depth;
            public RuntimeState Hooks;
            public readonly RuleList Entry = new RuleList();
            public readonly RuleList AnyState = new RuleList();
            public readonly RuleList Edges = new RuleList();
            public readonly RuleList Routes = new RuleList();
        }

        readonly List<string> _stateNames = new List<string>();
        readonly List<Hash128> _stateIds = new List<Hash128>();
        readonly List<RuntimeState> _states = new List<RuntimeState>();
        readonly List<int> _stateSubMachines = new List<int>();
        readonly List<RuleList> _stateRules = new List<RuleList>();
        readonly List<SubMachineData> _subMachines = new List<SubMachineData> { new SubMachineData { Name = string.Empty, Parent = StateInfo.None } };
        readonly List<CompiledExit> _exits = new List<CompiledExit>();
        readonly List<ConditionNode> _nodes = new List<ConditionNode>();
        readonly List<int> _children = new List<int>();
        readonly List<RuntimeCondition> _conditions = new List<RuntimeCondition>();
        readonly List<ValueLeaf> _values = new List<ValueLeaf>();
        readonly List<TickLeaf> _ticks = new List<TickLeaf>();
        readonly List<Hash128> _enteredVia = new List<Hash128>();

        public Hash128 GraphId { get; set; }

        /// <summary>The context's values, which value leaves bind to by name at runtime.</summary>
        public ContextValues Values { get; set; }

        public int AddState(string name, RuntimeState state, Hash128 id = default, int subMachine = Root)
        {
            CheckSubMachine(subMachine, nameof(subMachine));
            _stateNames.Add(name);
            _stateIds.Add(id);
            _states.Add(state ?? throw new ArgumentNullException(nameof(state)));
            _stateSubMachines.Add(subMachine);
            _stateRules.Add(new RuleList());
            return _states.Count - 1;
        }

        /// <summary>A sub-machine nested in <paramref name="parent"/>, shown there as a box with ID <paramref name="stateId"/>. Returns its index.</summary>
        public int AddSubMachine(string name, int parent = Root, Hash128 stateId = default)
        {
            CheckSubMachine(parent, nameof(parent));
            _subMachines.Add(new SubMachineData { Name = name ?? string.Empty, StateId = stateId, Parent = parent, Depth = _subMachines[parent].Depth + 1 });
            return _subMachines.Count - 1;
        }

        /// <summary>The runtime state whose callbacks run as the sub-machine (or, for <see cref="Root"/>, the whole machine) is entered, ticked and left.</summary>
        public void SetHooks(int subMachine, RuntimeState hooks)
        {
            CheckSubMachine(subMachine, nameof(subMachine));
            _subMachines[subMachine].Hooks = hooks;
        }

        /// <summary>A named exit inside <paramref name="subMachine"/>. Returns its index, which rules target and Exited Via leaves name.</summary>
        public int AddExit(int subMachine, string name)
        {
            CheckSubMachine(subMachine, nameof(subMachine));
            if (subMachine == Root)
                throw new ArgumentException("The root machine has nothing to exit to.", nameof(subMachine));
            _exits.Add(new CompiledExit { Name = name, SubMachine = subMachine });
            return _exits.Count - 1;
        }

        /// <summary>A condition leaf. Returns its node index.</summary>
        public int Condition(RuntimeCondition condition)
        {
            _conditions.Add(condition ?? throw new ArgumentNullException(nameof(condition)));
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.Condition, Leaf = _conditions.Count - 1 });
            return _nodes.Count - 1;
        }

        /// <summary>A value leaf: the named context value compared with an operand. Returns its node index.</summary>
        public int Value(string name, ContextValueKind kind, ValueComparison comparison, int intOperand = 0, float floatOperand = 0f)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("A value leaf needs the name of the value it reads.", nameof(name));
            _values.Add(new ValueLeaf { Name = name, Kind = kind, Comparison = comparison, IntOperand = intOperand, FloatOperand = floatOperand });
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.Value, Leaf = _values.Count - 1 });
            return _nodes.Count - 1;
        }

        /// <summary>A Ticks In State leaf: how many ticks the active state has run, compared with <paramref name="operand"/>. Returns its node index.</summary>
        public int TicksInState(ValueComparison comparison, uint operand)
        {
            _ticks.Add(new TickLeaf { Comparison = comparison, Operand = operand });
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.TicksInState, Leaf = _ticks.Count - 1 });
            return _nodes.Count - 1;
        }

        /// <summary>
        /// A Ticks In State leaf compared with the int context value named <paramref name="valueName"/>, read on every
        /// evaluation. Returns its node index.
        /// </summary>
        public int TicksInState(ValueComparison comparison, string valueName)
        {
            if (string.IsNullOrEmpty(valueName))
                throw new ArgumentException("A Ticks In State leaf that reads a value needs that value's name.", nameof(valueName));
            _values.Add(new ValueLeaf { Name = valueName, Kind = ContextValueKind.Int });
            _ticks.Add(new TickLeaf { Comparison = comparison, ReadsValue = true, ValueLeaf = _values.Count - 1 });
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.TicksInState, Leaf = _ticks.Count - 1 });
            return _nodes.Count - 1;
        }

        /// <summary>A Ticks In Sub-Machine leaf: how many ticks <paramref name="subMachine"/> has been active, compared with <paramref name="operand"/>.</summary>
        public int TicksInSubMachine(ValueComparison comparison, uint operand, int subMachine)
        {
            CheckSubMachine(subMachine, nameof(subMachine));
            _ticks.Add(new TickLeaf { Comparison = comparison, Operand = operand, SubMachine = subMachine });
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.TicksInSubMachine, Leaf = _ticks.Count - 1 });
            return _nodes.Count - 1;
        }

        /// <summary>A When Done leaf: passes once the active state's <c>IsDone</c> does. Returns its node index.</summary>
        public int WhenDone()
        {
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.WhenDone });
            return _nodes.Count - 1;
        }

        /// <summary>An Exited Via leaf: passes while its sub-machine is being left through <paramref name="exit"/>.</summary>
        public int ExitedVia(int exit)
        {
            if (exit < 0 || exit >= _exits.Count)
                throw new ArgumentOutOfRangeException(nameof(exit), exit, $"No exit with index {exit}.");
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.ExitedVia, Leaf = exit });
            return _nodes.Count - 1;
        }

        /// <summary>An Entered From leaf, for a sub-machine's Entry: passes when the transition entering it left <paramref name="state"/>.</summary>
        public int EnteredFrom(int state)
        {
            if (state < 0 || state >= _states.Count)
                throw new ArgumentOutOfRangeException(nameof(state), state, $"No state with index {state}.");
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.EnteredFrom, Leaf = state });
            return _nodes.Count - 1;
        }

        /// <summary>
        /// An Entered Via leaf, for a sub-machine's Entry: passes when the sub-machine is entered through the rule, or
        /// fallback, added with <paramref name="transitionId"/>.
        /// </summary>
        public int EnteredVia(Hash128 transitionId)
        {
            if (!transitionId.isValid)
                throw new ArgumentException("An Entered Via leaf needs the ID of the transition it names.", nameof(transitionId));
            _enteredVia.Add(transitionId);
            _nodes.Add(new ConditionNode { Kind = ConditionNodeKind.EnteredVia, Leaf = _enteredVia.Count - 1 });
            return _nodes.Count - 1;
        }

        /// <summary>A group that passes when all of its children pass. An empty group never passes.</summary>
        public int And(params int[] children) => Group(ConditionNodeKind.And, children);

        /// <summary>A group that passes when any of its children passes. An empty group never passes.</summary>
        public int Or(params int[] children) => Group(ConditionNodeKind.Or, children);

        int Group(ConditionNodeKind kind, int[] children)
        {
            foreach (int child in children)
                CheckNode(child);

            int first = _children.Count;
            _children.AddRange(children);
            _nodes.Add(new ConditionNode { Kind = kind, First = first, Count = children.Length });
            return _nodes.Count - 1;
        }

        /// <summary>A conditional rule from <paramref name="from"/> (a state, <see cref="AnyState"/> or <see cref="Entry"/>) to a state.</summary>
        public void AddRule(int from, int to, int root, bool canTransitionToSelf = false, Hash128 transitionId = default) =>
            AddRule(Source(from), RuleTarget.State(to), root, canTransitionToSelf, transitionId);

        /// <summary>
        /// A conditional rule. A rule from a sub-machine's box that contains an Exited Via leaf is one of its exit
        /// routes, checked only when one of its exits is reached; any other is checked while the sub-machine is active.
        /// </summary>
        public void AddRule(RuleSource from, RuleTarget to, int root, bool canTransitionToSelf = false, Hash128 transitionId = default)
        {
            CheckTarget(from, to);
            CheckNode(root);
            if (from.Kind != RuleSource.SourceKind.SubMachine && Contains(root, ConditionNodeKind.ExitedVia))
                throw new ArgumentException("Exited Via only works on a rule drawn from a sub-machine's box.", nameof(root));
            if (from.Kind == RuleSource.SourceKind.Entry && Contains(root, ConditionNodeKind.WhenDone))
                throw new ArgumentException("Entry can't use When Done: no state inside has run yet.", nameof(root));
            if (from.Kind == RuleSource.SourceKind.SubMachine && Contains(root, ConditionNodeKind.WhenDone))
                throw new ArgumentException("A sub-machine's box can't use When Done: it would fire when any state inside finishes. Lead its states to an Exit instead.", nameof(root));
            if (from.Kind != RuleSource.SourceKind.Entry && Contains(root, ConditionNodeKind.EnteredFrom))
                throw new ArgumentException("Entered From only works on a sub-machine's Entry: it names the state the transition into the sub-machine left.", nameof(root));
            if (from.Kind != RuleSource.SourceKind.Entry && Contains(root, ConditionNodeKind.EnteredVia))
                throw new ArgumentException("Entered Via only works on a sub-machine's Entry: it names a transition into the sub-machine.", nameof(root));

            RuleList list = from.Kind == RuleSource.SourceKind.SubMachine && Contains(root, ConditionNodeKind.ExitedVia)
                ? _subMachines[from.Index].Routes
                : ListOf(from);
            list.Rules.Add(new CompiledRule { Target = to, Root = root, CanTransitionToSelf = canTransitionToSelf, TransitionId = transitionId });
        }

        /// <summary>
        /// The state the machine starts in when none of Entry's conditional rules passes. Only Entry has a fallback
        /// among these sources: on a state it would be taken on the first tick, so the state would never last.
        /// </summary>
        public void SetFallback(int from, int to, Hash128 transitionId = default) =>
            SetFallback(Source(from), RuleTarget.State(to), transitionId);

        /// <summary>
        /// Where a machine's or sub-machine's Entry (<see cref="RuleSource.EntryOf"/>) goes when none of its
        /// conditional rules passes. Nothing else has a fallback.
        /// </summary>
        public void SetFallback(RuleSource from, RuleTarget to, Hash128 transitionId = default)
        {
            CheckTarget(from, to);
            if (from.Kind == RuleSource.SourceKind.SubMachine)
                throw new ArgumentException("A sub-machine's box has no fallback: route each of its exits with a rule whose only condition is Exited Via.", nameof(from));
            if (from.Kind != RuleSource.SourceKind.Entry)
                throw new ArgumentException("Only Entry has a fallback. To leave a state when it finishes, add a When Done rule.", nameof(from));

            RuleList list = ListOf(from);
            list.Fallback = to;
            list.FallbackId = transitionId;
        }

        public StateMachineAsset Build(string name = null)
        {
            var rules = new List<CompiledRule>();
            var stateRules = new RuleSet[_states.Count];
            for (int i = 0; i < stateRules.Length; i++)
                stateRules[i] = Flatten(_stateRules[i], rules);

            var subMachines = new CompiledSubMachine[_subMachines.Count];
            var paths = new List<int>();
            var hooks = new RuntimeState[_subMachines.Count];
            var path = new List<int>();
            for (int i = 0; i < subMachines.Length; i++)
            {
                SubMachineData data = _subMachines[i];
                path.Clear();
                for (int m = i; m != StateInfo.None; m = _subMachines[m].Parent)
                    path.Insert(0, m);

                subMachines[i] = new CompiledSubMachine
                {
                    Name = data.Name,
                    StateId = data.StateId,
                    Parent = data.Parent,
                    PathFirst = paths.Count,
                    PathCount = path.Count,
                    Entry = Flatten(data.Entry, rules),
                    AnyState = Flatten(data.AnyState, rules),
                    Edges = Flatten(data.Edges, rules),
                    Routes = Flatten(PlainRoutesLast(data.Routes), rules),
                };
                paths.AddRange(path);
                hooks[i] = data.Hooks;
            }

            var asset = ScriptableObject.CreateInstance<StateMachineAsset>();
            if (name != null)
                asset.name = name;
            asset.Initialize(
                GraphId, _stateNames.ToArray(), _stateIds.ToArray(), _states.ToArray(), _stateSubMachines.ToArray(),
                stateRules, subMachines, paths.ToArray(), hooks, _exits.ToArray(),
                rules.ToArray(), _nodes.ToArray(), _children.ToArray(), _conditions.ToArray(),
                _values.ToArray(), Values, _ticks.ToArray(), _enteredVia.ToArray());
            return asset;
        }

        static RuleSet Flatten(RuleList source, List<CompiledRule> into)
        {
            var set = new RuleSet { First = into.Count, Count = source.Rules.Count, Fallback = source.Fallback, FallbackTransitionId = source.FallbackId };
            into.AddRange(source.Rules);
            return set;
        }

        /// <summary>The routes testing something besides Exited Via, then the plain ones, each group in the order added.</summary>
        RuleList PlainRoutesLast(RuleList routes)
        {
            var ordered = new RuleList();
            ordered.Rules.AddRange(routes.Rules.FindAll(r => !IsPlainRoute(r.Root)));
            ordered.Rules.AddRange(routes.Rules.FindAll(r => IsPlainRoute(r.Root)));
            return ordered;
        }

        bool IsPlainRoute(int root) => PlainRouteExit(root) != StateInfo.None;

        /// <summary>
        /// The exit a route's condition names when it's Exited Via alone, sure to pass when that exit is reached;
        /// otherwise <see cref="StateInfo.None"/>.
        /// </summary>
        internal int PlainRouteExit(int root)
        {
            ConditionNode n = _nodes[root];
            while ((n.Kind == ConditionNodeKind.And || n.Kind == ConditionNodeKind.Or) && n.Count == 1)
                n = _nodes[_children[n.First]];
            return n.Kind == ConditionNodeKind.ExitedVia ? n.Leaf : StateInfo.None;
        }

        static RuleSource Source(int from) => from switch
        {
            AnyState => RuleSource.AnyStateOf(Root),
            Entry => RuleSource.EntryOf(Root),
            _ => RuleSource.State(from),
        };

        RuleList ListOf(RuleSource from)
        {
            switch (from.Kind)
            {
                case RuleSource.SourceKind.State:
                    CheckState(from.Index, nameof(from));
                    return _stateRules[from.Index];
                case RuleSource.SourceKind.Entry:
                    CheckSubMachine(from.Index, nameof(from));
                    return _subMachines[from.Index].Entry;
                case RuleSource.SourceKind.AnyState:
                    CheckSubMachine(from.Index, nameof(from));
                    return _subMachines[from.Index].AnyState;
                default:
                    CheckSubMachine(from.Index, nameof(from));
                    if (from.Index == Root)
                        throw new ArgumentException("The root machine has no box to draw rules from.", nameof(from));
                    return _subMachines[from.Index].Edges;
            }
        }

        /// <summary>The sub-machine whose canvas a rule from <paramref name="from"/> is drawn on: the only one whose states, boxes and exits it can lead to.</summary>
        int CanvasOf(RuleSource from)
        {
            switch (from.Kind)
            {
                case RuleSource.SourceKind.State:
                    CheckState(from.Index, nameof(from));
                    return _stateSubMachines[from.Index];
                case RuleSource.SourceKind.SubMachine:
                    CheckSubMachine(from.Index, nameof(from));
                    if (from.Index == Root)
                        throw new ArgumentException("The root machine has no box to draw rules from.", nameof(from));
                    return _subMachines[from.Index].Parent;
                default:
                    CheckSubMachine(from.Index, nameof(from));
                    return from.Index;
            }
        }

        void CheckTarget(RuleSource from, RuleTarget to)
        {
            int canvas = CanvasOf(from);
            int targetCanvas;
            switch (to.Kind)
            {
                case RuleTargetKind.State:
                    CheckState(to.Index, nameof(to));
                    targetCanvas = _stateSubMachines[to.Index];
                    break;
                case RuleTargetKind.SubMachine:
                    CheckSubMachine(to.Index, nameof(to));
                    if (to.Index == Root)
                        throw new ArgumentException("The root machine can't be the target of a rule.", nameof(to));
                    targetCanvas = _subMachines[to.Index].Parent;
                    break;
                default:
                    if (to.Index < 0 || to.Index >= _exits.Count)
                        throw new ArgumentOutOfRangeException(nameof(to), to.Index, $"No exit with index {to.Index}.");
                    targetCanvas = _exits[to.Index].SubMachine;
                    if (from.Kind == RuleSource.SourceKind.Entry)
                        throw new ArgumentException("Entry can't lead straight to an exit: the sub-machine would be left as soon as it's entered.", nameof(to));
                    break;
            }

            if (targetCanvas != canvas)
                throw new ArgumentException($"A rule drawn in sub-machine {canvas} can't lead to {to}, which is in sub-machine {targetCanvas}.", nameof(to));
        }

        bool Contains(int node, ConditionNodeKind kind)
        {
            ConditionNode n = _nodes[node];
            if (n.Kind == kind)
                return true;
            if (n.Kind != ConditionNodeKind.And && n.Kind != ConditionNodeKind.Or)
                return false;
            for (int i = n.First, end = n.First + n.Count; i < end; i++)
                if (Contains(_children[i], kind))
                    return true;
            return false;
        }

        void CheckState(int index, string parameter)
        {
            if (index < 0 || index >= _states.Count)
                throw new ArgumentOutOfRangeException(parameter, index, $"No state with index {index}.");
        }

        void CheckSubMachine(int index, string parameter)
        {
            if (index < 0 || index >= _subMachines.Count)
                throw new ArgumentOutOfRangeException(parameter, index, $"No sub-machine with index {index}.");
        }

        void CheckNode(int index)
        {
            if (index < 0 || index >= _nodes.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"No condition node with index {index}.");
        }
    }
}
