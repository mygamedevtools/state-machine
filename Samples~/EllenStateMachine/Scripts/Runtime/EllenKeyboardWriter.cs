using MyGameDevTools.FixedInput;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Writes the keyboard into <see cref="EllenInput"/>. It supplies values and never moves Ellen itself.</summary>
    /// <remarks>
    /// Runs in <c>Update</c>, so each press binds to the next fixed step (fixed-input's rule 5), which the state
    /// machine reads right after scripts' <c>FixedUpdate</c>.
    /// </remarks>
    [AddComponentMenu("My State Machine/Samples/Ellen Keyboard Writer")]
    [RequireComponent(typeof(EllenInput))]
    public sealed class EllenKeyboardWriter : MonoBehaviour
    {
        EllenInput _input;

        void Awake() => _input = GetComponent<EllenInput>();

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            var move = new Vector2(
                (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f));
            _input.Move = Vector2.ClampMagnitude(move, 1f);

            uint tick = MyFixedTick.Current;
            Mouse mouse = Mouse.current;
            if (keyboard.jKey.wasPressedThisFrame || mouse != null && mouse.leftButton.wasPressedThisFrame)
                _input.Attack.Set(tick);
            if (keyboard.spaceKey.wasPressedThisFrame)
                _input.Jump.Set(tick);
            if (keyboard.hKey.wasPressedThisFrame)
                _input.Hit.Set(tick);
        }
    }
}
