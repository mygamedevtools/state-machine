namespace MyGameDevTools.StateMachine
{
    /// <summary>What the driver needs from a machine, whatever its context type.</summary>
    internal interface IDrivenStateMachine
    {
        /// <summary>The machine's index in the driver's registry, or -1 when not registered.</summary>
        int DriverSlot { get; set; }

        bool IsRunning { get; }

        string Name { get; }

        StateMachineAsset Asset { get; }

        int ActiveState { get; }

        uint EnteredTick { get; }

        UnityEngine.Hash128 LastTransitionId { get; }

        /// <summary>How many authored transitions the last transition went through: more than one when it crossed Entry or Exit nodes.</summary>
        int LastTransitionCount { get; }

        UnityEngine.Hash128 GetLastTransitionId(int index);

        /// <summary>The context, for editor tooling that reads its values without knowing its type.</summary>
        object Context { get; }

        System.Type ContextType { get; }

        void Tick(uint tick);

        void Frame(uint tick);
    }
}
