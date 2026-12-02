namespace MyGameDevTools.StateMachine
{
    /// <summary>What the runner knows about the current step, passed to every state and condition callback.</summary>
    /// <remarks>
    /// Machine facts live here, never in the context: the context belongs to the game, this belongs to the runner.
    /// It is passed with <c>in</c>, so reading it copies nothing and allocates nothing.
    /// </remarks>
    public readonly struct StateInfo
    {
        /// <summary>No state: the previous state of the initial state, or the next state when the machine stops.</summary>
        public const int None = -1;

        /// <summary>The fixed step being simulated.</summary>
        public readonly uint Tick;

        /// <summary>The step the active state was entered on.</summary>
        public readonly uint EnteredTick;

        /// <summary>
        /// In <c>OnEnter</c>, the index of the state that was left, or <see cref="None"/> for the initial state. In a
        /// sub-machine Entry's conditions, the state the transition into the sub-machine is leaving.
        /// </summary>
        public readonly int Previous;

        /// <summary>In <c>OnExit</c>, the index of the state about to be entered, or <see cref="None"/> when the machine stops.</summary>
        public readonly int Next;

        /// <summary>How many steps have passed since the active state was entered. Zero on the step it was entered.</summary>
        public uint TicksInState => unchecked(Tick - EnteredTick);

        internal StateInfo(uint tick, uint enteredTick, int previous, int next)
        {
            Tick = tick;
            EnteredTick = enteredTick;
            Previous = previous;
            Next = next;
        }

        public override string ToString() => $"tick {Tick}, {TicksInState} ticks in state";
    }
}
