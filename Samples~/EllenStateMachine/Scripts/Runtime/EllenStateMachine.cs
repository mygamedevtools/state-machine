using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Runs Ellen's graph while this component is enabled.</summary>
    [AddComponentMenu("My State Machine/Samples/Ellen State Machine")]
    [RequireComponent(typeof(EllenInput), typeof(EllenBody))]
    public sealed class EllenStateMachine : StateMachineHost<EllenContext>
    {
        protected override EllenContext CreateContext() => new EllenContext(gameObject);
    }
}
