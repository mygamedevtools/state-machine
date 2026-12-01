using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Its transitions can fire from whichever state is active, and are checked before that state's own.</summary>
    /// <remarks>
    /// By default an Any State transition never re-enters the state that is already active. Turn on
    /// <see cref="CanTransitionToSelfOption"/> to let it, for example so a new hit restarts a stagger. A graph may have
    /// several Any State nodes, each with its own setting; they are checked in the order they were created.
    /// </remarks>
    [Serializable]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    [State("", StateMachineStyle.AnyStateIcon, "Any State")]
    public sealed class AnyState : State
    {
        public const string CanTransitionToSelfOption = "Can Transition To Self";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<bool>(CanTransitionToSelfOption)
                .WithDefaultValue(false)
                .WithTooltip("Whether this node's transitions may re-enter the state that is already active, restarting it.")
                .Build();
        }

        internal bool CanTransitionToSelf =>
            GetOptionByName(CanTransitionToSelfOption) is { } option && option.TryGetValue(out bool value) && value;
    }
}
