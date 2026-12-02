using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Every Graph Toolkit internal the package's authoring API reaches by reflection, in one place.
    /// </summary>
    /// <remarks>
    /// The toolkit's state machine API has no public way yet to create a sub-machine, to set a condition's
    /// comparison, or to title a state so the title saves. Each member here is what the graph window's own commands
    /// use. A Unity update may rename them: <see cref="Missing"/> names what's gone, and an editor test fails on it,
    /// so the break shows up in the package's tests rather than in a consumer's tool.
    /// </remarks>
    [NoAutoStaticsCleanup] // a reflection cache, safe to keep across play sessions
    static class GraphToolkitInternals
    {
        const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static readonly Assembly s_toolkit = typeof(Unity.GraphToolkit.Editor.StateMachine).Assembly;

        static readonly FieldInfo s_stateMachineModel = typeof(Unity.GraphToolkit.Editor.StateMachine).GetField("m_Implementation", Instance);
        static readonly Type s_graphModel = s_toolkit.GetType("Unity.GraphToolkit.Editor.GraphModel");
        static readonly Type s_graphElementModel = s_toolkit.GetType("Unity.GraphToolkit.Editor.GraphElementModel");
        static readonly Type s_spawnFlags = s_toolkit.GetType("Unity.GraphToolkit.Editor.SpawnFlags");
        static readonly MethodInfo s_createLocalSubgraph = s_graphModel?.GetMethod("CreateLocalSubgraph", Instance);
        static readonly MethodInfo s_createSubgraphNode = s_graphModel?.GetMethod("CreateSubgraphNode", Instance);
        static readonly MethodInfo s_createSubgraphNodeFromSelection = s_graphModel?.GetMethod("CreateSubgraphNodeFromSelection", Instance);
        static readonly PropertyInfo s_allowSubgraphCreation = s_graphModel?.GetProperty("AllowSubgraphCreation", Instance);

        static readonly MethodInfo s_stateModel = typeof(State).GetMethod("GetImplementation", Instance);
        static readonly PropertyInfo s_nodeTitle = s_toolkit.GetType("Unity.GraphToolkit.Editor.AbstractNodeModel")
            ?.GetProperty("Title", Instance | BindingFlags.DeclaredOnly);

        static readonly FieldInfo s_conditionModel = typeof(Condition).GetField("m_Implementation", Instance);
        static readonly PropertyInfo s_conditionComparison = s_conditionModel?.FieldType.GetProperty("Comparison", Instance);

        /// <summary>The internals this Editor no longer has, by name; empty when everything the package uses was found.</summary>
        internal static List<string> Missing()
        {
            var missing = new List<string>();
            void Check(object member, string name)
            {
                if (member == null)
                    missing.Add(name);
            }

            Check(s_stateMachineModel, "StateMachine.m_Implementation");
            Check(s_graphModel, "GraphModel");
            Check(s_graphElementModel, "GraphElementModel");
            Check(s_spawnFlags, "SpawnFlags");
            Check(s_createLocalSubgraph, "GraphModel.CreateLocalSubgraph");
            Check(s_createSubgraphNode, "GraphModel.CreateSubgraphNode");
            Check(s_createSubgraphNodeFromSelection, "GraphModel.CreateSubgraphNodeFromSelection");
            Check(s_allowSubgraphCreation, "GraphModel.AllowSubgraphCreation");
            Check(s_stateModel, "State.GetImplementation");
            Check(s_nodeTitle, "AbstractNodeModel.Title");
            Check(s_conditionModel, "Condition.m_Implementation");
            Check(s_conditionComparison, "Condition model's Comparison");
            if (s_conditionComparison != null && !s_conditionComparison.CanWrite)
                missing.Add("Condition model's Comparison setter");
            return missing;
        }

        static void Require(object member, string name)
        {
            if (member == null)
                throw new InvalidOperationException(
                    $"This Editor's Graph Toolkit no longer has '{name}', which the state machine package uses to author graphs from code. Update the package.");
        }

        static object ModelOf(Unity.GraphToolkit.Editor.StateMachine stateMachine)
        {
            Require(s_stateMachineModel, "StateMachine.m_Implementation");
            return s_stateMachineModel.GetValue(stateMachine)
                ?? throw new InvalidOperationException($"'{stateMachine.Name}' isn't loaded as a graph yet.");
        }

        static object ModelOf(State state)
        {
            Require(s_stateModel, "State.GetImplementation");
            return s_stateModel.Invoke(state, null)
                ?? throw new InvalidOperationException($"'{state.Title}' isn't in a graph yet: add it with AddState first.");
        }

        internal static bool AllowsSubgraphs(Unity.GraphToolkit.Editor.StateMachine stateMachine)
        {
            Require(s_allowSubgraphCreation, "GraphModel.AllowSubgraphCreation");
            return (bool)s_allowSubgraphCreation.GetValue(ModelOf(stateMachine));
        }

        /// <summary>What "Create Local Subgraph" does on an empty canvas: a new local subgraph, and its box at <paramref name="position"/>.</summary>
        internal static void CreateEmptySubMachine(Unity.GraphToolkit.Editor.StateMachine parent, string name, Vector2 position)
        {
            Require(s_createLocalSubgraph, "GraphModel.CreateLocalSubgraph");
            Require(s_createSubgraphNode, "GraphModel.CreateSubgraphNode");
            Require(s_spawnFlags, "SpawnFlags");

            object model = ModelOf(parent);
            object subgraph = s_createLocalSubgraph.Invoke(model, new object[] { model.GetType(), name, null });
            s_createSubgraphNode.Invoke(model, new[] { subgraph, position, default(Hash128), Enum.Parse(s_spawnFlags, "Default") });
        }

        /// <summary>Throws unless <see cref="CreateSubMachineFromStates"/> can run: lets a caller check before it edits anything.</summary>
        internal static void RequireSubMachineFromStates()
        {
            Require(s_stateMachineModel, "StateMachine.m_Implementation");
            Require(s_stateModel, "State.GetImplementation");
            Require(s_createLocalSubgraph, "GraphModel.CreateLocalSubgraph");
            Require(s_createSubgraphNodeFromSelection, "GraphModel.CreateSubgraphNodeFromSelection");
            Require(s_graphElementModel, "GraphElementModel");
        }

        /// <summary>
        /// What "Create Local Subgraph" does with a selection: the states and the transitions between them move into a
        /// new local subgraph, keeping their options and conditions under new IDs, and transitions that crossed the
        /// selection's edge are attached to the new box.
        /// </summary>
        internal static void CreateSubMachineFromStates(Unity.GraphToolkit.Editor.StateMachine parent, IReadOnlyList<State> states, string name, Vector2 position)
        {
            RequireSubMachineFromStates();

            object model = ModelOf(parent);
            Type listType = typeof(List<>).MakeGenericType(s_graphElementModel);
            var selection = (IList)Activator.CreateInstance(listType);
            foreach (State state in states)
                selection.Add(ModelOf(state));

            object subgraph = s_createLocalSubgraph.Invoke(model, new object[] { model.GetType(), name, null });
            s_createSubgraphNodeFromSelection.Invoke(model, new[]
            {
                subgraph, selection, position, Hash128.Compute(Guid.NewGuid().ToString()), Activator.CreateInstance(listType), new List<string>(),
            });
        }

        /// <summary>Titles a state the way renaming it in the graph does, so the title saves.</summary>
        internal static void SetTitle(State state, string title)
        {
            Require(s_nodeTitle, "AbstractNodeModel.Title");
            s_nodeTitle.SetValue(ModelOf(state), title);
        }

        /// <summary>Sets a condition's comparison the way its dropdown does. The condition must already be in a rule.</summary>
        internal static void SetComparison(Condition condition, ConditionComparison comparison)
        {
            Require(s_conditionModel, "Condition.m_Implementation");
            Require(s_conditionComparison, "Condition model's Comparison");
            object model = s_conditionModel.GetValue(condition)
                ?? throw new InvalidOperationException($"The {condition.GetType().Name} isn't in a rule yet: add it to a rule's conditions first, then set its comparison.");
            s_conditionComparison.SetValue(model, comparison);
        }
    }
}
