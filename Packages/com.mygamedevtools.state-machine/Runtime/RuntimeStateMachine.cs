using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>One character's run through a <see cref="StateMachineAsset"/>.</summary>
    /// <remarks>
    /// <para>
    /// Everything heavy lives in the shared asset. A runner holds only the asset, the character's context, the
    /// active state and the ticks it and its sub-machines were entered on, so a thousand characters cost a thousand
    /// small objects.
    /// </para>
    /// <para>
    /// Each <see cref="Tick"/> first picks at most one transition, then runs the active state's
    /// <see cref="RuntimeState{TContext}.OnTick"/>. Transitions are checked from the most general to the most
    /// specific: the root Any State; then, for each sub-machine around the active state, outermost first, the
    /// conditional rules drawn from its box and its own Any State; then the active state's rules. A state always
    /// gets one <c>OnTick</c> before it can be left, so no state is ever entered and exited without running.
    /// Entry's fallback, its Always rule, is only taken when its machine or sub-machine is entered.
    /// </para>
    /// <para>
    /// A transition into a sub-machine's box continues through that sub-machine's Entry, and a transition into an
    /// Exit continues through the routes drawn from its sub-machine's box, in the same tick: the whole chain counts
    /// as one transition, and ends in a state.
    /// </para>
    /// </remarks>
    public sealed class RuntimeStateMachine<TContext> : IDrivenStateMachine where TContext : class
    {
        /// <summary>How many Entry and exit steps one transition may take before the machine gives up on a loop.</summary>
        const int MaxChainSteps = 64;

        readonly StateMachineAsset _asset;
        readonly TContext _context;
        readonly int[] _taken;
        readonly uint[] _subMachineEntered;
        readonly Hash128[] _lastTransitions;

        int _active = StateInfo.None;
        uint _enteredTick;
        bool _tickedSinceEnter;
        bool _inCallback;
        int _driverSlot = -1;
        int _lastTransitionCount;
        int _takenCount;
        int _exitingVia = StateInfo.None;

        /// <summary>The transition the chain took last, and, while a sub-machine's Entry resolves, the one that entered it.</summary>
        Hash128 _lastTaken;
        Hash128 _enteringVia;
        string _owner;
        UnityEngine.Object _debugContext;

        public RuntimeStateMachine(StateMachineAsset asset, TContext context)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            _asset = asset;
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _asset.GetTyped<TContext>(); // fail here, not on the first tick, if the asset was built for another context
            _taken = new int[Math.Max(1, asset.ConditionCount)];
            _subMachineEntered = new uint[asset.SubMachineCount];

            // A chain that doesn't loop leaves at most every sub-machine around the state and enters as many again.
            _lastTransitions = new Hash128[2 + 2 * asset.MaxDepth];
        }

        public StateMachineAsset Asset => _asset;

        public TContext Context => _context;

        public bool IsRunning => _active != StateInfo.None;

        /// <summary>The index of the active state in the asset, or <see cref="StateInfo.None"/> when not running.</summary>
        /// <remarks>Always a state, never a sub-machine: the machine is in a sub-machine by being in one of its states.</remarks>
        public int ActiveState => _active;

        /// <summary>The title of the active state, for debugging.</summary>
        public string ActiveStateName => _asset.GetStateName(_active);

        /// <summary>The tick the active state was entered on.</summary>
        public uint EnteredTick => _enteredTick;

        /// <summary>Whether the active state sits in <paramref name="subMachine"/>, directly or in a sub-machine nested inside it.</summary>
        /// <remarks>Find the index once with <see cref="StateMachineAsset.IndexOfSubMachine"/>.</remarks>
        public bool IsInSubMachine(int subMachine) => _asset.IsInSubMachine(_active, subMachine);

        /// <summary>The tick <paramref name="subMachine"/> was last entered on. Only meaningful while <see cref="IsInSubMachine"/>.</summary>
        public uint GetSubMachineEnteredTick(int subMachine) => _subMachineEntered[subMachine];

        /// <summary>Who runs this machine, for diagnostics, such as the character's name. <see cref="StateMachineHost{TContext}"/> sets it.</summary>
        public string Owner
        {
            get => _owner;
            set => _owner = value;
        }

        /// <summary>The object diagnostics point at in the console, such as the character's GameObject.</summary>
        public UnityEngine.Object DebugContext
        {
            get => _debugContext;
            set => _debugContext = value;
        }

        /// <summary>The authored transition that fired last, for live highlighting. Default before the first transition.</summary>
        internal Hash128 LastTransitionId => _lastTransitionCount > 0 ? _lastTransitions[0] : default;

        /// <summary>How many authored transitions the last transition went through: more than one when it crossed Entry or Exit nodes.</summary>
        internal int LastTransitionCount => _lastTransitionCount;

        /// <summary>One of the authored transitions the last transition went through, in the order they were taken.</summary>
        internal Hash128 GetLastTransitionId(int index) => _lastTransitions[index];

        Hash128 IDrivenStateMachine.LastTransitionId => LastTransitionId;

        int IDrivenStateMachine.LastTransitionCount => _lastTransitionCount;

        Hash128 IDrivenStateMachine.GetLastTransitionId(int index) => _lastTransitions[index];

        /// <summary>Whether <see cref="StateMachineDriver"/> is ticking this machine.</summary>
        public bool IsRegistered => _driverSlot >= 0;

        int IDrivenStateMachine.DriverSlot
        {
            get => _driverSlot;
            set => _driverSlot = value;
        }

        string IDrivenStateMachine.Name => _asset.name;

        object IDrivenStateMachine.Context => _context;

        Type IDrivenStateMachine.ContextType => typeof(TContext);

        /// <summary>
        /// Enters the initial state: Entry's first passing rule, otherwise its fallback, following sub-machines' Entries
        /// down to a state. The machine's and those sub-machines' hooks get <c>OnEnter</c>, outermost first, then the state.
        /// </summary>
        public void Start(uint tick)
        {
            if (IsRunning)
                throw new InvalidOperationException($"'{_asset.name}' is already running, in '{ActiveStateName}'.");

            BeginCallbacks();
            try
            {
                StateMachineAsset.Typed<TContext> typed = _asset.GetTyped<TContext>();
                var info = new StateInfo(tick, tick, StateInfo.None, StateInfo.None);
                BeginChain();
                if (!TryPick(typed, _asset.EntryRules, info, StateInfo.None, PickSource.Entry, 0, out RuleTarget target))
                    throw new InvalidOperationException(
                        $"'{_asset.name}' has no initial state: no Entry rule passed and Entry has no Always fallback.");

                int state = Resolve(typed, target, info, out _);
                TakeCollected(typed, info, state);

                _active = state;
                _enteredTick = tick;
                _tickedSinceEnter = false;
                var enterInfo = new StateInfo(tick, tick, StateInfo.None, StateInfo.None);
                ref readonly CompiledSubMachine own = ref _asset.SubMachines[_asset.StateSubMachines[state]];
                int[] paths = _asset.SubMachinePaths;
                for (int i = 0; i < own.PathCount; i++)
                {
                    int subMachine = paths[own.PathFirst + i];
                    _subMachineEntered[subMachine] = tick;
                    typed.Hooks[subMachine]?.OnEnter(_context, enterInfo);
                }

                typed.States[state].OnEnter(_context, enterInfo);
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>
        /// One fixed simulation step: at most one transition, then <c>OnTick</c> for the hooks of the sub-machines
        /// around the active state, outermost first, and for the active state.
        /// </summary>
        public void Tick(uint tick)
        {
            ThrowIfNotRunning();
            BeginCallbacks();
            try
            {
                StateMachineAsset.Typed<TContext> typed = _asset.GetTyped<TContext>();

                // A state that hasn't run yet can't be left: the initial state, right after Start.
                if (_tickedSinceEnter)
                {
                    var info = new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None);
                    int shownCount = _lastTransitionCount;
                    BeginChain();
                    if (TryPickTransition(typed, info, out RuleTarget target))
                    {
                        int state = Resolve(typed, target, info, out int keep);
                        TakeCollected(typed, info, state);
                        ChangeState(typed, state, tick, keep);
                    }
                    else
                    {
                        _lastTransitionCount = shownCount; // nothing was recorded, so the last transition is still the last one
                    }
                }

                ref readonly CompiledSubMachine own = ref _asset.SubMachines[_asset.StateSubMachines[_active]];
                int[] paths = _asset.SubMachinePaths;
                for (int i = 0; i < own.PathCount; i++)
                {
                    int subMachine = paths[own.PathFirst + i];
                    typed.Hooks[subMachine]?.OnTick(_context, new StateInfo(tick, _subMachineEntered[subMachine], StateInfo.None, StateInfo.None));
                }

                typed.States[_active].OnTick(_context, new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None));
                _tickedSinceEnter = true;
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>Presentation for the current frame: <c>OnFrame</c> for the sub-machines' hooks, outermost first, then the active state. Never changes state.</summary>
        public void Frame(uint tick)
        {
            if (!IsRunning)
                return;

            BeginCallbacks();
            try
            {
                StateMachineAsset.Typed<TContext> typed = _asset.GetTyped<TContext>();
                ref readonly CompiledSubMachine own = ref _asset.SubMachines[_asset.StateSubMachines[_active]];
                int[] paths = _asset.SubMachinePaths;
                for (int i = 0; i < own.PathCount; i++)
                {
                    int subMachine = paths[own.PathFirst + i];
                    typed.Hooks[subMachine]?.OnFrame(_context, new StateInfo(tick, _subMachineEntered[subMachine], StateInfo.None, StateInfo.None));
                }

                typed.States[_active].OnFrame(_context, new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None));
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>
        /// Leaves the active state with <c>OnExit</c>, its <see cref="StateInfo.Next"/> set to <see cref="StateInfo.None"/>,
        /// then the hooks of the sub-machines around it, innermost first. Does nothing when not running.
        /// </summary>
        public void Stop(uint tick)
        {
            if (!IsRunning)
                return;

            BeginCallbacks();
            try
            {
                StateMachineAsset.Typed<TContext> typed = _asset.GetTyped<TContext>();
                int active = _active;
                _active = StateInfo.None;
                typed.States[active].OnExit(_context, new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None));

                ref readonly CompiledSubMachine own = ref _asset.SubMachines[_asset.StateSubMachines[active]];
                int[] paths = _asset.SubMachinePaths;
                for (int i = own.PathCount - 1; i >= 0; i--)
                {
                    int subMachine = paths[own.PathFirst + i];
                    typed.Hooks[subMachine]?.OnExit(_context, new StateInfo(tick, _subMachineEntered[subMachine], StateInfo.None, StateInfo.None));
                }
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>Which rule set a pick reads, for overlap reports.</summary>
        enum PickSource : byte
        {
            State,
            Entry,
            AnyState,
            Edges,
            Routes,
        }

        bool TryPickTransition(StateMachineAsset.Typed<TContext> typed, in StateInfo info, out RuleTarget target)
        {
            CompiledSubMachine[] subMachines = _asset.SubMachines;
            if (TryPick(typed, subMachines[0].AnyState, info, _active, PickSource.AnyState, 0, out target))
                return true;

            ref readonly CompiledSubMachine own = ref subMachines[_asset.StateSubMachines[_active]];
            int[] paths = _asset.SubMachinePaths;
            for (int i = 1; i < own.PathCount; i++)
            {
                int subMachine = paths[own.PathFirst + i];
                ref readonly CompiledSubMachine level = ref subMachines[subMachine];
                if (level.Edges.Count > 0 && TryPick(typed, level.Edges, info, StateInfo.None, PickSource.Edges, subMachine, out target))
                    return true;
                if (level.AnyState.Count > 0 && TryPick(typed, level.AnyState, info, _active, PickSource.AnyState, subMachine, out target))
                    return true;
            }

            return TryPick(typed, _asset.StateRules(_active), info, StateInfo.None, PickSource.State, 0, out target);
        }

        /// <summary>
        /// Follows a picked target through sub-machines' Entries and exits' routes until it reaches a state. Every
        /// rule taken on the way is recorded, and its true conditions collected for <see cref="TakeCollected"/>.
        /// </summary>
        /// <param name="keep">How many of the active state's sub-machines, root first, the chain may keep: one it
        /// exits, or one it enters afresh, and everything inside it, is left and entered again.</param>
        int Resolve(StateMachineAsset.Typed<TContext> typed, RuleTarget target, in StateInfo info, out int keep)
        {
            keep = int.MaxValue;
            CompiledSubMachine[] subMachines = _asset.SubMachines;
            for (int step = 0; step < MaxChainSteps; step++)
            {
                switch (target.Kind)
                {
                    case RuleTargetKind.State:
                        return target.Index;

                    case RuleTargetKind.SubMachine:
                    {
                        int subMachine = target.Index;
                        keep = Math.Min(keep, subMachines[subMachine].Depth);
                        // Entry's rules may route by where the transition came from: the state it leaves, or the
                        // transition that entered the sub-machine, the one the chain took last.
                        var entryInfo = new StateInfo(info.Tick, info.EnteredTick, _active, StateInfo.None);
                        _enteringVia = _lastTaken;
                        bool entered;
                        try
                        {
                            entered = TryPick(typed, subMachines[subMachine].Entry, entryInfo, StateInfo.None, PickSource.Entry, subMachine, out target);
                        }
                        finally
                        {
                            _enteringVia = default;
                        }

                        if (!entered)
                            throw new InvalidOperationException(
                                $"'{_asset.name}': sub-machine '{subMachines[subMachine].Name}' was entered, but no Entry rule passed and its Entry has no Always fallback.");
                        break;
                    }

                    default:
                    {
                        int exit = target.Index;
                        int subMachine = _asset.Exits[exit].SubMachine;
                        keep = Math.Min(keep, subMachines[subMachine].Depth);
                        _exitingVia = exit;
                        bool routed;
                        try
                        {
                            routed = TryPick(typed, subMachines[subMachine].Routes, info, StateInfo.None, PickSource.Routes, subMachine, out target);
                        }
                        finally
                        {
                            _exitingVia = StateInfo.None;
                        }

                        if (!routed)
                            throw new InvalidOperationException(
                                $"'{_asset.name}': '{subMachines[subMachine].Name}' was left through Exit '{_asset.Exits[exit].Name}', " +
                                $"but no route from its box passed: give the box a transition whose only condition is Exited Via '{_asset.Exits[exit].Name}'.");
                        break;
                    }
                }
            }

            throw new InvalidOperationException(
                $"'{_asset.name}': a transition from '{_asset.GetStatePath(_active)}' went through more than {MaxChainSteps} Entry and Exit nodes " +
                "without reaching a state. Some sub-machine's Entry leads, through its exits, back into itself.");
        }

        /// <param name="guardedState">For Any State, the active state: its rules skip it unless they may re-enter it.</param>
        bool TryPick(StateMachineAsset.Typed<TContext> typed, in RuleSet set, in StateInfo info, int guardedState, PickSource source, int subMachine, out RuleTarget target)
        {
            CompiledRule[] rules = _asset.Rules;
            int end = set.First + set.Count;
            for (int i = set.First; i < end; i++)
            {
                ref readonly CompiledRule candidate = ref rules[i];
                if (candidate.Target.Kind == RuleTargetKind.State && candidate.Target.Index == guardedState && !candidate.CanTransitionToSelf)
                    continue;

                if (Evaluate(typed, candidate.Root, info))
                {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                    ReportOverlaps(typed, set, i, info, guardedState, source, subMachine);
#endif
                    target = candidate.Target;
                    Record(candidate.TransitionId);
                    Collect(typed, candidate.Root, info);
                    return true;
                }
            }

            target = set.Fallback;
            if (!set.HasFallback)
                return false;
            Record(set.FallbackTransitionId);
            return true;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>
        /// When a rule fires, checks whether a later sibling with another destination would also have passed. Creation
        /// order decided between them, and the graph shows that order nowhere, so the author is told by name, once.
        /// </summary>
        void ReportOverlaps(StateMachineAsset.Typed<TContext> typed, in RuleSet set, int winner, in StateInfo info, int guardedState, PickSource source, int subMachine)
        {
            CompiledRule[] rules = _asset.Rules;
            int end = set.First + set.Count;
            for (int i = winner + 1; i < end; i++)
            {
                ref readonly CompiledRule other = ref rules[i];
                if (other.Target.Equals(rules[winner].Target) || (other.Target.Kind == RuleTargetKind.State && other.Target.Index == guardedState && !other.CanTransitionToSelf))
                    continue;
                if (!Evaluate(typed, other.Root, info) || !_asset.MarkOverlapReported(winner, i))
                    continue;

                string from = DescribeSource(source, subMachine);
                string taken = $"{from} → {_asset.DescribeTarget(rules[winner].Target)}";
                string skipped = $"{from} → {_asset.DescribeTarget(other.Target)}";
                string owner = string.IsNullOrEmpty(_owner) ? string.Empty : $" on '{_owner}'";
                Debug.LogWarning(
                    $"[StateMachine] '{_asset.name}'{owner}: '{taken}' and '{skipped}' both passed at tick {info.Tick}. " +
                    $"Took '{taken}' (created first).",
                    _debugContext);
            }
        }

        string DescribeSource(PickSource source, int subMachine)
        {
            string name = subMachine == 0 ? null : _asset.GetSubMachineName(subMachine);
            string inside = name == null ? string.Empty : name + " › ";
            switch (source)
            {
                case PickSource.Entry: return inside + "Entry";
                case PickSource.AnyState: return inside + "Any State";
                case PickSource.Edges: return name;
                case PickSource.Routes: return $"{name} (exited via {(_exitingVia >= 0 ? _asset.Exits[_exitingVia].Name : "?")})";
                default: return _asset.GetStatePath(_active);
            }
        }
#endif

        bool Evaluate(StateMachineAsset.Typed<TContext> typed, int node, in StateInfo info)
        {
            ref readonly ConditionNode n = ref _asset.Nodes[node];
            switch (n.Kind)
            {
                case ConditionNodeKind.Condition:
                    return typed.Conditions[n.Leaf].Evaluate(_context, info);

                case ConditionNodeKind.Value:
                    return EvaluateValue(typed, n.Leaf);

                case ConditionNodeKind.TicksInState:
                {
                    ref readonly TickLeaf ticks = ref _asset.Ticks[n.Leaf];
                    if (!ticks.ReadsValue)
                        return Compare(info.TicksInState.CompareTo(ticks.Operand), ticks.Comparison);

                    // Widened, so a negative value compares as less than any number of ticks rather than wrapping.
                    long operand = typed.IntValues[ticks.ValueLeaf](_context);
                    return Compare(((long)info.TicksInState).CompareTo(operand), ticks.Comparison);
                }

                case ConditionNodeKind.TicksInSubMachine:
                {
                    ref readonly TickLeaf ticks = ref _asset.Ticks[n.Leaf];
                    uint elapsed = unchecked(info.Tick - _subMachineEntered[ticks.SubMachine]);
                    return Compare(elapsed.CompareTo(ticks.Operand), ticks.Comparison);
                }

                case ConditionNodeKind.WhenDone:
                    // Entry's rules run before any state is active: there's nothing to be done yet.
                    return _active != StateInfo.None && typed.States[_active].IsDone(_context, info);

                case ConditionNodeKind.ExitedVia:
                    return n.Leaf == _exitingVia;

                case ConditionNodeKind.EnteredFrom:
                    // While a transition resolves, the state it leaves is still the active one; on Start there's none.
                    return n.Leaf == _active;

                case ConditionNodeKind.EnteredVia:
                    return _enteringVia.isValid && _asset.EnteredVia[n.Leaf] == _enteringVia;

                case ConditionNodeKind.And:
                {
                    if (n.Count == 0)
                        return false;
                    int[] children = _asset.Children;
                    for (int i = n.First, end = n.First + n.Count; i < end; i++)
                        if (!Evaluate(typed, children[i], info))
                            return false;
                    return true;
                }

                case ConditionNodeKind.Or:
                {
                    int[] children = _asset.Children;
                    for (int i = n.First, end = n.First + n.Count; i < end; i++)
                        if (Evaluate(typed, children[i], info))
                            return true;
                    return false;
                }

                default:
                    return false;
            }
        }

        bool EvaluateValue(StateMachineAsset.Typed<TContext> typed, int leaf)
        {
            ref readonly ValueLeaf value = ref _asset.Values[leaf];
            switch (value.Kind)
            {
                case ContextValueKind.Bool:
                {
                    bool actual = typed.BoolValues[leaf](_context);
                    bool operand = value.IntOperand != 0;
                    return value.Comparison == ValueComparison.NotEqual ? actual != operand : actual == operand;
                }

                case ContextValueKind.Int:
                    return Compare(typed.IntValues[leaf](_context).CompareTo(value.IntOperand), value.Comparison);

                case ContextValueKind.Float:
                    return Compare(typed.FloatValues[leaf](_context).CompareTo(value.FloatOperand), value.Comparison);

                default:
                    return false;
            }
        }

        static bool Compare(int order, ValueComparison comparison) => comparison switch
        {
            ValueComparison.Equal => order == 0,
            ValueComparison.NotEqual => order != 0,
            ValueComparison.Less => order < 0,
            ValueComparison.LessOrEqual => order <= 0,
            ValueComparison.Greater => order > 0,
            ValueComparison.GreaterOrEqual => order >= 0,
            _ => false,
        };

        void BeginChain()
        {
            _lastTransitionCount = 0;
            _takenCount = 0;
            _lastTaken = default;
        }

        void Record(Hash128 transitionId)
        {
            _lastTaken = transitionId;
            if (_lastTransitionCount < _lastTransitions.Length)
                _lastTransitions[_lastTransitionCount++] = transitionId;
        }

        /// <summary>
        /// Runs <c>OnTaken</c> on the true conditions of every rule the transition went through. Every condition is
        /// found first and only then told, so one condition consuming input can't change which of its siblings, or
        /// which rule further along the chain, counted as true.
        /// </summary>
        void TakeCollected(StateMachineAsset.Typed<TContext> typed, in StateInfo info, int target)
        {
            var takenInfo = new StateInfo(info.Tick, info.EnteredTick, StateInfo.None, target);
            for (int i = 0; i < _takenCount; i++)
                typed.Conditions[_taken[i]].OnTaken(_context, takenInfo);
            _takenCount = 0;
        }

        /// <summary>Records the true leaves under a node that passed: every child of an And, the passing children of an Or.</summary>
        void Collect(StateMachineAsset.Typed<TContext> typed, int node, in StateInfo info)
        {
            ref readonly ConditionNode n = ref _asset.Nodes[node];
            switch (n.Kind)
            {
                case ConditionNodeKind.Condition:
                    if (_takenCount < _taken.Length)
                        _taken[_takenCount++] = n.Leaf;
                    return;

                case ConditionNodeKind.And:
                case ConditionNodeKind.Or:
                    int[] children = _asset.Children;
                    for (int i = n.First, end = n.First + n.Count; i < end; i++)
                    {
                        int child = children[i];
                        if (n.Kind == ConditionNodeKind.And || Evaluate(typed, child, info))
                            Collect(typed, child, info);
                    }

                    return;

                default:
                    return; // a plain read has nothing to consume
            }
        }

        /// <summary>
        /// Leaves the active state and the sub-machines it doesn't share with <paramref name="target"/>, innermost
        /// first, then enters the target's sub-machines, outermost first, and the target.
        /// </summary>
        void ChangeState(StateMachineAsset.Typed<TContext> typed, int target, uint tick, int keep)
        {
            int previous = _active;
            CompiledSubMachine[] subMachines = _asset.SubMachines;
            int[] paths = _asset.SubMachinePaths;
            ref readonly CompiledSubMachine from = ref subMachines[_asset.StateSubMachines[previous]];
            ref readonly CompiledSubMachine to = ref subMachines[_asset.StateSubMachines[target]];

            int shared = 0;
            int limit = Math.Min(Math.Min(from.PathCount, to.PathCount), keep);
            while (shared < limit && paths[from.PathFirst + shared] == paths[to.PathFirst + shared])
                shared++;

            typed.States[previous].OnExit(_context, new StateInfo(tick, _enteredTick, StateInfo.None, target));
            for (int i = from.PathCount - 1; i >= shared; i--)
            {
                int subMachine = paths[from.PathFirst + i];
                typed.Hooks[subMachine]?.OnExit(_context, new StateInfo(tick, _subMachineEntered[subMachine], StateInfo.None, target));
            }

            _active = target;
            _enteredTick = tick;
            _tickedSinceEnter = false;
            var enterInfo = new StateInfo(tick, tick, previous, StateInfo.None);
            for (int i = shared; i < to.PathCount; i++)
            {
                int subMachine = paths[to.PathFirst + i];
                _subMachineEntered[subMachine] = tick;
                typed.Hooks[subMachine]?.OnEnter(_context, enterInfo);
            }

            typed.States[target].OnEnter(_context, enterInfo);
        }

        void BeginCallbacks()
        {
            if (_inCallback)
                throw new InvalidOperationException(
                    $"'{_asset.name}' was started, ticked or stopped from inside one of its own callbacks. " +
                    "Change state through conditions, and leave driving the machine to its owner.");
            _inCallback = true;
        }

        void ThrowIfNotRunning()
        {
            if (!IsRunning)
                throw new InvalidOperationException($"'{_asset.name}' isn't running: call Start first.");
        }
    }
}
