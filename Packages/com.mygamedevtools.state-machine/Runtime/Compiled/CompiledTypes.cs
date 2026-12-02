using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>What a rule leads to: a state, a sub-machine (entered through its Entry), or one of a sub-machine's exits.</summary>
    internal enum RuleTargetKind : byte
    {
        State,
        SubMachine,
        Exit,
    }

    /// <summary>A rule's destination: a <see cref="RuleTargetKind"/> and the index of that state, sub-machine or exit in the asset.</summary>
    [Serializable]
    internal struct RuleTarget : IEquatable<RuleTarget>
    {
        public RuleTargetKind Kind;
        public int Index;

        public static RuleTarget None => new RuleTarget { Kind = RuleTargetKind.State, Index = StateInfo.None };

        public static RuleTarget State(int index) => new RuleTarget { Kind = RuleTargetKind.State, Index = index };
        public static RuleTarget SubMachine(int index) => new RuleTarget { Kind = RuleTargetKind.SubMachine, Index = index };
        public static RuleTarget Exit(int index) => new RuleTarget { Kind = RuleTargetKind.Exit, Index = index };

        public bool IsNone => Kind == RuleTargetKind.State && Index == StateInfo.None;

        public bool Equals(RuleTarget other) => Kind == other.Kind && Index == other.Index;
        public override bool Equals(object obj) => obj is RuleTarget other && Equals(other);
        public override int GetHashCode() => ((int)Kind << 24) ^ Index;
        public override string ToString() => $"{Kind} {Index}";
    }

    /// <summary>A set of rules: a range of conditional rules, then, for an Entry only, its fallback.</summary>
    [Serializable]
    internal struct RuleSet
    {
        /// <summary>Index of the first conditional rule in the asset's rule array.</summary>
        public int First;

        /// <summary>How many conditional rules, evaluated in order.</summary>
        public int Count;

        /// <summary>
        /// Where an Entry's <c>Always</c> rule leads, taken only when no conditional rule passes;
        /// <see cref="RuleTarget.IsNone"/> for every other set, which has none.
        /// </summary>
        public RuleTarget Fallback;

        /// <summary>The authored transition the fallback belongs to, for live highlighting.</summary>
        public Hash128 FallbackTransitionId;

        public bool HasFallback => !Fallback.IsNone;

        public static RuleSet Empty => new RuleSet { First = 0, Count = 0, Fallback = RuleTarget.None };
    }

    /// <summary>One transition rule: where it leads, and the root of its condition tree.</summary>
    [Serializable]
    internal struct CompiledRule
    {
        public RuleTarget Target;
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

        /// <summary>The built-in When Done condition: passes once the active state's <c>IsDone</c> does.</summary>
        WhenDone,

        /// <summary>Passes while a sub-machine is being left through the exit at index <see cref="ConditionNode.Leaf"/>.</summary>
        ExitedVia,

        /// <summary>How long a sub-machine has been active, compared like <see cref="TicksInState"/>; reads tick leaf <see cref="ConditionNode.Leaf"/>.</summary>
        TicksInSubMachine,

        /// <summary>On a sub-machine's Entry: passes when the transition entering it left the state at index <see cref="ConditionNode.Leaf"/>.</summary>
        EnteredFrom,

        /// <summary>
        /// On a sub-machine's Entry: passes when the sub-machine is being entered through the authored transition
        /// at index <see cref="ConditionNode.Leaf"/> of the asset's Entered Via table.
        /// </summary>
        EnteredVia,
    }

    /// <summary>
    /// The built-in Ticks In State conditions: how long the active state has run, compared with a constant, or with a
    /// context value read on every evaluation (Ticks In State vs Variable).
    /// </summary>
    [Serializable]
    internal struct TickLeaf
    {
        public ValueComparison Comparison;

        /// <summary>The constant compared against, when <see cref="ReadsValue"/> is false.</summary>
        public uint Operand;

        /// <summary>Whether the operand is the int context value of value leaf <see cref="ValueLeaf"/>.</summary>
        public bool ReadsValue;

        /// <summary>The value leaf whose getter supplies the operand. Only that leaf's name and kind are used.</summary>
        public int ValueLeaf;

        /// <summary>For a <see cref="ConditionNodeKind.TicksInSubMachine"/> leaf, the sub-machine whose time it reads.</summary>
        public int SubMachine;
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

    /// <summary>
    /// A sub-machine: a Graph Toolkit subgraph state and the state machine inside it. Index 0 is the root machine,
    /// which has no parent, no box and no exits.
    /// </summary>
    [Serializable]
    internal struct CompiledSubMachine
    {
        /// <summary>The box's title on its parent's canvas. Empty for the root.</summary>
        public string Name;

        /// <summary>The ID of the box on its parent's canvas, for live highlighting. Default for the root.</summary>
        public Hash128 StateId;

        /// <summary>The enclosing sub-machine, or <see cref="StateInfo.None"/> for the root.</summary>
        public int Parent;

        /// <summary>The range of the asset's path array listing this sub-machine's ancestors, root first, ending with itself.</summary>
        public int PathFirst;
        public int PathCount;

        /// <summary>Its Entry's rules, checked whenever a transition leads into it.</summary>
        public RuleSet Entry;

        /// <summary>Its Any State's rules, checked while any state inside it is active.</summary>
        public RuleSet AnyState;

        /// <summary>The conditional rules drawn from its box without Exited Via: checked while any state inside it is active.</summary>
        public RuleSet Edges;

        /// <summary>The rules drawn from its box with Exited Via: checked when one of its exits is reached, plain routes last.</summary>
        public RuleSet Routes;

        /// <summary>Nesting depth: 0 for the root.</summary>
        public int Depth => PathCount - 1;
    }

    /// <summary>A named Exit node inside a sub-machine.</summary>
    [Serializable]
    internal struct CompiledExit
    {
        public string Name;
        public int SubMachine;
    }
}
