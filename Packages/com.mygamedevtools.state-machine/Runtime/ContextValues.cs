using System;
using System.Collections.Generic;
using Unity.Collections.LowLevel.Unsafe;

namespace MyGameDevTools.StateMachine
{
    /// <summary>The non-generic root of <see cref="ContextValues{TContext}"/>, so a compiled asset can store one for any context.</summary>
    [Serializable]
    public abstract class ContextValues
    {
        private protected ContextValues() { }

        internal abstract Type ContextType { get; }

        internal abstract IReadOnlyList<ContextValueDefinition> Definitions { get; }
    }

    /// <summary>
    /// The values a context can supply to Blackboard variables: plain reads, such as "is attacking" or "health",
    /// that graphs compare with the built-in variable condition instead of a condition class each.
    /// </summary>
    /// <remarks>
    /// <para>Declare one per context type, in a runtime assembly:</para>
    /// <code>
    /// [Serializable]
    /// public sealed class CharacterValues : ContextValues&lt;CharacterContext&gt;
    /// {
    ///     protected override void Define(Builder b)
    ///     {
    ///         b.Bool("IsAttacking", c =&gt; c.Combat.State.IsAttacking);
    ///         b.Int ("Health",      c =&gt; c.Health.State.Health);
    ///         b.Enum("Stance",      c =&gt; c.Combat.State.Stance);
    ///     }
    /// }
    /// </code>
    /// <para>
    /// A graph variable binds to the value with the same name and type. Each getter is shared by every character, so
    /// it reads the context it is given and nothing else. Input presses are not values: they must be consumed, so
    /// they stay conditions with <c>OnTaken</c>.
    /// </para>
    /// </remarks>
    [Serializable]
    public abstract class ContextValues<TContext> : ContextValues where TContext : class
    {
        [NonSerialized] List<ContextValueDefinition> _definitions;

        internal sealed override Type ContextType => typeof(TContext);

        // Built on first use rather than in a constructor, because a deserialized instance isn't constructed.
        internal sealed override IReadOnlyList<ContextValueDefinition> Definitions
        {
            get
            {
                if (_definitions == null)
                {
                    var definitions = new List<ContextValueDefinition>();
                    Define(new Builder(definitions));
                    _definitions = definitions;
                }

                return _definitions;
            }
        }

        /// <summary>Declares the values, once. Called the first time the values are needed.</summary>
        protected abstract void Define(Builder builder);

        public readonly struct Builder
        {
            readonly List<ContextValueDefinition> _definitions;

            internal Builder(List<ContextValueDefinition> definitions) => _definitions = definitions;

            public void Bool(string name, Func<TContext, bool> get) =>
                Add(name, typeof(bool), ContextValueKind.Bool, get ?? throw new ArgumentNullException(nameof(get)));

            public void Int(string name, Func<TContext, int> get) =>
                Add(name, typeof(int), ContextValueKind.Int, get ?? throw new ArgumentNullException(nameof(get)));

            public void Float(string name, Func<TContext, float> get) =>
                Add(name, typeof(float), ContextValueKind.Float, get ?? throw new ArgumentNullException(nameof(get)));

            /// <summary>An enum value, compared by its underlying integer, the way Graph Toolkit stores it.</summary>
            public void Enum<T>(string name, Func<TContext, T> get) where T : struct, System.Enum, IConvertible
            {
                if (get == null)
                    throw new ArgumentNullException(nameof(get));
                Func<TContext, int> asInt = context => UnsafeUtility.EnumToInt(get(context));
                Add(name, typeof(T), ContextValueKind.Int, asInt);
            }

            void Add(string name, Type type, ContextValueKind kind, Delegate getter)
            {
                if (string.IsNullOrEmpty(name))
                    throw new ArgumentException("A value needs a name: graph variables bind to it by name.", nameof(name));
                foreach (ContextValueDefinition existing in _definitions)
                {
                    if (existing.Name == name)
                        throw new ArgumentException($"Two values are named '{name}'. Graph variables bind by name, so names must be unique.", nameof(name));
                }

                _definitions.Add(new ContextValueDefinition(name, type, kind, getter));
            }
        }
    }

    internal enum ContextValueKind : byte
    {
        Bool,
        Int,
        Float,
    }

    internal sealed class ContextValueDefinition
    {
        public readonly string Name;
        public readonly Type Type;
        public readonly ContextValueKind Kind;
        public readonly Delegate Getter;

        public ContextValueDefinition(string name, Type type, ContextValueKind kind, Delegate getter)
        {
            Name = name;
            Type = type;
            Kind = kind;
            Getter = getter;
        }
    }
}
