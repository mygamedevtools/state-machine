using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>One character's run through a <see cref="StateMachineAsset"/>.</summary>
    /// <remarks>
    /// <para>
    /// Everything heavy lives in the shared asset. A runner holds only the asset, the character's context, the
    /// active state and the tick it was entered on, so a thousand characters cost a thousand small objects.
    /// </para>
    /// <para>
    /// Each <see cref="Tick"/> first picks at most one transition, then runs the active state's
    /// <see cref="RuntimeState{TContext}.OnTick"/>. Transitions are checked in this order: Any State's rules, then
    /// the active state's rules. A state always gets one <c>OnTick</c> before it can be left, so no state is ever
    /// entered and exited without running. Entry's fallback, its Always rule, is only ever taken at
    /// <see cref="Start"/>.
    /// </para>
    /// </remarks>
    public sealed class RuntimeStateMachine<TContext> : IDrivenStateMachine where TContext : class
    {
        readonly StateMachineAsset _asset;
        readonly TContext _context;
        readonly int[] _taken;

        int _active = StateInfo.None;
        uint _enteredTick;
        bool _tickedSinceEnter;
        bool _inCallback;
        int _driverSlot = -1;
        Hash128 _lastTransitionId;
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
        }

        public StateMachineAsset Asset => _asset;

        public TContext Context => _context;

        public bool IsRunning => _active != StateInfo.None;

        /// <summary>The index of the active state in the asset, or <see cref="StateInfo.None"/> when not running.</summary>
        public int ActiveState => _active;

        /// <summary>The title of the active state, for debugging.</summary>
        public string ActiveStateName => _asset.GetStateName(_active);

        /// <summary>The tick the active state was entered on.</summary>
        public uint EnteredTick => _enteredTick;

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

        /// <summary>The authored transition taken last, for live highlighting. Default before the first transition.</summary>
        internal Hash128 LastTransitionId => _lastTransitionId;

        Hash128 IDrivenStateMachine.LastTransitionId => _lastTransitionId;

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

        /// <summary>Enters the initial state: Entry's first passing rule, otherwise its fallback. The state gets <c>OnEnter</c> only.</summary>
        public void Start(uint tick)
        {
            if (IsRunning)
                throw new InvalidOperationException($"'{_asset.name}' is already running, in '{ActiveStateName}'.");

            BeginCallbacks();
            try
            {
                StateMachineAsset.Typed<TContext> typed = _asset.GetTyped<TContext>();
                var info = new StateInfo(tick, tick, StateInfo.None, StateInfo.None);
                if (!TryPick(typed, _asset.EntryRules, info, StateInfo.None, out int target, out int rule, out Hash128 transitionId))
                    throw new InvalidOperationException(
                        $"'{_asset.name}' has no initial state: no Entry rule passed and Entry has no Always fallback.");
                _lastTransitionId = transitionId;

                if (rule != StateInfo.None)
                    Take(typed, rule, info, target);

                _active = target;
                _enteredTick = tick;
                _tickedSinceEnter = false;
                typed.States[target].OnEnter(_context, new StateInfo(tick, tick, StateInfo.None, StateInfo.None));
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>One fixed simulation step: at most one transition, then the active state's <c>OnTick</c>.</summary>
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
                    if (TryPickTransition(typed, info, out int target, out int rule, out Hash128 transitionId))
                    {
                        _lastTransitionId = transitionId;
                        if (rule != StateInfo.None)
                            Take(typed, rule, info, target);
                        ChangeState(typed, target, tick);
                    }
                }

                typed.States[_active].OnTick(_context, new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None));
                _tickedSinceEnter = true;
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>Presentation for the current frame: the active state's <c>OnFrame</c>. Never changes state.</summary>
        public void Frame(uint tick)
        {
            if (!IsRunning)
                return;

            BeginCallbacks();
            try
            {
                _asset.GetTyped<TContext>().States[_active].OnFrame(_context, new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None));
            }
            finally
            {
                _inCallback = false;
            }
        }

        /// <summary>Leaves the active state with <c>OnExit</c>, its <see cref="StateInfo.Next"/> set to <see cref="StateInfo.None"/>. Does nothing when not running.</summary>
        public void Stop(uint tick)
        {
            if (!IsRunning)
                return;

            BeginCallbacks();
            try
            {
                int active = _active;
                _active = StateInfo.None;
                _asset.GetTyped<TContext>().States[active].OnExit(_context, new StateInfo(tick, _enteredTick, StateInfo.None, StateInfo.None));
            }
            finally
            {
                _inCallback = false;
            }
        }

        bool TryPickTransition(StateMachineAsset.Typed<TContext> typed, in StateInfo info, out int target, out int rule, out Hash128 transitionId)
        {
            if (TryPick(typed, _asset.AnyStateRules, info, _active, out target, out rule, out transitionId))
                return true;
            return TryPick(typed, _asset.StateRules(_active), info, StateInfo.None, out target, out rule, out transitionId);
        }

        /// <param name="guardedState">For Any State, the active state: its rules skip it unless they may re-enter it.</param>
        bool TryPick(StateMachineAsset.Typed<TContext> typed, in RuleSet set, in StateInfo info, int guardedState, out int target, out int rule, out Hash128 transitionId)
        {
            CompiledRule[] rules = _asset.Rules;
            int end = set.First + set.Count;
            for (int i = set.First; i < end; i++)
            {
                ref readonly CompiledRule candidate = ref rules[i];
                if (candidate.Target == guardedState && !candidate.CanTransitionToSelf)
                    continue;

                if (Evaluate(typed, candidate.Root, info))
                {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                    ReportOverlaps(typed, set, i, info, guardedState);
#endif
                    target = candidate.Target;
                    rule = i;
                    transitionId = candidate.TransitionId;
                    return true;
                }
            }

            target = set.Fallback;
            rule = StateInfo.None;
            transitionId = set.FallbackTransitionId;
            return set.Fallback != StateInfo.None;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>
        /// When a rule fires, checks whether a later sibling with another destination would also have passed. Creation
        /// order decided between them, and the graph shows that order nowhere, so the author is told by name, once.
        /// </summary>
        void ReportOverlaps(StateMachineAsset.Typed<TContext> typed, in RuleSet set, int winner, in StateInfo info, int guardedState)
        {
            CompiledRule[] rules = _asset.Rules;
            int end = set.First + set.Count;
            for (int i = winner + 1; i < end; i++)
            {
                ref readonly CompiledRule other = ref rules[i];
                if (other.Target == rules[winner].Target || (other.Target == guardedState && !other.CanTransitionToSelf))
                    continue;
                if (!Evaluate(typed, other.Root, info) || !_asset.MarkOverlapReported(winner, i))
                    continue;

                string from = guardedState != StateInfo.None ? "Any State" : _active == StateInfo.None ? "Entry" : _asset.GetStateName(_active);
                string taken = $"{from} → {_asset.GetStateName(rules[winner].Target)}";
                string skipped = $"{from} → {_asset.GetStateName(other.Target)}";
                string owner = string.IsNullOrEmpty(_owner) ? string.Empty : $" on '{_owner}'";
                Debug.LogWarning(
                    $"[StateMachine] '{_asset.name}'{owner}: '{taken}' and '{skipped}' both passed at tick {info.Tick}. " +
                    $"Took '{taken}' (created first).",
                    _debugContext);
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

                case ConditionNodeKind.WhenDone:
                    // Entry's rules run before any state is active: there's nothing to be done yet.
                    return _active != StateInfo.None && typed.States[_active].IsDone(_context, info);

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

        /// <summary>
        /// Runs <c>OnTaken</c> on the fired rule's conditions that were true. Every condition is found first and only
        /// then told, so one condition consuming input can't change which of its siblings counted as true.
        /// </summary>
        void Take(StateMachineAsset.Typed<TContext> typed, int rule, in StateInfo info, int target)
        {
            int count = 0;
            Collect(typed, _asset.Rules[rule].Root, info, ref count);

            var takenInfo = new StateInfo(info.Tick, info.EnteredTick, StateInfo.None, target);
            for (int i = 0; i < count; i++)
                typed.Conditions[_taken[i]].OnTaken(_context, takenInfo);
        }

        /// <summary>Records the true leaves under a node that passed: every child of an And, the passing children of an Or.</summary>
        void Collect(StateMachineAsset.Typed<TContext> typed, int node, in StateInfo info, ref int count)
        {
            ref readonly ConditionNode n = ref _asset.Nodes[node];
            if (n.Kind == ConditionNodeKind.Condition)
            {
                if (count < _taken.Length)
                    _taken[count++] = n.Leaf;
                return;
            }

            if (n.Kind == ConditionNodeKind.Value || n.Kind == ConditionNodeKind.TicksInState || n.Kind == ConditionNodeKind.WhenDone)
                return; // a plain read has nothing to consume

            int[] children = _asset.Children;
            for (int i = n.First, end = n.First + n.Count; i < end; i++)
            {
                int child = children[i];
                if (n.Kind == ConditionNodeKind.And || Evaluate(typed, child, info))
                    Collect(typed, child, info, ref count);
            }
        }

        void ChangeState(StateMachineAsset.Typed<TContext> typed, int target, uint tick)
        {
            int previous = _active;
            typed.States[previous].OnExit(_context, new StateInfo(tick, _enteredTick, StateInfo.None, target));

            _active = target;
            _enteredTick = tick;
            _tickedSinceEnter = false;
            typed.States[target].OnEnter(_context, new StateInfo(tick, tick, previous, StateInfo.None));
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
