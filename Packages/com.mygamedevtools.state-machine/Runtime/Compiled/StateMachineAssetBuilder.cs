using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>Assembles a <see cref="StateMachineAsset"/>. Used by the importer, and by tests to build machines without a graph.</summary>
    /// <remarks>
    /// Rules are added in evaluation order. A fallback is stored apart from the conditional rules and is only
    /// taken when none of them passes, whatever order it was added in.
    /// </remarks>
    internal sealed class StateMachineAssetBuilder
    {
        /// <summary>Pass as a rule's source to add an Any State rule.</summary>
        public const int AnyState = -2;

        /// <summary>Pass as a rule's source to add an Entry rule.</summary>
        public const int Entry = -3;

        readonly List<string> _stateNames = new List<string>();
        readonly List<Hash128> _stateIds = new List<Hash128>();
        readonly List<RuntimeState> _states = new List<RuntimeState>();
        readonly List<List<CompiledRule>> _stateRules = new List<List<CompiledRule>>();
        readonly List<int> _stateFallbacks = new List<int>();
        readonly List<Hash128> _stateFallbackIds = new List<Hash128>();
        readonly List<CompiledRule> _anyStateRules = new List<CompiledRule>();
        readonly List<CompiledRule> _entryRules = new List<CompiledRule>();
        int _entryFallback = StateInfo.None;
        Hash128 _entryFallbackId;
        readonly List<ConditionNode> _nodes = new List<ConditionNode>();
        readonly List<int> _children = new List<int>();
        readonly List<RuntimeCondition> _conditions = new List<RuntimeCondition>();
        readonly List<ValueLeaf> _values = new List<ValueLeaf>();
        readonly List<TickLeaf> _ticks = new List<TickLeaf>();

        public Hash128 GraphId { get; set; }

        /// <summary>The context's values, which value leaves bind to by name at runtime.</summary>
        public ContextValues Values { get; set; }

        public int AddState(string name, RuntimeState state, Hash128 id = default)
        {
            _stateNames.Add(name);
            _stateIds.Add(id);
            _states.Add(state ?? throw new ArgumentNullException(nameof(state)));
            _stateRules.Add(new List<CompiledRule>());
            _stateFallbacks.Add(StateInfo.None);
            _stateFallbackIds.Add(default);
            return _states.Count - 1;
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
        public void AddRule(int from, int to, int root, bool canTransitionToSelf = false, Hash128 transitionId = default)
        {
            CheckState(to, nameof(to));
            CheckNode(root);
            RulesOf(from).Add(new CompiledRule { Target = to, Root = root, CanTransitionToSelf = canTransitionToSelf, TransitionId = transitionId });
        }

        /// <summary>The state <paramref name="from"/> moves to when none of its conditional rules passes.</summary>
        public void SetFallback(int from, int to, Hash128 transitionId = default)
        {
            CheckState(to, nameof(to));
            if (from == AnyState)
                throw new ArgumentException("Any State can't have a fallback: it would fire from every state on every tick.", nameof(from));
            if (from == Entry)
            {
                _entryFallback = to;
                _entryFallbackId = transitionId;
                return;
            }

            CheckState(from, nameof(from));
            if (from == to)
                throw new ArgumentException("A state can't fall back to itself: it would re-enter every tick.", nameof(from));
            _stateFallbacks[from] = to;
            _stateFallbackIds[from] = transitionId;
        }

        public StateMachineAsset Build(string name = null)
        {
            var rules = new List<CompiledRule>();
            var stateRules = new RuleSet[_states.Count];
            for (int i = 0; i < stateRules.Length; i++)
                stateRules[i] = Flatten(_stateRules[i], _stateFallbacks[i], _stateFallbackIds[i], rules);
            RuleSet anyState = Flatten(_anyStateRules, StateInfo.None, default, rules);
            RuleSet entry = Flatten(_entryRules, _entryFallback, _entryFallbackId, rules);

            var asset = ScriptableObject.CreateInstance<StateMachineAsset>();
            if (name != null)
                asset.name = name;
            asset.Initialize(
                GraphId, _stateNames.ToArray(), _stateIds.ToArray(), _states.ToArray(),
                stateRules, anyState, entry,
                rules.ToArray(), _nodes.ToArray(), _children.ToArray(), _conditions.ToArray(),
                _values.ToArray(), Values, _ticks.ToArray());
            return asset;
        }

        static RuleSet Flatten(List<CompiledRule> source, int fallback, Hash128 fallbackTransitionId, List<CompiledRule> into)
        {
            var set = new RuleSet { First = into.Count, Count = source.Count, Fallback = fallback, FallbackTransitionId = fallbackTransitionId };
            into.AddRange(source);
            return set;
        }

        List<CompiledRule> RulesOf(int from)
        {
            if (from == AnyState)
                return _anyStateRules;
            if (from == Entry)
                return _entryRules;
            CheckState(from, nameof(from));
            return _stateRules[from];
        }

        void CheckState(int index, string parameter)
        {
            if (index < 0 || index >= _states.Count)
                throw new ArgumentOutOfRangeException(parameter, index, $"No state with index {index}.");
        }

        void CheckNode(int index)
        {
            if (index < 0 || index >= _nodes.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"No condition node with index {index}.");
        }
    }
}
