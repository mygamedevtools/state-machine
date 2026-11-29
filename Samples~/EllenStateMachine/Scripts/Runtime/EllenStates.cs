using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>A state of Ellen's: simulation in <c>OnTick</c>, and an Animator state it shows in <c>OnFrame</c>.</summary>
    /// <remarks>
    /// Each instance is built from its node's options and shared by every Ellen running the graph, so these
    /// classes hold configuration only. Everything that changes lives on the context.
    /// </remarks>
    [Serializable]
    public abstract class EllenState : RuntimeState<EllenContext>
    {
        [SerializeField]
        string _animatorState;

        protected EllenState(string animatorState) => _animatorState = animatorState;

        /// <summary>The Animator state this state plays.</summary>
        public string AnimatorState => _animatorState;

        public override void OnFrame(EllenContext context, in StateInfo info) => context.Presenter.Present(_animatorState, info);
    }

    /// <summary>Standing and running: moves with the input, turning to face it.</summary>
    [Serializable]
    public sealed class Locomotion : EllenState
    {
        [SerializeField]
        float _speed;

        public Locomotion(string animatorState, float speed) : base(animatorState) => _speed = speed;

        public override void OnTick(EllenContext context, in StateInfo info)
        {
            Vector3 direction = context.MoveDirection;
            context.Body.Face(direction);
            context.Body.Step(direction * _speed, Time.fixedDeltaTime);
        }
    }

    /// <summary>In the air. Entered from the ground, it launches first; either way it steers a little and falls.</summary>
    [Serializable]
    public sealed class Airborne : EllenState
    {
        [SerializeField]
        float _launchSpeed;

        [SerializeField]
        float _airSpeed;

        public Airborne(string animatorState, float launchSpeed, float airSpeed) : base(animatorState)
        {
            _launchSpeed = launchSpeed;
            _airSpeed = airSpeed;
        }

        public override void OnEnter(EllenContext context, in StateInfo info)
        {
            if (context.Body.IsGrounded)
                context.Body.VerticalSpeed = _launchSpeed;
        }

        public override void OnTick(EllenContext context, in StateInfo info)
        {
            Vector3 direction = context.MoveDirection;
            context.Body.Face(direction);
            context.Body.Step(direction * _airSpeed, Time.fixedDeltaTime);
        }
    }

    /// <summary>Rooted for a moment while the landing plays.</summary>
    [Serializable]
    public sealed class Landing : EllenState
    {
        public Landing(string animatorState) : base(animatorState) { }

        public override void OnTick(EllenContext context, in StateInfo info) => context.Body.Step(Vector3.zero, Time.fixedDeltaTime);
    }

    /// <summary>
    /// One hit of the combo. The graph uses it four times, with a different Animator state, lunge, hit window and
    /// damage on each node; the combo windows are Ticks In State conditions on the transitions between them.
    /// </summary>
    [Serializable]
    public sealed class MeleeAttack : EllenState
    {
        [SerializeField]
        int _lungeTicks;

        [SerializeField]
        float _lungeSpeed;

        [SerializeField]
        int _hitFrom;

        [SerializeField]
        int _hitUntil;

        [SerializeField]
        float _reach;

        [SerializeField]
        int _damage;

        public MeleeAttack(string animatorState, int lungeTicks, float lungeSpeed, int hitFrom, int hitUntil, float reach, int damage) : base(animatorState)
        {
            _lungeTicks = lungeTicks;
            _lungeSpeed = lungeSpeed;
            _hitFrom = hitFrom;
            _hitUntil = hitUntil;
            _reach = reach;
            _damage = damage;
        }

        public override void OnEnter(EllenContext context, in StateInfo info)
        {
            context.Body.Face(context.MoveDirection);
            context.SwingHits.Clear();
        }

        public override void OnTick(EllenContext context, in StateInfo info)
        {
            // The lunge the clips' root motion used to carry, now simulated, so a player and a replay travel alike.
            Vector3 lunge = info.TicksInState < _lungeTicks ? context.Body.transform.forward * _lungeSpeed : Vector3.zero;
            context.Body.Step(lunge, Time.fixedDeltaTime);

            if (info.TicksInState >= _hitFrom && info.TicksInState < _hitUntil)
                Strike(context);
        }

        /// <summary>
        /// Hits what's in front of her. She adds to each box's pending damage and nothing more: whether it shakes,
        /// breaks or ignores the hit is the box's own graph's decision.
        /// </summary>
        void Strike(EllenContext context)
        {
            Transform body = context.Body.transform;
            Vector3 center = body.position + body.forward * (_reach * 0.5f) + Vector3.up * 0.9f;
            int count = Physics.OverlapSphereNonAlloc(center, _reach * 0.6f, context.HitBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                BoxBody box = context.HitBuffer[i].GetComponentInParent<BoxBody>();
                if (box == null || context.SwingHits.Contains(box))
                    continue;

                context.SwingHits.Add(box);
                box.Strike(_damage);
            }
        }
    }

    /// <summary>Takes the hit that led here, and is knocked back for a moment.</summary>
    [Serializable]
    public sealed class Hurt : EllenState
    {
        [SerializeField]
        int _damage;

        [SerializeField]
        int _knockbackTicks;

        [SerializeField]
        float _knockbackSpeed;

        public Hurt(string animatorState, int damage, int knockbackTicks, float knockbackSpeed) : base(animatorState)
        {
            _damage = damage;
            _knockbackTicks = knockbackTicks;
            _knockbackSpeed = knockbackSpeed;
        }

        public override void OnEnter(EllenContext context, in StateInfo info) =>
            context.Body.Health = Mathf.Max(0, context.Body.Health - _damage);

        public override void OnTick(EllenContext context, in StateInfo info)
        {
            Vector3 knockback = info.TicksInState < _knockbackTicks ? -context.Body.transform.forward * _knockbackSpeed : Vector3.zero;
            context.Body.Step(knockback, Time.fixedDeltaTime);
        }
    }

    /// <summary>Down, until the graph's Ticks In State moves her on to Respawn.</summary>
    [Serializable]
    public sealed class Death : EllenState
    {
        public Death(string animatorState) : base(animatorState) { }

        public override void OnTick(EllenContext context, in StateInfo info) => context.Body.Step(Vector3.zero, Time.fixedDeltaTime);
    }

    /// <summary>Back at the spawn point with full health.</summary>
    [Serializable]
    public sealed class Respawn : EllenState
    {
        public Respawn(string animatorState) : base(animatorState) { }

        public override void OnEnter(EllenContext context, in StateInfo info) => context.Body.Respawn();

        public override void OnTick(EllenContext context, in StateInfo info) => context.Body.Step(Vector3.zero, Time.fixedDeltaTime);
    }
}
