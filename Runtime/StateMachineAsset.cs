using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>A compiled state machine graph, shared by every character that runs it.</summary>
    /// <remarks>
    /// The importer builds one per graph asset. It holds the runtime states and conditions, each state's rules in
    /// evaluation order, and the authored IDs live highlighting needs. A character runs it through a
    /// <see cref="RuntimeStateMachine{TContext}"/>, which holds only that character's position in it.
    /// </remarks>
    public sealed class StateMachineAsset : ScriptableObject, ISerializationCallbackReceiver
    {
        [SerializeField] Hash128 _graphId;
        [SerializeField] string[] _stateNames = Array.Empty<string>();
        [SerializeField] Hash128[] _stateIds = Array.Empty<Hash128>();
        [SerializeReference] RuntimeState[] _states = Array.Empty<RuntimeState>();
        [SerializeField] RuleSet[] _stateRules = Array.Empty<RuleSet>();
        [SerializeField] RuleSet _anyStateRules = RuleSet.Empty;
        [SerializeField] RuleSet _entryRules = RuleSet.Empty;
        [SerializeField] CompiledRule[] _rules = Array.Empty<CompiledRule>();
        [SerializeField] ConditionNode[] _nodes = Array.Empty<ConditionNode>();
        [SerializeField] int[] _children = Array.Empty<int>();
        [SerializeReference] RuntimeCondition[] _conditions = Array.Empty<RuntimeCondition>();
        [SerializeField] ValueLeaf[] _values = Array.Empty<ValueLeaf>();
        [SerializeField] TickLeaf[] _ticks = Array.Empty<TickLeaf>();
        [SerializeReference] ContextValues _contextValues;

        [NonSerialized] object _typed;
        [NonSerialized] HashSet<long> _reportedOverlaps;

        /// <summary>The ID of the authored graph, which live highlighting uses to find its window.</summary>
        public Hash128 GraphId => _graphId;

        /// <summary>How many states the machine has, not counting Entry and Any State.</summary>
        public int StateCount => _states.Length;

        /// <summary>The state's title in the graph.</summary>
        public string GetStateName(int index) => index == StateInfo.None ? "(none)" : _stateNames[index];

        /// <summary>The ID of the authored state.</summary>
        public Hash128 GetStateId(int index) => _stateIds[index];

        /// <summary>The index of the first state with this title, or <see cref="StateInfo.None"/>.</summary>
        public int IndexOfState(string name) => Array.IndexOf(_stateNames, name);

        /// <summary>The runtime state at this index, as the importer built it.</summary>
        public RuntimeState GetState(int index) => _states[index];

        internal ref readonly RuleSet StateRules(int state) => ref _stateRules[state];
        internal ref readonly RuleSet AnyStateRules => ref _anyStateRules;
        internal ref readonly RuleSet EntryRules => ref _entryRules;
        internal CompiledRule[] Rules => _rules;
        internal ConditionNode[] Nodes => _nodes;
        internal int[] Children => _children;
        internal int ConditionCount => _conditions.Length;

        /// <summary>Records that a pair of overlapping rules was reported, so each pair is reported once per session.</summary>
        internal bool MarkOverlapReported(int taken, int skipped) =>
            (_reportedOverlaps ??= new HashSet<long>()).Add(((long)taken << 32) | (uint)skipped);
        internal ValueLeaf[] Values => _values;
        internal TickLeaf[] Ticks => _ticks;

        /// <summary>The context values the graph's variable comparisons read, or null when it compares none.</summary>
        internal ContextValues ContextValues => _contextValues;

        internal void Initialize(
            Hash128 graphId, string[] stateNames, Hash128[] stateIds, RuntimeState[] states,
            RuleSet[] stateRules, RuleSet anyStateRules, RuleSet entryRules,
            CompiledRule[] rules, ConditionNode[] nodes, int[] children, RuntimeCondition[] conditions,
            ValueLeaf[] values, ContextValues contextValues, TickLeaf[] ticks)
        {
            _graphId = graphId;
            _stateNames = stateNames;
            _stateIds = stateIds;
            _states = states;
            _stateRules = stateRules;
            _anyStateRules = anyStateRules;
            _entryRules = entryRules;
            _rules = rules;
            _nodes = nodes;
            _children = children;
            _conditions = conditions;
            _values = values;
            _ticks = ticks;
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
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        // A reimport overwrites the serialized data in place, so anything derived from it must be rebuilt.
        void ISerializationCallbackReceiver.OnAfterDeserialize() => ClearCaches();

        internal sealed class Typed<TContext> where TContext : class
        {
            public readonly RuntimeState<TContext>[] States;
            public readonly RuntimeCondition<TContext>[] Conditions;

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
