using MyGameDevTools.FixedInput;
using UnityEngine;

namespace MyGameDevTools.StateMachine.FixedInput
{
    /// <summary>Stamps state machine ticks with fixed-input's clock, so a condition's <c>Peek(info.Tick)</c> sees intents set for the same step.</summary>
    /// <remarks>
    /// This assembly compiles only when fixed-input is installed, and installs this clock at startup. Fixed-input's
    /// tick advances at the end of the fixed phase and the driver runs in the middle of it, so during the step
    /// <see cref="MyFixedTick.Current"/> is the step being simulated.
    /// </remarks>
    public sealed class FixedInputClock : IStateMachineClock
    {
        public uint Tick => MyFixedTick.Current;

        // After the driver's own reset at SubsystemRegistration, and before any scene object starts a machine.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Install()
        {
            if (!StateMachineDriver.HasCustomClock)
                StateMachineDriver.Clock = new FixedInputClock();
        }
    }
}
