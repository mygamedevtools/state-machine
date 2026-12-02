using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Builds and edits state machine graphs from code, for tools and tests, where Graph Toolkit's public API stops short.</summary>
    /// <remarks>
    /// <para>
    /// Make each edit inside the canvas's own undo recording, as with Graph Toolkit's <c>AddState</c> and
    /// <c>Connect</c>, then save the graph:
    /// <code>
    /// graph.UndoBeginRecordStateMachine("Add Climb");
    /// IState climb = graph.AddSubMachine("Climb", new Vector2(400, 0));
    /// graph.UndoEndRecordStateMachine();
    /// StateMachineDatabase.SaveStateMachine(graph);
    /// </code>
    /// </para>
    /// <para>
    /// Some of these reach Graph Toolkit internals, the ones the graph window's own commands use. The package keeps
    /// them working with each Editor it supports, and its tests fail if an update renames one.
    /// </para>
    /// </remarks>
    public static class StateMachineAuthoring
    {
        /// <summary>Adds an empty local sub-machine named <paramref name="name"/> to <paramref name="parent"/>, and returns its box.</summary>
        /// <remarks>
        /// The canvas menu's <b>Create Local Subgraph</b>, from code. The box's state machine,
        /// <c>((ISubgraphState)box).GetSubgraphAsStateMachine()</c>, starts empty: give it an Entry with an Always
        /// transition, and an Exit for each way out. The graph's declaration needs
        /// <c>StateMachineOptions.SupportsSubgraphs</c>.
        /// </remarks>
        public static IState AddSubMachine(this Unity.GraphToolkit.Editor.StateMachine parent, string name, Vector2 position = default)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A sub-machine needs a name: it's its box's title.", nameof(name));
            RequireSubgraphs(parent);

            var before = new HashSet<IState>(parent.GetStates());
            GraphToolkitInternals.CreateEmptySubMachine(parent, name, position);
            return parent.GetStates().Single(s => s is ISubgraphState && !before.Contains(s));
        }

        /// <summary>
        /// Moves <paramref name="states"/> into a new local sub-machine named <paramref name="name"/>, keeping what the
        /// graph does, and returns the new box with what to check.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Create Local Subgraph</b> on a selection, from code, then the rewiring that keeps the graph's meaning,
        /// which the window leaves to the author:
        /// </para>
        /// <list type="bullet">
        /// <item>Transitions between the moved states move with them, conditions and all.</item>
        /// <item>A transition from a moved state to one outside now leads to an Exit named after its target, with the
        /// same rules, and the box routes that Exit to the target with Exited Via. It still fires only from the state
        /// it was drawn from, and the chain to the target is still one transition.</item>
        /// <item>A transition into a moved state now enters the box, in the same place in its caller's list. The new
        /// Entry leads to that state with Always, or, when callers led to different states, routes each caller with
        /// Entered From, and leads to the first one's state with Always. A way in Entered From can't tell apart, such
        /// as one of a caller's several ways to different states, or one from Any State, an Entry or a box, gets its
        /// own route with Entered Via.</item>
        /// <item>Variable conditions keep working: the sub-machine's Blackboard gets a variable of the same name for
        /// each, which binds to the same context value.</item>
        /// <item>Every state keeps the order of its transitions, which is their priority, inside the box and out. The
        /// toolkit's move would sort a moved state's transitions by target, put the transitions into the box last,
        /// in an order of its own, and drop a second transition between the same two moved states.</item>
        /// </list>
        /// <para>
        /// The moved states get new IDs, and so do transitions redrawn to keep their order. Call it outside any undo recording: it records its own steps, so undoing it
        /// takes several steps. Save the graph afterwards.
        /// </para>
        /// </remarks>
        public static SubMachineMove MoveIntoSubMachine(this Unity.GraphToolkit.Editor.StateMachine parent, IEnumerable<IState> states, string name, Vector2 position)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A sub-machine needs a name: it's its box's title.", nameof(name));
            RequireSubgraphs(parent);

            return SubMachineMover.Move(parent, states, name, position);
        }

        /// <summary>Titles <paramref name="state"/> the way renaming it in the graph does, so the title is saved.</summary>
        /// <remarks>
        /// Setting <c>State.Title</c> from code isn't saved, and on a state whose title the toolkit has already
        /// numbered, such as a second Exit's "Exit (1)", it doesn't even change the title in memory. Use this instead,
        /// for example to name exits "Top" and "Drop", so their Exited Via rows are readable. It works before the
        /// state is added too, which also keeps the toolkit from numbering it.
        /// </remarks>
        public static void Rename(this State state, string title)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (title == null)
                throw new ArgumentNullException(nameof(title));

            GraphToolkitInternals.SetTitle(state, title);
            state.Title = title; // the wrapper can keep a title of its own in memory; keep the two in step
        }

        /// <summary>Sets the comparison of a condition that has a comparison dropdown, such as Ticks In State, the way its dropdown does.</summary>
        /// <remarks>
        /// <c>Condition&lt;T&gt;.Comparison</c> has no public setter, and a condition only stores one once it's in a
        /// rule, so add it first:
        /// <code>
        /// var ticks = new TicksInStateCondition { Value = 1 };
        /// root.Add(ticks);
        /// ticks.SetComparison(ConditionComparison.GreaterOrEqual); // Ticks In State ≥ 1
        /// </code>
        /// For Graph Toolkit's variable conditions, pass the comparison to <c>Condition.CreateVariableCondition</c> instead.
        /// </remarks>
        public static void SetComparison<T>(this Condition<T> condition, ConditionComparison comparison)
        {
            if (condition == null)
                throw new ArgumentNullException(nameof(condition));

            GraphToolkitInternals.SetComparison(condition, comparison);
        }

        static void RequireSubgraphs(Unity.GraphToolkit.Editor.StateMachine parent)
        {
            if (!GraphToolkitInternals.AllowsSubgraphs(parent))
                throw new InvalidOperationException(
                    $"{parent.GetType().Name} doesn't support sub-machines: declare it with [StateMachine(\"…\", StateMachineOptions.SupportsSubgraphs)].");
        }
    }
}
