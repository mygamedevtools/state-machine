namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Runs a test graph on a GameObject, for checks that need play mode and selection.</summary>
    public sealed class RecordingStateMachineHost : StateMachineHost<RecordingContext>
    {
        public RecordingContext Context { get; private set; }

        protected override RecordingContext CreateContext() => Context = new RecordingContext();
    }
}
