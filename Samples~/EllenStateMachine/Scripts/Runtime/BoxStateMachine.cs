using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Runs a box's graph. Every box in the scene shares the same compiled graph; each has its own runner.</summary>
    [AddComponentMenu("My State Machine/Samples/Box State Machine")]
    [RequireComponent(typeof(BoxBody))]
    public sealed class BoxStateMachine : StateMachineHost<BoxContext>
    {
        protected override BoxContext CreateContext() => new BoxContext(gameObject);
    }
}
