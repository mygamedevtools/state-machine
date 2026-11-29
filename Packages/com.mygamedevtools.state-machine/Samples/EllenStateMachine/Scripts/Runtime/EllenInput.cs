using MyGameDevTools.FixedInput;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Ellen's input surface: the only thing her states and conditions read input from.</summary>
    /// <remarks>
    /// A keyboard writer fills it in this sample, but anything could: a scripted agent, a replay, a network
    /// message. The state machine reads it the same way whoever wrote it.
    /// </remarks>
    [AddComponentMenu("My State Machine/Samples/Ellen Input")]
    public sealed class EllenInput : MonoBehaviour
    {
        /// <summary>Continuous intent: a direction, not a movement.</summary>
        public Vector2 Move;

        /// <summary>Discrete intent. The graph's Attack Pressed conditions say how long a press stays usable.</summary>
        [FixedInputWindow(8)]
        public FixedInputEvent Attack;

        /// <summary>Discrete intent, with a short window so a press just before landing still jumps.</summary>
        [FixedInputWindow(6)]
        public FixedInputEvent Jump;

        /// <summary>A hit landed on Ellen. Written by whatever hurts her; consumed by the transition into Hurt.</summary>
        public FixedInputEvent Hit;

        // Reports a field whose presses never get consumed, such as a graph with no condition reading it. Presses the
        // graph ignores on purpose, like an attack in mid-air, don't count once the field has been consumed before.
        void OnEnable() => FixedInputDiagnostics.Register(this);

        void OnDisable() => FixedInputDiagnostics.Unregister(this);
    }
}
