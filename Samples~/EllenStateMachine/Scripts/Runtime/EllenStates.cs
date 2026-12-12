using System;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>
    /// A state of Ellen's: simulation in <c>OnTick</c>, and her Animator told about it. Entering and leaving set the
    /// Animator parameters that mirror the state, and each frame feeds it the continuous values.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each instance is built from its node's options and shared by every Ellen running the graph, so these
    /// classes hold configuration only. Everything that changes lives on the context.
    /// </para>
    /// <para>
    /// The Animator controller keeps its own states and transitions, as any character's would; the graph only says
    /// what she's doing. Nothing reads the Animator back, so the simulation never depends on it.
    /// </para>
    /// </remarks>
    [Serializable]
    public abstract class EllenState : RuntimeState<EllenContext>
    {
        public override void OnFrame(EllenContext context, in StateInfo info) => context.Presenter.Present(info, AnimatorSpeed(context));

        /// <summary>The Animator's Speed while this state is active, which its locomotion blend tree reads.</summary>
        protected virtual float AnimatorSpeed(EllenContext context) => 0f;
    }

    /// <summary>Standing and running: moves with the input, turning to face it.</summary>
    [Serializable]
    public sealed class Locomotion : EllenState
    {
        [SerializeField]
        float _speed;

        public Locomotion(float speed) => _speed = speed;

        public override void OnTick(EllenContext context, in StateInfo info)
        {
            Vector3 direction = context.MoveDirection;
            context.Body.Face(direction);
            context.Body.Step(direction * _speed, Time.fixedDeltaTime);
        }

        /// <summary>
        /// The speed she means to run at, from the move input this tick read. Presentation only: against a wall she
        /// runs in place, as most games show it.
        /// </summary>
        protected override float AnimatorSpeed(EllenContext context) => context.MoveDirection.magnitude * _speed;
    }

    /// <summary>In the air. Entered from the ground, it launches first; either way it steers a little and falls.</summary>
    [Serializable]
    public sealed class Airborne : EllenState
    {
        [SerializeField]
        float _launchSpeed;

        [SerializeField]
        float _airSpeed;

        public Airborne(float launchSpeed, float airSpeed)
        {
            _launchSpeed = launchSpeed;
            _airSpeed = airSpeed;
        }

        public override void OnEnter(EllenContext context, in StateInfo info)
        {
            if (context.Body.IsGrounded)
                context.Body.VerticalSpeed = _launchSpeed;
            context.Presenter.SetBool(EllenPresenter.Grounded, false);
        }

        public override void OnExit(EllenContext context, in StateInfo info) => context.Presenter.SetBool(EllenPresenter.Grounded, true);

        public override void OnTick(EllenContext context, in StateInfo info)
        {
            Vector3 direction = context.MoveDirection;
            context.Body.Face(direction);
            context.Body.Step(direction * _airSpeed, Time.fixedDeltaTime);
        }
    }

    /// <summary>
    /// One hit of the combo. The graph uses it four times, with a different step, lunge, hit window and damage on
    /// each node; the combo windows are Ticks In State conditions on the transitions between them. The Animator's
    /// ComboStep follows the step, and its controller picks the clip.
    /// </summary>
    [Serializable]
    public sealed class MeleeAttack : EllenState
    {
        [SerializeField]
        int _comboStep;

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

        public MeleeAttack(int comboStep, int lungeTicks, float lungeSpeed, int hitFrom, int hitUntil, float reach, int damage)
        {
            _comboStep = comboStep;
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
            context.Presenter.SetInteger(EllenPresenter.ComboStep, _comboStep);
        }

        // A chained hit leaves and enters on the same tick, so the Animator only ever sees the next step.
        public override void OnExit(EllenContext context, in StateInfo info) => context.Presenter.SetInteger(EllenPresenter.ComboStep, 0);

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

        public Hurt(int damage, int knockbackTicks, float knockbackSpeed)
        {
            _damage = damage;
            _knockbackTicks = knockbackTicks;
            _knockbackSpeed = knockbackSpeed;
        }

        public override void OnEnter(EllenContext context, in StateInfo info)
        {
            context.Body.Health = Mathf.Max(0, context.Body.Health - _damage);

            // Hurt mirrors the state; Hit restarts the reaction on every new hit, re-entries included.
            context.Presenter.SetBool(EllenPresenter.Hurt, true);
            context.Presenter.SetTrigger(EllenPresenter.Hit);
        }

        public override void OnExit(EllenContext context, in StateInfo info)
        {
            context.Presenter.SetBool(EllenPresenter.Hurt, false);

            // A trigger the Animator hasn't consumed yet would replay the hit after she's recovered.
            context.Presenter.ResetTrigger(EllenPresenter.Hit);
        }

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
        public override void OnEnter(EllenContext context, in StateInfo info) => context.Presenter.SetBool(EllenPresenter.Dead, true);

        public override void OnExit(EllenContext context, in StateInfo info) => context.Presenter.SetBool(EllenPresenter.Dead, false);

        public override void OnTick(EllenContext context, in StateInfo info) => context.Body.Step(Vector3.zero, Time.fixedDeltaTime);
    }

    /// <summary>Back at the spawn point with full health.</summary>
    [Serializable]
    public sealed class Respawn : EllenState
    {
        public override void OnEnter(EllenContext context, in StateInfo info) => context.Body.Respawn();

        public override void OnTick(EllenContext context, in StateInfo info) => context.Body.Step(Vector3.zero, Time.fixedDeltaTime);
    }
}
