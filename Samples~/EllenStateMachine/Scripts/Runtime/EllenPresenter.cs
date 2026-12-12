using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Shows Ellen's body and what she's doing on her Animator. Presentation only: it never moves the body.</summary>
    /// <remarks>
    /// <para>
    /// The Animator controller has its own states and transitions, as any character's would, driven by parameters.
    /// The graph's states set the parameters that mirror them when they're entered and left: Grounded, ComboStep,
    /// Hurt and Dead, and Hit, a trigger that restarts the hit reaction. Every frame, the active state's
    /// <c>OnFrame</c> feeds the continuous ones: Speed, from the move input, and VerticalSpeed, from the body.
    /// </para>
    /// <para>
    /// Mirrored bools and ints are safe however many ticks run between two Animator updates; a trigger is reset when
    /// its state is left, so one the Animator hasn't consumed yet can't fire after the fact. Nothing reads the
    /// Animator back, and its exit times only shape the visuals: what she can do next is the graph's decision.
    /// </para>
    /// <para>
    /// The body moves once per fixed step, so the visual is drawn one step behind, blended between the last two
    /// positions, which keeps it smooth at any frame rate. The clips carry no root motion: the body moves from
    /// input, in fixed steps.
    /// </para>
    /// </remarks>
    public sealed class EllenPresenter
    {
        // The parameters the sample's Animator controller defines.
        public static readonly int Speed = Animator.StringToHash("Speed");
        public static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");
        public static readonly int Grounded = Animator.StringToHash("Grounded");
        public static readonly int ComboStep = Animator.StringToHash("ComboStep");
        public static readonly int Hurt = Animator.StringToHash("Hurt");
        public static readonly int Hit = Animator.StringToHash("Hit");
        public static readonly int Dead = Animator.StringToHash("Dead");

        const float TurnRate = 18f;
        const float SpeedDamping = 0.08f;

        readonly EllenBody _body;
        readonly Animator _animator;
        readonly Transform _visual;

        Vector3 _from, _to, _velocity;
        Quaternion _facing;
        float _stepStartedAt;
        uint _lastTick;
        bool _started;
        int _teleports;

        public EllenPresenter(EllenBody body, Animator animator)
        {
            _body = body;
            _animator = animator;
            _visual = animator != null ? animator.transform : null;
        }

        /// <summary>
        /// Called from the active state's <c>OnFrame</c>: places the visual between the last two steps, and feeds the
        /// Animator its continuous parameters, with <paramref name="speed"/> for the locomotion blend tree.
        /// </summary>
        public void Present(in StateInfo info, float speed)
        {
            if (_animator == null)
                return;

            Transform body = _body.transform;
            if (!_started || _body.Teleports != _teleports)
            {
                _from = _to = body.position;
                _facing = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
                _teleports = _body.Teleports;
                _lastTick = info.Tick;
                _stepStartedAt = Time.time;
                _started = true;
            }
            else if (info.Tick != _lastTick)
            {
                uint steps = unchecked(info.Tick - _lastTick);
                _from = _to;
                _to = body.position;
                _velocity = (_to - _from) / (Mathf.Max(1, steps) * Time.fixedDeltaTime);
                _stepStartedAt = Time.time;
                _lastTick = info.Tick;
            }

            float alpha = Mathf.Clamp01((Time.time - _stepStartedAt) / Time.fixedDeltaTime);
            _facing = Quaternion.Slerp(_facing, Quaternion.Euler(0f, body.eulerAngles.y, 0f), 1f - Mathf.Exp(-TurnRate * Time.deltaTime));
            _visual.SetPositionAndRotation(Vector3.Lerp(_from, _to, alpha), _facing);

            _animator.SetFloat(Speed, speed, SpeedDamping, Time.deltaTime);
            _animator.SetFloat(VerticalSpeed, _velocity.y);
        }

        // For the states' OnEnter and OnExit. They run in the fixed step; the Animator picks the values up on its next
        // update, which is what presentation needs.

        public void SetBool(int parameter, bool value)
        {
            if (_animator != null)
                _animator.SetBool(parameter, value);
        }

        public void SetInteger(int parameter, int value)
        {
            if (_animator != null)
                _animator.SetInteger(parameter, value);
        }

        public void SetTrigger(int parameter)
        {
            if (_animator != null)
                _animator.SetTrigger(parameter);
        }

        public void ResetTrigger(int parameter)
        {
            if (_animator != null)
                _animator.ResetTrigger(parameter);
        }
    }
}
