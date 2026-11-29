using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Shows Ellen's body and active state on her Animator. Presentation only: it reads, and never moves the body.</summary>
    /// <remarks>
    /// The body moves once per fixed step, so the visual is drawn one step behind, blended between the last two
    /// positions, which keeps it smooth at any frame rate. The Animator gets the body's measured speed and plays
    /// the active state's clip. The clips carry no root motion: the body moves from input, in fixed steps.
    /// </remarks>
    public sealed class EllenPresenter
    {
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");

        const float TurnRate = 18f;
        const float CrossFadeSeconds = 0.08f;

        readonly EllenBody _body;
        readonly Animator _animator;
        readonly Transform _visual;

        Vector3 _from, _to, _velocity;
        Quaternion _facing;
        float _stepStartedAt;
        uint _lastTick;
        bool _started;
        int _teleports;
        string _shownState;
        uint _shownEnteredTick;

        public EllenPresenter(EllenBody body, Animator animator)
        {
            _body = body;
            _animator = animator;
            _visual = animator != null ? animator.transform : null;
        }

        /// <summary>Called from the active state's <c>OnFrame</c>, with the Animator state it plays.</summary>
        public void Present(string animatorState, in StateInfo info)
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

            _animator.SetFloat(Speed, new Vector2(_velocity.x, _velocity.z).magnitude, 0.08f, Time.deltaTime);
            _animator.SetFloat(VerticalSpeed, _velocity.y);

            // A new entry, including re-entering the same state, restarts its clip.
            if (animatorState != _shownState || info.EnteredTick != _shownEnteredTick)
            {
                if (animatorState == _shownState)
                    _animator.Play(animatorState, 0, 0f);
                else
                    _animator.CrossFadeInFixedTime(animatorState, CrossFadeSeconds);
                _shownState = animatorState;
                _shownEnteredTick = info.EnteredTick;
            }
        }
    }
}
