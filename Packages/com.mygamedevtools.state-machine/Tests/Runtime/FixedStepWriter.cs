using System.Collections.Generic;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Stands in for an input writer that runs in FixedUpdate.</summary>
    public sealed class FixedStepWriter : MonoBehaviour
    {
        public List<string> Log;

        void FixedUpdate() => Log?.Add($"writer {StateMachineDriver.Clock.Tick}");
    }
}
