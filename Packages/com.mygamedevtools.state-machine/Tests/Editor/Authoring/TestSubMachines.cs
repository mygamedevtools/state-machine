using System;
using System.Linq;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Creates local sub-machines from code, for tests.</summary>
    /// <remarks>
    /// Graph Toolkit can read subgraph states through its public API (<see cref="ISubgraphState"/>) but has no public
    /// way to create one: authors use "Create Local Subgraph" in the window. This calls the two internal methods that
    /// command uses, so it may need updating with the Editor. Nothing outside the tests depends on it.
    /// </remarks>
    public static class TestSubMachines
    {
        const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>Adds an empty local sub-machine named <paramref name="name"/> to <paramref name="parent"/> and returns its box.</summary>
        /// <remarks>Call it inside the parent's undo recording, like any other edit.</remarks>
        public static IState Add(Unity.GraphToolkit.Editor.StateMachine parent, string name, Vector2 position = default)
        {
            object model = typeof(Unity.GraphToolkit.Editor.StateMachine).GetField("m_Implementation", Instance)?.GetValue(parent)
                ?? throw new InvalidOperationException("Graph Toolkit's state machine no longer has the field these tests use to create sub-machines.");
            Type modelType = model.GetType();
            Type spawnFlags = typeof(Unity.GraphToolkit.Editor.StateMachine).Assembly.GetType("Unity.GraphToolkit.Editor.SpawnFlags");

            object subgraph = modelType.GetMethod("CreateLocalSubgraph", Instance).Invoke(model, new object[] { modelType, name, null });
            modelType.GetMethod("CreateSubgraphNode", Instance).Invoke(model, new[] { subgraph, position, default(Hash128), Enum.Parse(spawnFlags, "Default") });

            return parent.GetStates().Last(s => s is ISubgraphState && s.Title == name);
        }

        /// <summary>The state machine inside a box made by <see cref="Add"/>.</summary>
        public static Unity.GraphToolkit.Editor.StateMachine Inside(IState box) => ((ISubgraphState)box).GetSubgraphAsStateMachine();
    }
}
