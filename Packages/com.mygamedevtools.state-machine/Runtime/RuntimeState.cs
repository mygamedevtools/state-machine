using System;

namespace MyGameDevTools.StateMachine
{
    /// <summary>The non-generic root of every runtime state, so a compiled asset can store states of any context.</summary>
    /// <remarks>Derive from <see cref="RuntimeState{TContext}"/> instead; this type can't be derived from outside the package.</remarks>
    [Serializable]
    public abstract class RuntimeState
    {
        private protected RuntimeState() { }

        internal abstract Type ContextType { get; }
    }

    /// <summary>The runtime counterpart of a Graph Toolkit state: what the state does while it is active.</summary>
    /// <remarks>
    /// One instance is built per state in the graph and shared by every character running that graph, so it must
    /// hold configuration only. Per-character data belongs in the context. Concrete states must be
    /// <c>[Serializable]</c>, because the compiled asset stores them with <c>[SerializeReference]</c>.
    /// </remarks>
    [Serializable]
    public abstract class RuntimeState<TContext> : RuntimeState where TContext : class
    {
        internal sealed override Type ContextType => typeof(TContext);

        /// <summary>The state became active. <see cref="StateInfo.Previous"/> names the state that was left.</summary>
        public virtual void OnEnter(TContext context, in StateInfo info) { }

        /// <summary>One fixed simulation step while active. Runs on the step the state was entered, too.</summary>
        public virtual void OnTick(TContext context, in StateInfo info) { }

        /// <summary>Once per rendered frame while active. Presentation only: never change simulation state here.</summary>
        public virtual void OnFrame(TContext context, in StateInfo info) { }

        /// <summary>The state stops being active. <see cref="StateInfo.Next"/> is <see cref="StateInfo.None"/> when the machine stops.</summary>
        public virtual void OnExit(TContext context, in StateInfo info) { }
    }
}
