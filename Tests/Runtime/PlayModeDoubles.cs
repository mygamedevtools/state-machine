using System;
using System.Collections.Generic;

namespace MyGameDevTools.StateMachine.Tests
{
    public sealed class PlayContext
    {
        public readonly List<string> Log;

        public PlayContext(List<string> log) => Log = log;
    }

    [Serializable]
    public sealed class LogState : RuntimeState<PlayContext>
    {
        public override void OnEnter(PlayContext context, in StateInfo info) => context.Log.Add("enter");
        public override void OnTick(PlayContext context, in StateInfo info) => context.Log.Add($"machine {info.Tick}");
        public override void OnExit(PlayContext context, in StateInfo info) => context.Log.Add($"exit next {info.Next}");
    }
}
