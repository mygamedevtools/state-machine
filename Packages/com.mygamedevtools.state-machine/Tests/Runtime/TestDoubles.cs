using System;
using System.Collections.Generic;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>A context that records every callback, so tests can assert exact order.</summary>
    public sealed class RecordingContext
    {
        public readonly List<string> Log = new List<string>();
        public readonly HashSet<string> Flags = new HashSet<string>();
        public readonly Dictionary<string, uint> Presses = new Dictionary<string, uint>();
        public int Health = 10;
        public float Speed;
        public TestStance Stance;

        public void Press(string name, uint tick) => Presses[name] = tick;
        public bool IsPressed(string name, uint tick) => Presses.TryGetValue(name, out uint set) && set == tick;
    }

    public sealed class OtherContext { }

    public enum TestStance { Idle, Guard, Lunge = 7 }

    [Serializable]
    public sealed class RecordingValues : ContextValues<RecordingContext>
    {
        protected override void Define(Builder b)
        {
            b.Bool("IsAttacking", c => c.Flags.Contains("attacking"));
            b.Int("Health", c => c.Health);
            b.Float("Speed", c => c.Speed);
            b.Enum("Stance", c => c.Stance);
        }
    }

    [Serializable]
    public sealed class RecordingState : RuntimeState<RecordingContext>
    {
        public string Name;

        public RecordingState(string name) => Name = name;

        public override void OnEnter(RecordingContext context, in StateInfo info) => context.Log.Add($"{Name}.Enter(prev {info.Previous})");
        public override void OnTick(RecordingContext context, in StateInfo info) => context.Log.Add($"{Name}.Tick({info.Tick}, +{info.TicksInState})");
        public override void OnFrame(RecordingContext context, in StateInfo info) => context.Log.Add($"{Name}.Frame");
        public override void OnExit(RecordingContext context, in StateInfo info) => context.Log.Add($"{Name}.Exit(next {info.Next})");
    }

    [Serializable]
    public sealed class OtherContextState : RuntimeState<OtherContext> { }

    /// <summary>A state that knows its length: it reports its progress, so it's done once that many ticks have run.</summary>
    [Serializable]
    public sealed class TimedState : RuntimeState<RecordingContext>
    {
        public uint Length;

        public TimedState(uint length) => Length = length;

        public override float? Progress(RecordingContext context, in StateInfo info) => info.TicksInState / (float)Length;
    }

    /// <summary>A state that finishes on something other than time: once a named flag is set on the context.</summary>
    [Serializable]
    public sealed class FlagDoneState : RuntimeState<RecordingContext>
    {
        public string Flag;

        public FlagDoneState(string flag) => Flag = flag;

        public override bool IsDone(RecordingContext context, in StateInfo info) => context.Flags.Contains(Flag);
    }

    /// <summary>True while a named flag is set on the context.</summary>
    [Serializable]
    public sealed class FlagCondition : RuntimeCondition<RecordingContext>
    {
        public string Flag;

        public FlagCondition(string flag) => Flag = flag;

        public override bool Evaluate(RecordingContext context, in StateInfo info) => context.Flags.Contains(Flag);
    }

    /// <summary>A one-shot press: peeks in Evaluate, consumes in OnTaken, the way a fixed-input reader would.</summary>
    [Serializable]
    public sealed class PressCondition : RuntimeCondition<RecordingContext>
    {
        public string Press;

        public PressCondition(string press) => Press = press;

        public override bool Evaluate(RecordingContext context, in StateInfo info) => context.IsPressed(Press, info.Tick);

        public override void OnTaken(RecordingContext context, in StateInfo info)
        {
            context.Log.Add($"{Press}.Taken");
            context.Presses.Remove(Press);
        }
    }
}
