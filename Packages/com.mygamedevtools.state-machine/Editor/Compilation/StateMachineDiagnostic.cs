namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>One problem with a graph: something the importer skips or rejects, or a build that failed.</summary>
    /// <remarks>
    /// <see cref="StateMachineGraph.Validate"/> returns them, and the importer logs the errors among them. In the
    /// graph window, each one is a marker on its state or transition.
    /// </remarks>
    public readonly struct StateMachineDiagnostic
    {
        /// <summary>What's wrong, and how to fix it.</summary>
        public readonly string Message;

        /// <summary>Whether it's an error, which leaves something out of the compiled asset or stops it running, rather than a warning.</summary>
        public readonly bool IsError;

        /// <summary>The sub-machines around the problem, outermost first, such as <c>Climb › Ledge</c>; empty on the root canvas.</summary>
        public readonly string SubMachine;

        /// <summary>The state, transition or condition concerned, as Graph Toolkit's objects; null when it has none.</summary>
        public readonly object Context;

        /// <summary>Found by running game code, so validation in the window, which runs none, can't show it on the graph.</summary>
        internal readonly bool FromBuild;

        internal StateMachineDiagnostic(string message, object context, bool isError, string subMachine, bool fromBuild = false)
        {
            Message = message;
            Context = context;
            IsError = isError;
            SubMachine = subMachine ?? string.Empty;
            FromBuild = fromBuild;
        }

        /// <summary>The message, prefixed with the sub-machine it's in, as the importer logs it.</summary>
        public string Describe() => string.IsNullOrEmpty(SubMachine) ? Message : $"in '{SubMachine}': {Message}";

        public override string ToString() => (IsError ? "error: " : "warning: ") + Describe();
    }
}
