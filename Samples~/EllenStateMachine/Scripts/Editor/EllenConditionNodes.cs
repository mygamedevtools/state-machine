using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Samples.Editor
{
    // Graph Toolkit conditions for Ellen's presses. The value on each is how many fixed steps a press stays usable:
    // the per-read buffering window fixed-input passes to Peek and TryConsume.

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), Condition("Attack Pressed")]
    public sealed class AttackPressedCondition : Condition<int>, IConditionBuilder<EllenContext>
    {
        public override string Tooltip => "An attack press, usable for this many fixed steps after it was made.";

        public RuntimeCondition<EllenContext> Build() => new AttackPressed((uint)Math.Max(0, Value));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), Condition("Jump Pressed")]
    public sealed class JumpPressedCondition : Condition<int>, IConditionBuilder<EllenContext>
    {
        public override string Tooltip => "A jump press, usable for this many fixed steps after it was made.";

        public RuntimeCondition<EllenContext> Build() => new JumpPressed((uint)Math.Max(0, Value));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), Condition("Was Hit")]
    public sealed class WasHitCondition : Condition<int>, IConditionBuilder<EllenContext>
    {
        public override string Tooltip => "A hit landed within this many fixed steps.";

        public RuntimeCondition<EllenContext> Build() => new WasHit((uint)Math.Max(0, Value));
    }
}
