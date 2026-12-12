using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Ellen's readout: the active state, how long it has run, her health, and the controls.</summary>
    /// <remarks>
    /// A UI Toolkit screen in the My Gamedev Tools brand, from the kit that ships inside this sample. It only reads
    /// the machine, and writes text only when what it shows has changed.
    /// </remarks>
    [AddComponentMenu("My State Machine/Samples/Ellen Hud")]
    [RequireComponent(typeof(UIDocument))]
    public sealed class EllenHud : MonoBehaviour
    {
        const string LowHealthClass = "ellen-hud__fill--low";

        [SerializeField]
        EllenStateMachine _ellen;

        Label _state;
        Label _ticks;
        Label _health;
        VisualElement _healthFill;

        int _shownState = -2;
        uint _shownTicks = uint.MaxValue;
        int _shownHealth = -1;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _state = root.Q<Label>("state");
            _ticks = root.Q<Label>("ticks");
            _health = root.Q<Label>("health");
            _healthFill = root.Q("health-fill");
            _shownState = -2;
            _shownTicks = uint.MaxValue;
            _shownHealth = -1;
        }

        void Update()
        {
            if (_ellen == null || _ellen.Machine == null || !_ellen.Machine.IsRunning || _state == null)
                return;

            RuntimeStateMachine<EllenContext> machine = _ellen.Machine;
            if (machine.ActiveState != _shownState)
            {
                _shownState = machine.ActiveState;
                _state.text = machine.ActiveStateName;
            }

            uint ticks = unchecked(StateMachineDriver.Clock.Tick - machine.EnteredTick);
            if (ticks != _shownTicks)
            {
                _shownTicks = ticks;
                _ticks.text = ticks == 1 ? "1 TICK" : $"{ticks} TICKS";
            }

            EllenBody body = machine.Context.Body;
            if (body.Health != _shownHealth)
            {
                _shownHealth = body.Health;
                _health.text = $"{body.Health} / {body.MaxHealth}";
                _healthFill.style.width = Length.Percent(100f * body.Health / Mathf.Max(1, body.MaxHealth));
                _healthFill.EnableInClassList(LowHealthClass, body.Health <= 1);
            }
        }
    }
}
