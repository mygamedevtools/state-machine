using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.AssetImporters;

namespace MyGameDevTools.StateMachine.Samples.Editor
{
    /// <summary>A breakable box's graph type. Every box in the scene runs the same compiled graph, each with its own runner.</summary>
    [Serializable]
    [StateMachine(Extension, StateMachineOptions.DisableAutoInclusionOfStatesFromStateMachineAssembly)]
    public sealed class BoxGraph : StateMachineGraph<BoxContext>
    {
        public const string Extension = "boxfsm";

        [MenuItem("Assets/Create/My State Machine Samples/Box State Machine")]
        static void Create() => PromptInProjectBrowserToCreateNewAsset<BoxGraph>("Box");
    }

    [ScriptedImporter(1, BoxGraph.Extension)]
    public sealed class BoxGraphImporter : StateMachineImporter<BoxGraph> { }

    [Serializable, UseWithStateMachine(typeof(BoxGraph)), State("Box", null, "Intact", StateMachineStyle.PlainState)]
    public sealed class BoxIntactNode : State, IStateBuilder<BoxContext>
    {
        public RuntimeState<BoxContext> Build() => new BoxIntact();
    }

    [Serializable, UseWithStateMachine(typeof(BoxGraph)), State("Box", null, "Struck", StateMachineStyle.PlainState)]
    public sealed class BoxStruckNode : State, IStateBuilder<BoxContext>
    {
        public const string ShakeTicksOption = "Shake Ticks";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<int>(ShakeTicksOption).WithDefaultValue(8).WithTooltip("How long the box shakes after a hit.").Build();

        public RuntimeState<BoxContext> Build() => new BoxStruck(this.Option<int>(ShakeTicksOption));
    }

    [Serializable, UseWithStateMachine(typeof(BoxGraph)), State("Box", null, "Broken", StateMachineStyle.PlainState)]
    public sealed class BoxBrokenNode : State, IStateBuilder<BoxContext>
    {
        public const string DebrisTicksOption = "Debris Ticks";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<int>(DebrisTicksOption).WithDefaultValue(90).WithTooltip("How long the pieces fly before they're gone.").Build();

        public RuntimeState<BoxContext> Build() => new BoxBroken(this.Option<int>(DebrisTicksOption));
    }

    [Serializable, UseWithStateMachine(typeof(BoxGraph)), State("Box", null, "Respawning", StateMachineStyle.PlainState)]
    public sealed class BoxRespawningNode : State, IStateBuilder<BoxContext>
    {
        public const string GrowTicksOption = "Grow Ticks";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<int>(GrowTicksOption).WithDefaultValue(25).WithTooltip("How long the box takes to grow back.").Build();

        public RuntimeState<BoxContext> Build() => new BoxRespawning(this.Option<int>(GrowTicksOption));
    }
}
