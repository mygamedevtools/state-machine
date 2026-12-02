using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEditor.AssetImporters;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Compiles a state machine graph into a <see cref="StateMachineAsset"/>, which becomes the graph file's main object.</summary>
    /// <remarks>
    /// The extension is fixed when the importer compiles, so each graph type needs a one-line importer of its own:
    /// <code>
    /// [ScriptedImporter(1, "charfsm")]
    /// class CharacterFsmImporter : StateMachineImporter&lt;CharacterFsm&gt; { }
    /// </code>
    /// Graphs reimport on their own when code that builds or runs them changes, so a compiled asset never runs
    /// stale states.
    /// </remarks>
    public abstract class StateMachineImporter<TGraph> : ScriptedImporter where TGraph : StateMachineGraph
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnCustomDependency(StateMachineCodeDependency.Name);

            TGraph graph = StateMachineDatabase.LoadStateMachineForImporter<TGraph>(ctx.assetPath);
            if (graph == null)
            {
                ctx.LogImportError($"Couldn't load '{ctx.assetPath}' as a {typeof(TGraph).Name}.");
                return;
            }

            var diagnostics = new List<StateMachineDiagnostic>();
            StateMachineAssetBuilder builder = StateMachineCompiler.Compile(graph, invokeBuilders: true, diagnostics);

            // Produced even when the graph has problems, so references to it survive while it's being fixed.
            StateMachineAsset asset = builder.Build(Path.GetFileNameWithoutExtension(ctx.assetPath));

            // Every error reaches the console, so a graph saved, or reimported by an upgrade, with something left out
            // of its compiled asset is never silent. Structural warnings stay markers on the graph; only those found
            // by running game code, which the window can't show, are logged too. A graph that has nothing but its
            // starting Entry and Any State isn't finished yet, so it reports nothing.
            bool started = HasStarted(graph);
            foreach (StateMachineDiagnostic diagnostic in diagnostics)
            {
                if (diagnostic.IsError && (started || diagnostic.FromBuild))
                    ctx.LogImportError($"{ctx.assetPath}: {diagnostic.Describe()}");
                else if (!diagnostic.IsError && diagnostic.FromBuild)
                    ctx.LogImportWarning($"{ctx.assetPath}: {diagnostic.Describe()}");
            }

            ctx.AddObjectToAsset("StateMachine", asset);
            ctx.SetMainObject(asset);
        }

        /// <summary>Whether the graph has anything beyond the Entry and Any State a new graph starts with.</summary>
        static bool HasStarted(StateMachineGraph graph)
        {
            foreach (IState state in graph.GetStates())
            {
                if (!(state is Entry) && !(state is AnyState))
                    return true;
                if (state.GetOutgoingTransitions().Any())
                    return true;
            }

            return false;
        }
    }
}
