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

        /// <summary><see cref="RuntimeState{TContext}.Progress"/> for a context of unknown type, for live highlighting.</summary>
        internal abstract float? ProgressOf(object context, in StateInfo info);

        /// <summary>Whether this state's runtime type overrides <c>Progress</c> or <c>IsDone</c>, so it can ever finish.</summary>
        internal abstract bool CanFinish { get; }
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

        internal sealed override float? ProgressOf(object context, in StateInfo info) =>
            context is TContext typed ? Progress(typed, info) : null;

        internal sealed override bool CanFinish => Overrides(nameof(Progress)) || Overrides(nameof(IsDone));

        bool Overrides(string method) =>
            GetType().GetMethod(method, new[] { typeof(TContext), typeof(StateInfo).MakeByRefType() })?.DeclaringType != typeof(RuntimeState<TContext>);

        /// <summary>The state became active. <see cref="StateInfo.Previous"/> names the state that was left.</summary>
        public virtual void OnEnter(TContext context, in StateInfo info) { }

        /// <summary>One fixed simulation step while active. Runs on the step the state was entered, too.</summary>
        public virtual void OnTick(TContext context, in StateInfo info) { }

        /// <summary>Once per rendered frame while active. Presentation only: never change simulation state here.</summary>
        public virtual void OnFrame(TContext context, in StateInfo info) { }

        /// <summary>
        /// How far the state is through what it does, from 0 to 1, or null when it can't tell. A state that knows its
        /// length overrides this: the When Done condition passes once it reaches 1, and live highlighting draws it as
        /// the state's progress bar.
        /// </summary>
        /// <remarks>
        /// Must not change anything: like a condition's <c>Evaluate</c>, it's called whenever the runner, or the
        /// editor, needs to know. The instance is shared by every character, so read per-character data from the
        /// context, for example <c>info.TicksInState / (float)LengthIn(context)</c>.
        /// </remarks>
        public virtual float? Progress(TContext context, in StateInfo info) => null;

        /// <summary>
        /// Whether the state has finished what it does, for the When Done condition. By default, once
        /// <see cref="Progress"/> reaches 1, so a state that never reports progress never finishes, and When Done
        /// never passes for it.
        /// </summary>
        /// <remarks>
        /// Override this instead of <see cref="Progress"/> when the state finishes on something other than time, such
        /// as a dash that has covered its distance. Must not change anything.
        /// </remarks>
        public virtual bool IsDone(TContext context, in StateInfo info) => Progress(context, info) >= 1f;

        /// <summary>The state stops being active. <see cref="StateInfo.Next"/> is <see cref="StateInfo.None"/> when the machine stops.</summary>
        public virtual void OnExit(TContext context, in StateInfo info) { }
    }
}
