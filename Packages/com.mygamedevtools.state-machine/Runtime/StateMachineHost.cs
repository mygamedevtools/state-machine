using UnityEngine;

namespace MyGameDevTools.StateMachine
{
    /// <summary>Lets editor tooling find the machine on a selected GameObject, whatever its context type.</summary>
    internal interface IStateMachineHost
    {
        IDrivenStateMachine Machine { get; }
    }

    /// <summary>Runs a state machine on a GameObject: started and registered while enabled, stopped while disabled.</summary>
    /// <remarks>
    /// Optional. Derive one non-generic component per context type and build the context once:
    /// <code>
    /// public sealed class CharacterStateMachine : StateMachineHost&lt;CharacterContext&gt;
    /// {
    ///     protected override CharacterContext CreateContext() => new CharacterContext(gameObject);
    /// }
    /// </code>
    /// Disabling the component calls the active state's <c>OnExit</c>, so a pooled character comes back clean.
    /// During a scene unload, components the context points to may already be destroyed by then, so shutdown
    /// <c>OnExit</c> code should only undo the state's own effects.
    /// </remarks>
    public abstract class StateMachineHost<TContext> : MonoBehaviour, IStateMachineHost where TContext : class
    {
        [SerializeField]
        [Tooltip("The compiled state machine graph to run.")]
        StateMachineAsset _stateMachine;

        /// <summary>The running machine, or null before the component first wakes up.</summary>
        public RuntimeStateMachine<TContext> Machine { get; private set; }

        /// <summary>The graph this component runs.</summary>
        public StateMachineAsset StateMachine
        {
            get => _stateMachine;
            internal set => _stateMachine = value; // tests assign it on an inactive object, before Awake
        }

        IDrivenStateMachine IStateMachineHost.Machine => Machine;

        /// <summary>Builds the context once, when the component wakes up. Fetch components here, never per tick.</summary>
        protected abstract TContext CreateContext();

        protected virtual void Awake()
        {
            if (_stateMachine == null)
            {
                Debug.LogError($"[{GetType().Name}] No state machine assigned on '{name}'.", this);
                enabled = false;
                return;
            }

            Machine = new RuntimeStateMachine<TContext>(_stateMachine, CreateContext())
            {
                Owner = name,
                DebugContext = gameObject,
            };
        }

        protected virtual void OnEnable()
        {
            if (Machine == null)
                return;

            Machine.Start(StateMachineDriver.Clock.Tick);
            StateMachineDriver.Register(Machine);
        }

        protected virtual void OnDisable()
        {
            if (Machine == null)
                return;

            StateMachineDriver.Unregister(Machine);
            Machine.Stop(StateMachineDriver.Clock.Tick);
        }
    }
}
