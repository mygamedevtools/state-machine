using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>The non-generic root of every state machine graph. The built-in states and conditions target it.</summary>
    /// <remarks>Derive from <see cref="StateMachineGraph{TContext}"/> instead.</remarks>
    [Serializable]
    public abstract class StateMachineGraph : Unity.GraphToolkit.Editor.StateMachine
    {
        private protected StateMachineGraph() { }

        /// <summary>The context type the graph's states and conditions are built for.</summary>
        public abstract Type ContextType { get; }

        internal abstract bool BuildsState(IState state);
        internal abstract RuntimeState BuildState(IState state);
        internal abstract bool BuildsCondition(ICondition condition);
        internal abstract RuntimeCondition BuildCondition(ICondition condition);

        /// <summary>The game's <c>ContextValues&lt;TContext&gt;</c> types: none, one, or (an error) several.</summary>
        internal abstract IReadOnlyList<Type> FindValuesTypes();

        /// <summary>
        /// Creates a graph asset at <paramref name="path"/> that already has an Entry and an Any State, so a new graph
        /// starts with the two states every machine is built around.
        /// </summary>
        public static TGraph CreateAsset<TGraph>(string path) where TGraph : StateMachineGraph, new()
        {
            TGraph graph = StateMachineDatabase.CreateStateMachine<TGraph>(path);
            graph.UndoBeginRecordStateMachine("Create State Machine");
            graph.AddState(new Entry { Position = new Vector2(0f, 0f) });
            graph.AddState(new AnyState { Position = new Vector2(0f, 160f) });
            graph.UndoEndRecordStateMachine();
            StateMachineDatabase.SaveStateMachine(graph);
            return graph;
        }

        /// <summary>
        /// Like <c>StateMachineDatabase.PromptInProjectBrowserToCreateNewAsset</c>: starts naming a new graph in the
        /// selected Project folder, and creates it, with an Entry and an Any State, once it's named.
        /// </summary>
        public static void PromptInProjectBrowserToCreateNewAsset<TGraph>(string defaultName = "New State Machine") where TGraph : StateMachineGraph, new()
        {
            string extension = typeof(TGraph).GetCustomAttribute<StateMachineAttribute>()?.Extension
                ?? throw new InvalidOperationException($"{typeof(TGraph).Name} has no [StateMachine] attribute, so it has no file extension.");

            var action = ScriptableObject.CreateInstance<CreateGraphAction>();
            action.Create = path => CreateAsset<TGraph>(path);
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(default, action, $"{defaultName}.{extension}", null, null);
        }

        sealed class CreateGraphAction : AssetCreationEndAction
        {
            [NonSerialized] public Func<string, StateMachineGraph> Create;

            public override void Action(EntityId entityId, string pathName, string resourceFile)
            {
                if (Create == null)
                    return; // a domain reload happened while the name was being typed

                string path = AssetDatabase.GenerateUniqueAssetPath(pathName);
                Create(path);
                ProjectWindowUtil.ShowCreatedAsset(AssetDatabase.LoadMainAssetAtPath(path));
            }
        }

        /// <summary>Every problem the importer finds in this graph, warnings included, without importing it.</summary>
        /// <remarks>
        /// It compiles the whole graph from its root, even when called on a sub-machine, and runs the game's
        /// <c>Build()</c> methods as the importer does, so it also reports a build that throws. Use it in a test to
        /// keep a graph clean:
        /// <code>Assert.IsEmpty(StateMachineGraph.Validate("Assets/Characters/Player.charfsm").Where(d =&gt; d.IsError));</code>
        /// </remarks>
        public IReadOnlyList<StateMachineDiagnostic> Validate()
        {
            var diagnostics = new List<StateMachineDiagnostic>();
            StateMachineCompiler.Compile(FindRoot(), invokeBuilders: true, diagnostics);
            return diagnostics;
        }

        /// <summary>Loads the graph stored at <paramref name="assetPath"/> and returns every problem the importer finds in it.</summary>
        public static IReadOnlyList<StateMachineDiagnostic> Validate(string assetPath)
        {
            StateMachineGraph graph = StateMachineDatabase.LoadStateMachine<StateMachineGraph>(assetPath)
                ?? throw new ArgumentException($"'{assetPath}' isn't a state machine graph.", nameof(assetPath));
            return graph.Validate();
        }

        /// <summary>Styles the graph, and reports on it every problem the importer would skip or reject.</summary>
        /// <remarks>
        /// A sub-machine is a graph of its own that Graph Toolkit validates separately, but its problems often depend
        /// on its surroundings, such as which exits its box routes. So every canvas compiles the whole graph from its
        /// root, as the importer does, and shows the problems that belong on it.
        /// </remarks>
        public override void OnStateMachineChanged(StateMachineLogger logger)
        {
            StateMachineStyle.Apply(this);

            StateMachineGraph root = FindRoot();
            var diagnostics = new List<StateMachineDiagnostic>();
            StateMachineCompiler.Compile(root, invokeBuilders: false, diagnostics);

            foreach (StateMachineDiagnostic diagnostic in diagnostics)
            {
                // Without a state or transition to attach to, a message only reaches the console, on every edit.
                if (diagnostic.Context == null || !BelongsHere(diagnostic.Context, root))
                    continue;

                if (diagnostic.IsError)
                    logger.LogError(diagnostic.Message, diagnostic.Context);
                else
                    logger.LogWarning(diagnostic.Message, diagnostic.Context);
            }
        }

        /// <summary>The graph this one is stored in: itself, unless it's a sub-machine, which lives in its root graph's file.</summary>
        internal StateMachineGraph FindRoot()
        {
            if (AssetGuid != default)
                return this;

            string path = StateMachineDatabase.GetStateMachineAssetPath(this);
            return string.IsNullOrEmpty(path) ? this : StateMachineDatabase.LoadStateMachine<StateMachineGraph>(path) ?? this;
        }

        bool BelongsHere(object context, StateMachineGraph root)
        {
            Unity.GraphToolkit.Editor.StateMachine owner = context switch
            {
                IState state => state.StateMachine,
                ITransition transition => transition.FromState?.StateMachine,
                _ => root,
            };
            return owner != null && owner.ID == ID;
        }
    }

    /// <summary>A state machine graph whose states and conditions build runtime objects for <typeparamref name="TContext"/>.</summary>
    /// <remarks>
    /// Declare one per kind of character, with its file extension, and a matching importer:
    /// <code>
    /// [Serializable, StateMachine("charfsm")]
    /// class CharacterFsm : StateMachineGraph&lt;CharacterContext&gt;
    /// {
    ///     [MenuItem("Assets/Create/Character State Machine")]
    ///     static void Create() =&gt; PromptInProjectBrowserToCreateNewAsset&lt;CharacterFsm&gt;(); // starts with Entry and Any State
    /// }
    ///
    /// [ScriptedImporter(1, "charfsm")]
    /// class CharacterFsmImporter : StateMachineImporter&lt;CharacterFsm&gt; { }
    /// </code>
    /// </remarks>
    [Serializable]
    public abstract class StateMachineGraph<TContext> : StateMachineGraph where TContext : class
    {
        public sealed override Type ContextType => typeof(TContext);

        internal sealed override bool BuildsState(IState state) => state is IStateBuilder<TContext>;

        internal sealed override RuntimeState BuildState(IState state) => ((IStateBuilder<TContext>)state).Build();

        internal sealed override bool BuildsCondition(ICondition condition) => condition is IConditionBuilder<TContext>;

        internal sealed override RuntimeCondition BuildCondition(ICondition condition) => ((IConditionBuilder<TContext>)condition).Build();

        internal sealed override IReadOnlyList<Type> FindValuesTypes()
        {
            var types = new List<Type>();
            foreach (Type type in UnityEditor.TypeCache.GetTypesDerivedFrom<ContextValues<TContext>>())
            {
                if (!type.IsAbstract && !type.ContainsGenericParameters)
                    types.Add(type);
            }

            return types;
        }

        /// <summary>Offers the Blackboard exactly the types the context's values use, so every variable an author creates can bind.</summary>
        protected override IEnumerable<Type> BuildAvailableVariableTypes()
        {
            IReadOnlyList<Type> valuesTypes = FindValuesTypes();
            if (valuesTypes.Count != 1)
                return Array.Empty<Type>();

            var types = new List<Type>();
            foreach (ContextValueDefinition definition in ContextValueBinding.Definitions(valuesTypes[0]))
            {
                if (!types.Contains(definition.Type))
                    types.Add(definition.Type);
            }

            return types;
        }
    }
}
