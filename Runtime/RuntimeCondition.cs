using System;

namespace MyGameDevTools.StateMachine
{
    /// <summary>The non-generic root of every runtime condition, so a compiled asset can store conditions of any context.</summary>
    /// <remarks>Derive from <see cref="RuntimeCondition{TContext}"/> instead; this type can't be derived from outside the package.</remarks>
    [Serializable]
    public abstract class RuntimeCondition
    {
        private protected RuntimeCondition() { }

        internal abstract Type ContextType { get; }
    }

    /// <summary>The runtime counterpart of a Graph Toolkit condition: a test a transition rule depends on.</summary>
    /// <remarks>
    /// <para>
    /// <see cref="Evaluate"/> must be pure. The runner may call it for rules that don't fire, and again to report
    /// overlapping transitions, so it peeks and never consumes. <see cref="OnTaken"/> runs only when this condition
    /// was true in the rule that fired: that is where input is consumed.
    /// </para>
    /// <para>
    /// One instance is built per condition in the graph and shared by every character, so it holds configuration
    /// only. Concrete conditions must be <c>[Serializable]</c>.
    /// </para>
    /// </remarks>
    [Serializable]
    public abstract class RuntimeCondition<TContext> : RuntimeCondition where TContext : class
    {
        internal sealed override Type ContextType => typeof(TContext);

        /// <summary>Whether the condition holds now. Must not change anything.</summary>
        public abstract bool Evaluate(TContext context, in StateInfo info);

        /// <summary>The rule this condition belongs to fired, and this condition was true. Consume input here.</summary>
        public virtual void OnTaken(TContext context, in StateInfo info) { }
    }
}
