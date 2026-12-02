using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>A compiled state machine graph, shared by every character that runs it.</summary>
    /// <remarks>
    /// The importer builds one per graph asset. It holds the runtime states and conditions, each state's rules in
    /// evaluation order, and the authored IDs live highlighting needs. Sub-machines are flattened into it: every
    /// state of every sub-machine has an index here, and a table records which sub-machine each one sits in. A
    /// character runs it through a <see cref="RuntimeStateMachine{TContext}"/>, which holds only that character's
    /// position in it.
    /// </remarks>
    public sealed class StateMachineAsset : ScriptableObject, ISerializationCallbackReceiver
    {
        [SerializeField] Hash128 _graphId;
        [SerializeField] string[] _stateNames = Array.Empty<string>();
        [SerializeField] Hash128[] _stateIds = Array.Empty<Hash128>();
        [SerializeReference] RuntimeState[] _states = Array.Empty<RuntimeState>();
        [SerializeField] int[] _stateSubMachines = Array.Empty<int>();
        [SerializeField] RuleSet[] _stateRules = Array.Empty<RuleSet>();
        [SerializeField] CompiledSubMachine[] _subMachines = { new CompiledSubMachine { Parent = StateInfo.None, PathCount = 1, Entry = RuleSet.Empty, AnyState = RuleSet.Empty, Edges = RuleSet.Empty, Routes = RuleSet.Empty } };
        [SerializeField] int[] _subMachinePaths = { 0 };
        [SerializeReference] RuntimeState[] _hooks = new RuntimeState[1];
        [SerializeField] CompiledExit[] _exits = Array.Empty<CompiledExit>();
        [SerializeField] CompiledRule[] _rules = Array.Empty<CompiledRule>();
        [SerializeField] ConditionNode[] _nodes = Array.Empty<ConditionNode>();
        [SerializeField] int[] _children = Array.Empty<int>();
        [SerializeReference] RuntimeCondition[] _conditions = Array.Empty<RuntimeCondition>();
        [SerializeField] ValueLeaf[] _values = Array.Empty<ValueLeaf>();
        [SerializeField] TickLeaf[] _ticks = Array.Empty<TickLeaf>();
        [SerializeField] Hash128[] _enteredVia = Array.Empty<Hash128>();
        [SerializeReference] ContextValues _contextValues;

        [NonSerialized] object _typed;
        [NonSerialized] HashSet<long> _reportedOverlaps;
        [NonSerialized] string[] _statePaths;

        /// <summary>The ID of the authored graph, which live highlighting uses to find its window.</summary>
        public Hash128 GraphId => _graphId;

        /// <summary>How many states the machine has, in all its sub-machines, not counting Entry, Any State, Exit or sub-machine boxes.</summary>
        public int StateCount => _states.Length;

        /// <summary>How many sub-machines the machine has, counting the root machine, which is index 0.</summary>
        public int SubMachineCount => _subMachines.Length;

        /// <summary>The title of the sub-machine's box in the graph; empty for the root machine, index 0.</summary>
        public string GetSubMachineName(int subMachine) => _subMachines[subMachine].Name;

        /// <summary>The index of the first sub-machine with this title, or <see cref="StateInfo.None"/>.</summary>
        public int IndexOfSubMachine(string name)
        {
            for (int i = 1; i < _subMachines.Length; i++)
                if (_subMachines[i].Name == name)
                    return i;
            return StateInfo.None;
        }

        /// <summary>The sub-machine a state sits in directly: 0 for a state on the root canvas.</summary>
        public int GetSubMachineOf(int state) => _stateSubMachines[state];

        /// <summary>The sub-machine a sub-machine's box sits in, or <see cref="StateInfo.None"/> for the root machine.</summary>
        public int GetParentSubMachine(int subMachine) => _subMachines[subMachine].Parent;

        /// <summary>Whether <paramref name="state"/> sits in <paramref name="subMachine"/>, directly or in one nested inside it.</summary>
        public bool IsInSubMachine(int state, int subMachine)
        {
            if (state == StateInfo.None || subMachine == StateInfo.None)
                return false;
            ref readonly CompiledSubMachine own = ref _subMachines[_stateSubMachines[state]];
            int depth = _subMachines[subMachine].Depth;
            return depth < own.PathCount && _subMachinePaths[own.PathFirst + depth] == subMachine;
        }

        /// <summary>The state's title with the sub-machines it sits in, outermost first, such as "Climb › Ledge › Hang".</summary>
        public string GetStatePath(int index)
        {
            if (index == StateInfo.None)
                return "(none)";

            _statePaths ??= new string[_states.Length];
            if (_statePaths[index] != null)
                return _statePaths[index];

            ref readonly CompiledSubMachine own = ref _subMachines[_stateSubMachines[index]];
            string path = _stateNames[index];
            for (int i = own.PathCount - 1; i >= 1; i--)
                path = _subMachines[_subMachinePaths[own.PathFirst + i]].Name + " › " + path;
            return _statePaths[index] = path;
        }

        /// <summary>The state's title in the graph.</summary>
        public string GetStateName(int index) => index == StateInfo.None ? "(none)" : _stateNames[index];

        /// <summary>The ID of the authored state.</summary>
        public Hash128 GetStateId(int index) => _stateIds[index];

        /// <summary>The index of the first state with this title, or <see cref="StateInfo.None"/>.</summary>
        public int IndexOfState(string name) => Array.IndexOf(_stateNames, name);

        /// <summary>The runtime state at this index, as the importer built it.</summary>
        public RuntimeState GetState(int index) => _states[index];

        internal ref readonly RuleSet StateRules(int state) => ref _stateRules[state];
        internal ref readonly RuleSet AnyStateRules => ref _subMachines[0].AnyState;
        internal ref readonly RuleSet EntryRules => ref _subMachines[0].Entry;
        internal CompiledSubMachine[] SubMachines => _subMachines;
        internal int[] SubMachinePaths => _subMachinePaths;
        internal int[] StateSubMachines => _stateSubMachines;
        internal CompiledExit[] Exits => _exits;

        /// <summary>The deepest nesting of sub-machines: 0 when there are none.</summary>
        internal int MaxDepth
        {
            get
            {
                int depth = 0;
                foreach (CompiledSubMachine subMachine in _subMachines)
                    depth = Math.Max(depth, subMachine.Depth);
                return depth;
            }
        }

        /// <summary>A rule's destination, by name, for diagnostics.</summary>
        internal string DescribeTarget(RuleTarget target) => target.Kind switch
        {
            RuleTargetKind.SubMachine => _subMachines[target.Index].Name,
            RuleTargetKind.Exit => $"Exit '{_exits[target.Index].Name}'",
            _ => GetStateName(target.Index),
        };
        internal CompiledRule[] Rules => _rules;
        internal ConditionNode[] Nodes => _nodes;
        internal int[] Children => _children;
        internal int ConditionCount => _conditions.Length;

        /// <summary>Records that a pair of overlapping rules was reported, so each pair is reported once per session.</summary>
        internal bool MarkOverlapReported(int taken, int skipped) =>
            (_reportedOverlaps ??= new HashSet<long>()).Add(((long)taken << 32) | (uint)skipped);
        internal ValueLeaf[] Values => _values;
        internal TickLeaf[] Ticks => _ticks;

        /// <summary>For each Entered Via leaf, the authored transition into the sub-machine it names.</summary>
        internal Hash128[] EnteredVia => _enteredVia;

        /// <summary>The context values the graph's variable comparisons read, or null when it compares none.</summary>
        internal ContextValues ContextValues => _contextValues;

        internal void Initialize(
            Hash128 graphId, string[] stateNames, Hash128[] stateIds, RuntimeState[] states, int[] stateSubMachines,
            RuleSet[] stateRules, CompiledSubMachine[] subMachines, int[] subMachinePaths, RuntimeState[] hooks, CompiledExit[] exits,
            CompiledRule[] rules, ConditionNode[] nodes, int[] children, RuntimeCondition[] conditions,
            ValueLeaf[] values, ContextValues contextValues, TickLeaf[] ticks, Hash128[] enteredVia)
        {
            _graphId = graphId;
            _stateNames = stateNames;
            _stateIds = stateIds;
            _states = states;
            _stateSubMachines = stateSubMachines;
            _stateRules = stateRules;
            _subMachines = subMachines;
            _subMachinePaths = subMachinePaths;
            _hooks = hooks;
            _exits = exits;
            _rules = rules;
            _nodes = nodes;
            _children = children;
            _conditions = conditions;
            _values = values;
            _ticks = ticks;
            _enteredVia = enteredVia;
            _contextValues = contextValues;
            ClearCaches();
        }

        /// <summary>The states and conditions cast to one context type, built once and shared by every runner.</summary>
        internal Typed<TContext> GetTyped<TContext>() where TContext : class
        {
            if (_typed is Typed<TContext> typed)
                return typed;

            typed = new Typed<TContext>(this);
            _typed = typed;
            return typed;
        }

        void ClearCaches()
        {
            _typed = null;
            _reportedOverlaps = null;
            _statePaths = null;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        // A reimport overwrites the serialized data in place, so anything derived from it must be rebuilt.
        void ISerializationCallbackReceiver.OnAfterDeserialize() => ClearCaches();

        internal sealed class Typed<TContext> where TContext : class
        {
            public readonly RuntimeState<TContext>[] States;
            public readonly RuntimeCondition<TContext>[] Conditions;

            /// <summary>Per sub-machine, the runtime state its custom Entry built, or null when it has no hooks.</summary>
            public readonly RuntimeState<TContext>[] Hooks;

            /// <summary>Per value leaf, the getter of its kind; the other two arrays hold null at that index.</summary>
            public readonly Func<TContext, bool>[] BoolValues;
            public readonly Func<TContext, int>[] IntValues;
            public readonly Func<TContext, float>[] FloatValues;

            public Typed(StateMachineAsset asset)
            {
                States = new RuntimeState<TContext>[asset._states.Length];
                for (int i = 0; i < States.Length; i++)
                {
                    RuntimeState state = asset._states[i];
                    States[i] = state as RuntimeState<TContext> ?? throw new InvalidOperationException(
                        $"'{asset.name}' can't run with a {typeof(TContext).Name} context: state '{asset._stateNames[i]}' " +
                        (state == null
                            ? "is missing; its type may have been renamed or deleted since the asset was imported."
                            : $"is a {state.GetType().Name}, built for a {state.ContextType.Name} context."));
                }

                Hooks = new RuntimeState<TContext>[asset._subMachines.Length];
                for (int i = 0; i < Hooks.Length && i < asset._hooks.Length; i++)
                {
                    RuntimeState hooks = asset._hooks[i];
                    if (hooks == null)
                        continue;
                    Hooks[i] = hooks as RuntimeState<TContext> ?? throw new InvalidOperationException(
                        $"'{asset.name}' can't run with a {typeof(TContext).Name} context: the Entry of " +
                        (i == 0 ? "the root machine" : $"sub-machine '{asset._subMachines[i].Name}'") +
                        $" built a {hooks.GetType().Name}, for a {hooks.ContextType.Name} context.");
                }

                Conditions = new RuntimeCondition<TContext>[asset._conditions.Length];
                for (int i = 0; i < Conditions.Length; i++)
                {
                    RuntimeCondition condition = asset._conditions[i];
                    Conditions[i] = condition as RuntimeCondition<TContext> ?? throw new InvalidOperationException(
                        $"'{asset.name}' can't run with a {typeof(TContext).Name} context: condition {i} " +
                        (condition == null
                            ? "is missing; its type may have been renamed or deleted since the asset was imported."
                            : $"is a {condition.GetType().Name}, built for a {condition.ContextType.Name} context."));
                }

                int valueCount = asset._values.Length;
                BoolValues = new Func<TContext, bool>[valueCount];
                IntValues = new Func<TContext, int>[valueCount];
                FloatValues = new Func<TContext, float>[valueCount];
                if (valueCount == 0)
                    return;

                if (!(asset._contextValues is ContextValues<TContext> values))
                    throw new InvalidOperationException(
                        $"'{asset.name}' compares Blackboard variables but has no ContextValues<{typeof(TContext).Name}> to read them from. " +
                        $"Declare a [Serializable] class deriving from ContextValues<{typeof(TContext).Name}> and reimport the graph.");

                IReadOnlyList<ContextValueDefinition> definitions = values.Definitions;
                for (int i = 0; i < valueCount; i++)
                {
                    ref readonly ValueLeaf leaf = ref asset._values[i];
                    ContextValueDefinition definition = null;
                    foreach (ContextValueDefinition candidate in definitions)
                    {
                        if (candidate.Name == leaf.Name)
                        {
                            definition = candidate;
                            break;
                        }
                    }

                    if (definition == null || definition.Kind != leaf.Kind)
                        throw new InvalidOperationException(
                            $"'{asset.name}' compares the variable '{leaf.Name}', but {values.GetType().Name} " +
                            (definition == null ? "declares no value with that name." : $"declares it as a {definition.Type.Name}.") +
                            " Reimport the graph after changing values.");

                    switch (leaf.Kind)
                    {
                        case ContextValueKind.Bool: BoolValues[i] = (Func<TContext, bool>)definition.Getter; break;
                        case ContextValueKind.Int: IntValues[i] = (Func<TContext, int>)definition.Getter; break;
                        case ContextValueKind.Float: FloatValues[i] = (Func<TContext, float>)definition.Getter; break;
                    }
                }
            }
        }
    }
}
