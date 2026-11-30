using System;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Passes while the sub-machine the transition leaves is being left through the <see cref="Exit"/> with this title.</summary>
    /// <remarks>
    /// Only meaningful on a transition drawn from a sub-machine's box. A rule with Exited Via is an exit route: it's
    /// checked only when the sub-machine reaches one of its exits, never while it's running. Rules without it are
    /// checked on every tick, from whichever state inside the sub-machine is active. With exits "Top" and "Drop"
    /// inside Climb, "Climb → Drop" with Exited Via "Drop" routes one, and Climb's Always transition the other.
    /// </remarks>
    [Serializable]
    [Condition("Exited Via")]
    [UseWithStateMachine(typeof(StateMachineGraph))]
    public sealed class ExitedViaCondition : Condition<string>
    {
        public override string Tooltip => "Taken only when the sub-machine reaches the Exit node with this title.";
    }
}
