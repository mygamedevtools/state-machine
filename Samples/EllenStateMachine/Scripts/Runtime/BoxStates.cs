using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Standing, waiting to be hit.</summary>
    [Serializable]
    public sealed class BoxIntact : RuntimeState<BoxContext>
    {
        public override void OnFrame(BoxContext context, in StateInfo info) => context.Presenter.ShowIntact();
    }

    /// <summary>Takes the pending damage that led here, and shakes for a moment.</summary>
    [Serializable]
    public sealed class BoxStruck : RuntimeState<BoxContext>
    {
        [SerializeField]
        int _shakeTicks;

        public BoxStruck(int shakeTicks) => _shakeTicks = shakeTicks;

        public override void OnEnter(BoxContext context, in StateInfo info) =>
            context.Body.Health = Mathf.Max(0, context.Body.Health - context.Body.TakePendingDamage());

        public override void OnFrame(BoxContext context, in StateInfo info) =>
            context.Presenter.ShowIntact(shake: 1f - Mathf.Clamp01((float)info.TicksInState / Mathf.Max(1, _shakeTicks)));
    }

    /// <summary>In pieces. Swings pass through it until it respawns.</summary>
    [Serializable]
    public sealed class BoxBroken : RuntimeState<BoxContext>
    {
        [SerializeField]
        int _debrisTicks;

        public BoxBroken(int debrisTicks) => _debrisTicks = debrisTicks;

        public override void OnEnter(BoxContext context, in StateInfo info) => context.Body.Solid = false;

        public override void OnFrame(BoxContext context, in StateInfo info) =>
            context.Presenter.ShowBroken(info.TicksInState * Time.fixedDeltaTime, _debrisTicks * Time.fixedDeltaTime);
    }

    /// <summary>Back to full health, growing back in place.</summary>
    [Serializable]
    public sealed class BoxRespawning : RuntimeState<BoxContext>
    {
        [SerializeField]
        int _growTicks;

        public BoxRespawning(int growTicks) => _growTicks = growTicks;

        public override void OnEnter(BoxContext context, in StateInfo info)
        {
            context.Body.Health = context.Body.MaxHealth;
            context.Body.TakePendingDamage();
            context.Body.Solid = true;
            context.Presenter.Reset();
        }

        public override void OnFrame(BoxContext context, in StateInfo info) =>
            context.Presenter.ShowIntact(scale: Mathf.SmoothStep(0f, 1f, (float)info.TicksInState / Mathf.Max(1, _growTicks)));
    }

    /// <summary>The plain reads a box's graph compares with Blackboard variables.</summary>
    [Serializable]
    public sealed class BoxValues : ContextValues<BoxContext>
    {
        protected override void Define(Builder b)
        {
            b.Int("Health", c => c.Body.Health);
            b.Int("PendingDamage", c => c.Body.PendingDamage);
        }
    }
}
