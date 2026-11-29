namespace MyGameDevTools.StateMachine
{
    /// <summary>A monotonic count of fixed simulation steps, which the driver stamps every tick with.</summary>
    /// <remarks>
    /// Point <see cref="StateMachineDriver.Clock"/> at the clock a project already owns, so that state machines and
    /// anything else that stamps steps agree on what "this step" is. When fixed-input is installed, its clock is
    /// used automatically.
    /// </remarks>
    public interface IStateMachineClock
    {
        /// <summary>The step being simulated during the fixed phase; the next one to simulate outside it.</summary>
        uint Tick { get; }
    }

    /// <summary>The default clock: counts fixed steps, advancing at the end of the fixed-update phase.</summary>
    public sealed class CountingClock : IStateMachineClock
    {
        public uint Tick { get; private set; }

        internal void Advance() => Tick = unchecked(Tick + 1);

        internal void Reset() => Tick = 0;
    }
}
