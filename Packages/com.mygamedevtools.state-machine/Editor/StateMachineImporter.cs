using System.Collections.Generic;
using System.IO;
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

            var diagnostics = new List<StateMachineCompiler.Diagnostic>();
            StateMachineAssetBuilder builder = StateMachineCompiler.Compile(graph, invokeBuilders: true, diagnostics);

            // Produced even when the graph has problems, so references to it survive while it's being fixed.
            StateMachineAsset asset = builder.Build(Path.GetFileNameWithoutExtension(ctx.assetPath));

            // Structural problems are already markers on the graph, and a brand-new graph has nothing in it yet, so
            // only problems found by running game code reach the console.
            foreach (StateMachineCompiler.Diagnostic diagnostic in diagnostics)
            {
                if (!diagnostic.FromBuild)
                    continue;
                if (diagnostic.IsError)
                    ctx.LogImportError($"{ctx.assetPath}: {diagnostic.Message}");
                else
                    ctx.LogImportWarning($"{ctx.assetPath}: {diagnostic.Message}");
            }

            ctx.AddObjectToAsset("StateMachine", asset);
            ctx.SetMainObject(asset);
        }
    }
}
