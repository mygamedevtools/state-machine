using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.AssetImporters;

namespace MyGameDevTools.StateMachine.Samples.Editor
{
    /// <summary>Ellen's state machine graph type: its states and conditions build runtime objects for <see cref="EllenContext"/>.</summary>
    /// <remarks>
    /// Ellen's and the boxes' graph types share an assembly, so both turn off auto-inclusion and their nodes name
    /// their graph with <c>[UseWithStateMachine]</c>. Otherwise each graph's Add menu would offer the other's states.
    /// </remarks>
    [Serializable]
    [StateMachine(Extension, StateMachineOptions.DisableAutoInclusionOfStatesFromStateMachineAssembly)]
    public sealed class EllenGraph : StateMachineGraph<EllenContext>
    {
        public const string Extension = "ellenfsm";

        [MenuItem("Assets/Create/My State Machine Samples/Ellen State Machine")]
        static void Create() => PromptInProjectBrowserToCreateNewAsset<EllenGraph>("Ellen");
    }

    /// <summary>Compiles <c>.ellenfsm</c> graphs. Its own class, because an importer's extension is fixed when it compiles.</summary>
    [ScriptedImporter(1, EllenGraph.Extension)]
    public sealed class EllenGraphImporter : StateMachineImporter<EllenGraph> { }
}
