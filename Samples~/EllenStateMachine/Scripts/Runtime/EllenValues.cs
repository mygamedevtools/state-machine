using System;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>
    /// The plain reads Ellen's graph compares with Blackboard variables, instead of a condition class each.
    /// </summary>
    [Serializable]
    public sealed class EllenValues : ContextValues<EllenContext>
    {
        protected override void Define(Builder b)
        {
            b.Bool("IsGrounded", c => c.Body.IsGrounded);
            b.Bool("HasMoveInput", c => c.Input.Move.sqrMagnitude > 0.01f);
            b.Int("Health", c => c.Body.Health);
        }
    }
}
