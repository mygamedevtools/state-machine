using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;
using UnityEditor.AssetImporters;

namespace MyGameDevTools.StateMachine.Tests
{
    [Serializable, StateMachine(Extension, StateMachineOptions.SupportsSubgraphs)]
    public sealed class TestGraph : StateMachineGraph<RecordingContext>
    {
        public const string Extension = "smtestgraph";
    }

    [ScriptedImporter(1, TestGraph.Extension)]
    public sealed class TestGraphImporter : StateMachineImporter<TestGraph> { }

    /// <summary>A graph declared without sub-machine support.</summary>
    [Serializable, StateMachine(Extension)]
    public sealed class TestFlatGraph : StateMachineGraph<RecordingContext>
    {
        public const string Extension = "smtestflatgraph";
    }

    /// <summary>A state whose runtime counterpart logs under the name set in its option.</summary>
    [Serializable]
    public sealed class NamedState : State, IStateBuilder<RecordingContext>
    {
        public const string NameOption = "Log Name";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<string>(NameOption).WithDefaultValue("Unnamed").Build();

        public RuntimeState<RecordingContext> Build() => new RecordingState(this.Option<string>(NameOption));
    }

    /// <summary>A state that knows its length, two ticks, so When Done passes for it.</summary>
    [Serializable]
    public sealed class TimedStateNode : State, IStateBuilder<RecordingContext>
    {
        public RuntimeState<RecordingContext> Build() => new TimedState(2);
    }

    [Serializable, Condition("Flag")]
    public sealed class FlagConditionNode : Condition<string>, IConditionBuilder<RecordingContext>
    {
        public RuntimeCondition<RecordingContext> Build() => new FlagCondition(Value);
    }

    [Serializable, Condition("Press")]
    public sealed class PressConditionNode : Condition<string>, IConditionBuilder<RecordingContext>
    {
        public RuntimeCondition<RecordingContext> Build() => new PressCondition(Value);
    }

    /// <summary>An Entry with hooks: its sub-machine's runtime hooks log under the name set in its option.</summary>
    [Serializable]
    public sealed class HooksEntry : Entry, IStateBuilder<RecordingContext>
    {
        public const string NameOption = "Log Name";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<string>(NameOption).WithDefaultValue("Hooks").Build();

        public RuntimeState<RecordingContext> Build() => new RecordingState(this.Option<string>(NameOption));
    }

    /// <summary>Offered to the graph by auto-inclusion, but builds nothing.</summary>
    [Serializable]
    public sealed class NotBuildingState : State { }

    [Serializable]
    public sealed class UnserializableRuntimeState : State, IStateBuilder<RecordingContext>
    {
        public RuntimeState<RecordingContext> Build() => new Unserializable();

        public sealed class Unserializable : RuntimeState<RecordingContext> { }
    }

    [Serializable]
    public sealed class ThrowingBuildState : State, IStateBuilder<RecordingContext>
    {
        public RuntimeState<RecordingContext> Build() => throw new InvalidOperationException("no config");
    }
}
