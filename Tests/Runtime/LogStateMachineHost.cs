using System.Collections.Generic;

namespace MyGameDevTools.StateMachine.Tests
{
    public sealed class LogStateMachineHost : StateMachineHost<PlayContext>
    {
        public List<string> Log = new List<string>();

        protected override PlayContext CreateContext() => new PlayContext(Log);
    }
}
