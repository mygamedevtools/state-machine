using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>
    /// A press on Ellen's input surface. <c>Evaluate</c> peeks, so a rule that fails on another condition leaves
    /// the press for the next rule; <c>OnTaken</c> consumes it, only when its transition fires.
    /// </summary>
    [Serializable]
    public abstract class PressCondition : RuntimeCondition<EllenContext>
    {
        [SerializeField]
        uint _window;

        protected PressCondition(uint window) => _window = window;

        protected uint Window => _window;
    }

    [Serializable]
    public sealed class AttackPressed : PressCondition
    {
        public AttackPressed(uint window) : base(window) { }

        public override bool Evaluate(EllenContext context, in StateInfo info) => context.Input.Attack.Peek(info.Tick, Window);

        public override void OnTaken(EllenContext context, in StateInfo info) => context.Input.Attack.TryConsume(info.Tick, Window);
    }

    [Serializable]
    public sealed class JumpPressed : PressCondition
    {
        public JumpPressed(uint window) : base(window) { }

        public override bool Evaluate(EllenContext context, in StateInfo info) => context.Input.Jump.Peek(info.Tick, Window);

        public override void OnTaken(EllenContext context, in StateInfo info) => context.Input.Jump.TryConsume(info.Tick, Window);
    }

    /// <summary>A hit landed. Consumed by the transition into Hurt, so one hit hurts once.</summary>
    [Serializable]
    public sealed class WasHit : PressCondition
    {
        public WasHit(uint window) : base(window) { }

        public override bool Evaluate(EllenContext context, in StateInfo info) => context.Input.Hit.Peek(info.Tick, Window);

        public override void OnTaken(EllenContext context, in StateInfo info) => context.Input.Hit.TryConsume(info.Tick, Window);
    }
}
