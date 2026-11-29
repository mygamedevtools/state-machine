using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    public static class OptionExtensions
    {
        /// <summary>The value of one of the state's options, for use in <see cref="IStateBuilder{TContext}.Build"/>.</summary>
        /// <exception cref="InvalidOperationException">The state has no option with this name, or it holds another type.</exception>
        public static T Option<T>(this IState state, string name)
        {
            IStateOption option = state.GetOptionByName(name)
                ?? throw new InvalidOperationException($"'{state.Title}' has no option named '{name}'. Option names are case-sensitive; share a const between OnDefineOptions and Build.");

            if (!option.TryGetValue(out T value))
                throw new InvalidOperationException($"Option '{name}' on '{state.Title}' holds a {option.DataType?.Name}, not a {typeof(T).Name}.");

            return value;
        }
    }
}
