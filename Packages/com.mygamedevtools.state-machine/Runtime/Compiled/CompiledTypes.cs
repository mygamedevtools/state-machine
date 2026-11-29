using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>The rules leaving one state: a range of conditional rules, then at most one fallback.</summary>
    [Serializable]
    internal struct RuleSet
    {
        /// <summary>Index of the first conditional rule in the asset's rule array.</summary>
        public int First;

        /// <summary>How many conditional rules, evaluated in order.</summary>
        public int Count;

        /// <summary>The state an <c>Always</c> rule leads to, taken only when no conditional rule passes; <see cref="StateInfo.None"/> when there is none.</summary>
        public int Fallback;

        /// <summary>The authored transition the fallback belongs to, for live highlighting.</summary>
        public Hash128 FallbackTransitionId;

        public static RuleSet Empty => new RuleSet { First = 0, Count = 0, Fallback = StateInfo.None };
    }

    /// <summary>One transition rule: where it leads, and the root of its condition tree.</summary>
    [Serializable]
    internal struct CompiledRule
    {
        public int Target;
        public int Root;

        /// <summary>Only meaningful for Any State rules: whether the rule may re-enter the state that is already active.</summary>
        public bool CanTransitionToSelf;

        /// <summary>The authored transition, for live highlighting.</summary>
        public Hash128 TransitionId;
    }

    internal enum ConditionNodeKind : byte
    {
        And,
        Or,
        Condition,
        Value,
        TicksInState,
    }

    /// <summary>The built-in Ticks In State condition: how long the active state has run, compared with a constant.</summary>
    [Serializable]
    internal struct TickLeaf
    {
        public ValueComparison Comparison;
        public uint Operand;
    }

    /// <summary>How a value leaf compares a context value with its operand. Mirrors Graph Toolkit's comparisons.</summary>
    internal enum ValueComparison : byte
    {
        Equal,
        NotEqual,
        Less,
        LessOrEqual,
        Greater,
        GreaterOrEqual,
    }

    /// <summary>A Blackboard variable condition: a named context value compared with a constant.</summary>
    [Serializable]
    internal struct ValueLeaf
    {
        public string Name;
        public ContextValueKind Kind;
        public ValueComparison Comparison;

        /// <summary>The operand for bool (0 or 1), int and enum values.</summary>
        public int IntOperand;

        public float FloatOperand;
    }

    /// <summary>A node of a flattened condition tree. Groups name a range of the asset's child array; leaves name a condition.</summary>
    [Serializable]
    internal struct ConditionNode
    {
        public ConditionNodeKind Kind;

        /// <summary>For groups, the first index in the asset's child array.</summary>
        public int First;

        /// <summary>For groups, how many children. An empty group never passes.</summary>
        public int Count;

        /// <summary>For a <see cref="ConditionNodeKind.Condition"/> leaf, the index in the asset's condition array; for a <see cref="ConditionNodeKind.Value"/> leaf, in its value array.</summary>
        public int Leaf;
    }
}
