using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Turns an authored graph into a <see cref="StateMachineAssetBuilder"/>, reporting everything it skips.</summary>
    /// <remarks>
    /// The importer and the graph's validation share this walk, so the markers in the graph window always describe
    /// exactly what the importer will do. Validation passes <c>invokeBuilders: false</c>, so no game code runs on
    /// every edit.
    /// </remarks>
    internal static class StateMachineCompiler
    {
        public static StateMachineAssetBuilder Compile(StateMachineGraph graph, bool invokeBuilders, List<StateMachineDiagnostic> diagnostics)
        {
            return new Walk(graph, invokeBuilders, diagnostics).Run();
        }

        internal static bool IsFallback(ITransitionRule rule) =>
            rule.RootCondition is IGroupCondition { Count: 1 } root && root.Get(0) is AlwaysCondition;

        /// <summary>Whether <paramref name="condition"/> is a <typeparamref name="T"/>, or a group with one somewhere inside.</summary>
        static bool Contains<T>(ICondition condition) where T : ICondition
        {
            if (condition is T)
                return true;
            if (condition is IGroupCondition group)
                for (int i = 0; i < group.Count; i++)
                    if (Contains<T>(group.Get(i)))
                        return true;
            return false;
        }

        sealed class Walk
        {
            /// <summary>One canvas: the root graph or a sub-machine's, and what the first pass found on it.</summary>
            sealed class Canvas
            {
                public Unity.GraphToolkit.Editor.StateMachine Graph;
                public int SubMachine;

                /// <summary>The box this canvas belongs to, on its parent's canvas; null for the root.</summary>
                public IState Box;

                /// <summary>The canvas the box is drawn on; null for the root.</summary>
                public Canvas Parent;

                public string Name;
                public readonly List<IState> Entries = new List<IState>();
                public readonly List<IState> AnyStates = new List<IState>();
                public readonly List<Exit> Exits = new List<Exit>();
                public readonly List<IState> Boxes = new List<IState>();
                public readonly List<IState> States = new List<IState>();
                public readonly Dictionary<string, int> ExitsByName = new Dictionary<string, int>(StringComparer.Ordinal);
            }

            /// <summary>Where the rule being compiled is drawn from, which decides what its conditions may read.</summary>
            struct RuleContext
            {
                public RuleSource Source;

                /// <summary>The sub-machine Ticks In Sub-Machine reads, or <see cref="StateInfo.None"/> where it can't be used.</summary>
                public int TimedSubMachine;

                /// <summary>For a rule from a box, its sub-machine's canvas, whose exits Exited Via names; otherwise null.</summary>
                public Canvas Box;

                /// <summary>The canvas the rule is drawn on, whose Blackboard its variable conditions refer to.</summary>
                public Canvas Canvas;

                public string Label;
            }

            readonly StateMachineGraph _graph;
            readonly bool _invokeBuilders;
            readonly List<StateMachineDiagnostic> _diagnostics;
            readonly StateMachineAssetBuilder _builder = new StateMachineAssetBuilder();
            readonly Dictionary<IState, int> _indices = new Dictionary<IState, int>();
            readonly Dictionary<int, RuntimeState> _runtimes = new Dictionary<int, RuntimeState>();
            readonly Dictionary<IState, Canvas> _boxes = new Dictionary<IState, Canvas>();
            readonly Dictionary<IState, int> _exits = new Dictionary<IState, int>();
            readonly Dictionary<Hash128, (int Index, Canvas Canvas, IState State)> _statesById = new Dictionary<Hash128, (int, Canvas, IState)>();
            readonly List<Canvas> _canvases = new List<Canvas>();
            readonly HashSet<Hash128> _visited = new HashSet<Hash128>();

            /// <summary>Per canvas, by its graph's ID, the path of box titles that leads to it; empty for the root.</summary>
            readonly Dictionary<Hash128, string> _paths = new Dictionary<Hash128, string>();

            /// <summary>Per exit, the transitions from its box whose only condition is Exited Via naming it.</summary>
            readonly Dictionary<int, List<ITransition>> _plainRoutes = new Dictionary<int, List<ITransition>>();

            readonly string _context;
            IReadOnlyList<ContextValueDefinition> _values;
            Type _valuesType;
            bool _valuesResolved;
            RuleContext _rule;

            public Walk(StateMachineGraph graph, bool invokeBuilders, List<StateMachineDiagnostic> diagnostics)
            {
                _graph = graph;
                _invokeBuilders = invokeBuilders;
                _diagnostics = diagnostics;
                _context = graph.ContextType.Name;
            }

            void Error(string message, object context) => Report(message, context, true, false);
            void Warning(string message, object context) => Report(message, context, false, false);
            void BuildError(string message, object context) => Report(message, context, true, true);
            void BuildWarning(string message, object context) => Report(message, context, false, true);

            void Report(string message, object context, bool isError, bool fromBuild) =>
                _diagnostics.Add(new StateMachineDiagnostic(message, context, isError, SubMachineOf(context), fromBuild));

            /// <summary>The path of the sub-machine <paramref name="context"/> is drawn in, such as "Climb › Ledge"; empty on the root canvas.</summary>
            string SubMachineOf(object context)
            {
                Unity.GraphToolkit.Editor.StateMachine owner = context switch
                {
                    IState state => state.StateMachine,
                    ITransition transition => transition.FromState?.StateMachine,
                    Condition condition => condition.StateMachine,
                    _ => null,
                };
                return owner != null && _paths.TryGetValue(owner.ID, out string path) ? path : string.Empty;
            }

            static string Describe(object context) => context switch
            {
                Exit exit => $"Exit '{exit.Name}'",
                IState state => state.Title,
                ICondition condition => condition.GetType().Name,
                _ => context?.ToString(),
            };

            public StateMachineAssetBuilder Run()
            {
                _builder.GraphId = _graph.ID;
                Collect(_graph, StateMachineAssetBuilder.Root, null, null);

                foreach (Canvas canvas in _canvases)
                    CompileCanvas(canvas);

                CheckExitsAreRouted();
                return _builder;
            }

            /// <summary>The first pass: every state, box and exit gets its index before any rule refers to one.</summary>
            Canvas Collect(Unity.GraphToolkit.Editor.StateMachine graph, int subMachine, IState box, Canvas parent)
            {
                var canvas = new Canvas { Graph = graph, SubMachine = subMachine, Box = box, Parent = parent, Name = box?.Title };
                _canvases.Add(canvas);
                string parentPath = box != null && _paths.TryGetValue(box.StateMachine.ID, out string outer) ? outer : string.Empty;
                _paths[graph.ID] = box == null ? string.Empty : parentPath.Length == 0 ? box.Title : $"{parentPath} › {box.Title}";
                List<IState> states = graph.GetStates().ToList();

                foreach (IState state in states)
                {
                    switch (state)
                    {
                        case Entry _: canvas.Entries.Add(state); break;
                        case AnyState _: canvas.AnyStates.Add(state); break;
                        case Exit exit: canvas.Exits.Add(exit); break;
                        case ISubgraphState _: canvas.Boxes.Add(state); break;
                        default: AddState(state, subMachine, canvas); break;
                    }
                }

                CheckEntries(canvas, states);
                AddExits(canvas);

                foreach (IState boxState in canvas.Boxes)
                {
                    Unity.GraphToolkit.Editor.StateMachine inner = ((ISubgraphState)boxState).GetSubgraphAsStateMachine();
                    if (inner == null)
                    {
                        Error($"'{boxState.Title}' has no state machine inside it. Give it one, or remove it.", boxState);
                        continue;
                    }

                    if (inner.AssetGuid != default)
                    {
                        Error($"'{boxState.Title}' uses a state machine from another file. Only sub-machines stored in this graph are supported: unpack it to a local subgraph.", boxState);
                        continue;
                    }

                    if (!(inner is StateMachineGraph innerGraph) || innerGraph.ContextType != _graph.ContextType)
                    {
                        Error($"'{boxState.Title}' holds a state machine that isn't a {_graph.GetType().Name}, so its states can't run on a {_context}.", boxState);
                        continue;
                    }

                    if (!_visited.Add(inner.ID))
                    {
                        Error($"'{boxState.Title}' holds a state machine that already appears around it.", boxState);
                        continue;
                    }

                    int nested = _builder.AddSubMachine(boxState.Title, subMachine, boxState.ID);
                    _boxes[boxState] = Collect(inner, nested, boxState, canvas);
                }

                return canvas;
            }

            void CheckEntries(Canvas canvas, List<IState> states)
            {
                if (canvas.Box == null)
                {
                    // A brand-new graph has nothing to report on yet.
                    if (canvas.Entries.Count == 0 && states.Count > 0)
                        Error("This state machine has no Entry state, so it has nowhere to start. Add an Entry and give it an Always transition.", states.FirstOrDefault());
                }
                else if (canvas.Entries.Count == 0)
                {
                    Error($"'{canvas.Name}' has no Entry, so it has nowhere to start. Open it, add an Entry and give it an Always transition.", canvas.Box);
                }

                string machine = canvas.Box == null ? "A state machine" : $"'{canvas.Name}'";
                for (int i = 1; i < canvas.Entries.Count; i++)
                    Error($"{machine} has exactly one Entry. Remove this one.", canvas.Entries[i]);

                if (canvas.Entries.Count > 0)
                    AddHooks(canvas.Entries[0], canvas.SubMachine);
            }

            /// <summary>A custom Entry that builds a runtime state gives its machine enter, tick and exit hooks.</summary>
            void AddHooks(IState entry, int subMachine)
            {
                if (!_graph.BuildsState(entry))
                {
                    if (entry.GetType() != typeof(Entry))
                        Warning($"'{entry.Title}' ({entry.GetType().Name}) is a custom Entry but doesn't build hooks for {_context}: implement IStateBuilder<{_context}>, or use the plain Entry.", entry);
                    return;
                }

                RuntimeState hooks = _invokeBuilders ? Invoke(() => _graph.BuildState(entry), entry, "state") : Placeholder.State;
                if (hooks != null)
                    _builder.SetHooks(subMachine, hooks);
            }

            void AddExits(Canvas canvas)
            {
                foreach (Exit exit in canvas.Exits)
                {
                    if (canvas.Box == null)
                    {
                        Error("An Exit only works inside a sub-machine: the root machine has nothing to exit to. Remove it.", exit);
                        continue;
                    }

                    // Routes follow exits by ID, so two with one title still work; they just can't be told apart.
                    string name = exit.Name;
                    if (canvas.ExitsByName.ContainsKey(name))
                        Warning($"'{canvas.Name}' already has an Exit titled '{name}'. Rename one, so its routes and its row can be told apart.", exit);

                    int index = _builder.AddExit(canvas.SubMachine, name);
                    canvas.ExitsByName[name] = index;
                    _exits[exit] = index;
                }
            }

            void AddState(IState state, int subMachine, Canvas canvas)
            {
                if (!_graph.BuildsState(state))
                {
                    Error($"'{state.Title}' ({state.GetType().Name}) doesn't build a runtime state for {_context}: implement IStateBuilder<{_context}>.", state);
                    return;
                }

                RuntimeState runtime = _invokeBuilders ? Invoke(() => _graph.BuildState(state), state, "state") : Placeholder.State;
                if (runtime == null)
                    return;

                int index = _builder.AddState(state.Title, runtime, state.ID, subMachine);
                _indices[state] = index;
                _statesById[state.ID] = (index, canvas, state);
                _runtimes[index] = runtime;
                canvas.States.Add(state);
            }

            T Invoke<T>(Func<T> build, object context, string kind) where T : class
            {
                T built;
                try
                {
                    built = build();
                }
                catch (Exception exception)
                {
                    BuildError($"Building the runtime {kind} for '{Describe(context)}' threw {exception.GetType().Name}: {exception.Message}", context);
                    return null;
                }

                if (built == null)
                {
                    BuildError($"Build() on '{Describe(context)}' returned null instead of a runtime {kind}.", context);
                    return null;
                }

                if (!built.GetType().IsSerializable)
                {
                    BuildError($"{built.GetType().Name}, built by '{Describe(context)}', isn't [Serializable], so the compiled asset can't store it. Mark the class [Serializable].", context);
                    return null;
                }

                return built;
            }

            /// <summary>The second pass: every transition drawn on one canvas.</summary>
            void CompileCanvas(Canvas canvas)
            {
                int subMachine = canvas.SubMachine;
                if (canvas.Entries.Count > 0)
                {
                    bool hasFallback = CompileRules(canvas.Entries[0], canvas, RuleSource.EntryOf(subMachine), StateInfo.None, null, canTransitionToSelf: false);
                    if (!hasFallback)
                        Error(canvas.Box == null
                            ? "Entry needs a transition whose only condition is Always, so the machine always has a state to start in."
                            : $"The Entry of '{canvas.Name}' needs a transition whose only condition is Always, so the sub-machine always has a state to start in.",
                            canvas.Entries[0]);
                }

                foreach (IState anyState in canvas.AnyStates)
                    CompileRules(anyState, canvas, RuleSource.AnyStateOf(subMachine), subMachine, null, ((AnyState)anyState).CanTransitionToSelf);

                foreach (IState state in canvas.States)
                    CompileRules(state, canvas, RuleSource.State(_indices[state]), subMachine, null, canTransitionToSelf: false);

                foreach (IState box in canvas.Boxes)
                {
                    if (_boxes.TryGetValue(box, out Canvas inner))
                        CompileRules(box, canvas, RuleSource.SubMachine(inner.SubMachine), inner.SubMachine, inner, canTransitionToSelf: false);
                }

                foreach (Exit exit in canvas.Exits)
                {
                    foreach (ITransition transition in exit.GetOutgoingTransitions())
                        Warning($"'{Describe(exit)} → {transition.ToState?.Title}' leaves an Exit, which hands over to the sub-machine's box instead. The transition is ignored.", transition);
                }
            }

            bool TryTarget(IState to, out RuleTarget target)
            {
                if (to != null && _indices.TryGetValue(to, out int state))
                {
                    target = RuleTarget.State(state);
                    return true;
                }

                if (to != null && _boxes.TryGetValue(to, out Canvas inner))
                {
                    target = RuleTarget.SubMachine(inner.SubMachine);
                    return true;
                }

                if (to != null && _exits.TryGetValue(to, out int exit))
                {
                    target = RuleTarget.Exit(exit);
                    return true;
                }

                target = RuleTarget.None;
                return false;
            }

            /// <returns>Whether the source got a fallback.</returns>
            bool CompileRules(IState from, Canvas canvas, RuleSource source, int timedSubMachine, Canvas box, bool canTransitionToSelf)
            {
                bool hasFallback = false;
                bool routesWaysIn = source.Kind == RuleSource.SourceKind.Entry && canvas.Box != null;
                var waysIn = new List<(ICondition Way, string Label)>(); // Entry rules that test where it's entered from, alone
                foreach (ITransition transition in from.GetOutgoingTransitions())
                {
                    IState to = transition.ToState;
                    string label = $"{Describe(from)} → {Describe(to)}";
                    if (!TryTarget(to, out RuleTarget target))
                    {
                        if (to is Entry || to is AnyState)
                            Warning($"'{label}' leads into {to.Title}, which can't be entered. The transition is ignored.", transition);
                        continue; // a state that doesn't build, a broken box or a duplicate exit is already reported
                    }

                    if (source.Kind == RuleSource.SourceKind.Entry && target.Kind == RuleTargetKind.Exit)
                    {
                        Error($"'{label}' would leave '{canvas.Name}' as soon as it's entered. Lead Entry to a state.", transition);
                        continue;
                    }

                    foreach (ITransitionRule rule in transition.GetRules())
                    {
                        if (!rule.Enabled)
                            continue;

                        var root = rule.RootCondition as IGroupCondition;
                        if (root == null || root.Count == 0)
                        {
                            Warning($"A rule on '{label}' has no conditions, so it never fires. Add conditions.", transition);
                            continue;
                        }

                        if (IsFallback(rule))
                        {
                            if (source.Kind == RuleSource.SourceKind.AnyState)
                                Error($"Any State can't have an Always transition ('{label}'): it would fire from every state on every tick.", transition);
                            else if (source.Kind == RuleSource.SourceKind.State)
                                Error($"'{from.Title}' can't have an Always transition ('{label}'): only Entry can. To leave the state when it finishes, use When Done.", transition);
                            else if (source.Kind == RuleSource.SourceKind.SubMachine)
                                Error($"'{from.Title}' can't have an Always transition ('{label}'): only Entry can. Route each of its exits with a transition whose only condition is Exited Via.", transition);
                            else if (hasFallback)
                                Error($"{(canvas.Box == null ? "Entry" : $"The Entry of '{canvas.Name}'")} has more than one Always transition. Keep one: it's the only one ever taken.", transition);
                            else
                            {
                                _builder.SetFallback(source, target, transition.ID);
                                hasFallback = true;
                            }

                            continue;
                        }

                        if (Contains<WhenDoneCondition>(root))
                        {
                            if (source.Kind == RuleSource.SourceKind.Entry)
                            {
                                Error($"Entry can't use When Done ('{label}'): no state {(canvas.Box == null ? "has run" : $"inside '{canvas.Name}' has run")} yet, so nothing can be done. Use Always or another condition.", transition);
                                continue;
                            }

                            if (source.Kind == RuleSource.SourceKind.SubMachine)
                            {
                                Error($"'{label}' can't use When Done: on a box it asks whichever state is active inside '{from.Title}', so it fires as soon as that one finishes. To leave '{from.Title}' when it's finished, lead its states to an Exit.", transition);
                                continue;
                            }

                            // Only the built state can tell whether it ever finishes; validation runs no game code.
                            if (source.Kind == RuleSource.SourceKind.State && _invokeBuilders && _runtimes.TryGetValue(source.Index, out RuntimeState runtime) && !runtime.CanFinish)
                                BuildWarning($"'{label}' waits for When Done, but {runtime.GetType().Name} never finishes: override Progress or IsDone in it, or use another condition.", transition);
                        }

                        _rule = new RuleContext
                        {
                            Source = source,
                            TimedSubMachine = source.Kind == RuleSource.SourceKind.Entry ? StateInfo.None : timedSubMachine,
                            Box = box,
                            Canvas = canvas,
                            Label = label,
                        };

                        if (!TryCompile(root, out int node, out string problem))
                        {
                            Warning($"Skipped a rule on '{label}': {problem}", transition);
                            continue;
                        }

                        _builder.AddRule(source, target, node, canTransitionToSelf, transition.ID);

                        if (routesWaysIn)
                        {
                            (ICondition _, string Label) earlier = waysIn.FirstOrDefault(w => Catches(w.Way, root, canvas));
                            if (earlier.Label != null)
                                Warning($"A rule on '{label}' is never taken: '{earlier.Label}' was created first and always takes the way in it tests.", transition);
                            else if (root.Count == 1 && (root.Get(0) is EnteredFromCondition || root.Get(0) is EnteredViaCondition))
                                waysIn.Add((root.Get(0), label));
                        }

                        int plainExit = source.Kind == RuleSource.SourceKind.SubMachine ? _builder.PlainRouteExit(node) : StateInfo.None;
                        if (plainExit != StateInfo.None)
                        {
                            if (!_plainRoutes.TryGetValue(plainExit, out List<ITransition> routes))
                                _plainRoutes[plainExit] = routes = new List<ITransition>();
                            routes.Add(transition);
                        }
                    }
                }

                return hasFallback;
            }

            /// <summary>
            /// Whether an earlier Entry rule that tests only <paramref name="way"/> passes whenever the rule
            /// <paramref name="root"/> does, so that rule is never taken: it tests the same way in, or one way in of
            /// the state Entered From names, along with anything else.
            /// </summary>
            static bool Catches(ICondition way, IGroupCondition root, Canvas canvas)
            {
                if (root.Count != 1 && root.Operation != GroupConditionOperation.And)
                    return false;

                for (int i = 0; i < root.Count; i++)
                {
                    switch (way, root.Get(i))
                    {
                        case (EnteredFromCondition fromA, EnteredFromCondition fromB) when fromA.Value == fromB.Value:
                        case (EnteredViaCondition viaA, EnteredViaCondition viaB) when viaA.Value == viaB.Value:
                            return true;
                        case (EnteredFromCondition from, EnteredViaCondition via) when via.Value.isValid:
                            // A plain state is active while its own transition into the box is taken.
                            IState leaves = canvas.Parent?.Graph.GetStates().FirstOrDefault(s => s.GetOutgoingTransitions().Any(t => t.ID == via.Value));
                            if (leaves != null && !(leaves is AnyState) && !(leaves is Entry) && !(leaves is ISubgraphState) && leaves.ID == from.Value)
                                return true;
                            break;
                    }
                }

                return false;
            }

            /// <summary>
            /// Every exit needs somewhere it's sure to go: a transition from its box whose only condition is Exited Via
            /// naming it. Routes that test more come first, so that one is the exit's default; a second is never taken.
            /// </summary>
            void CheckExitsAreRouted()
            {
                foreach (Canvas canvas in _canvases)
                {
                    foreach (Exit exit in canvas.Exits)
                    {
                        if (canvas.Box == null || !_exits.TryGetValue(exit, out int index))
                            continue;

                        if (!_plainRoutes.TryGetValue(index, out List<ITransition> routes))
                        {
                            Error($"Nothing is sure to leave '{canvas.Name}' through Exit '{exit.Name}'. Give the '{canvas.Name}' box a transition whose only condition is Exited Via '{exit.Name}'.", exit);
                            continue;
                        }

                        for (int i = 1; i < routes.Count; i++)
                            Warning($"'{canvas.Name} → {routes[i].ToState?.Title}' routes Exit '{exit.Name}' with Exited Via alone, like '{canvas.Name} → {routes[0].ToState?.Title}', which was created first and is always taken instead.", routes[i]);
                    }
                }
            }

            bool TryCompile(ICondition condition, out int node, out string problem)
            {
                node = -1;
                switch (condition)
                {
                    case IGroupCondition group:
                    {
                        if (group.Count == 0)
                        {
                            problem = "it has an empty group, which never passes.";
                            return false;
                        }

                        var children = new int[group.Count];
                        for (int i = 0; i < children.Length; i++)
                        {
                            if (!TryCompile(group.Get(i), out children[i], out problem))
                                return false;
                        }

                        node = group.Operation == GroupConditionOperation.Or ? _builder.Or(children) : _builder.And(children);
                        problem = null;
                        return true;
                    }

                    case TicksInStateCondition ticks:
                        if (ticks.Value < 0)
                        {
                            problem = $"Ticks In State compares against {ticks.Value}, but a state can't have run for a negative number of ticks.";
                            return false;
                        }

                        node = _builder.TicksInState(ContextValueBinding.ToRuntime(ticks.Comparison), (uint)ticks.Value);
                        problem = null;
                        return true;

                    case TicksInStateVariableCondition ticksVsVariable:
                        return TryCompileTicksVsVariable(ticksVsVariable, out node, out problem);

                    case TicksInSubMachineCondition ticksInSubMachine:
                        if (_rule.TimedSubMachine == StateInfo.None)
                        {
                            problem = "Ticks In Sub-Machine can't be used on Entry: the sub-machine hasn't started yet.";
                            return false;
                        }

                        if (ticksInSubMachine.Value < 0)
                        {
                            problem = $"Ticks In Sub-Machine compares against {ticksInSubMachine.Value}, but a sub-machine can't have run for a negative number of ticks.";
                            return false;
                        }

                        node = _builder.TicksInSubMachine(ContextValueBinding.ToRuntime(ticksInSubMachine.Comparison), (uint)ticksInSubMachine.Value, _rule.TimedSubMachine);
                        problem = null;
                        return true;

                    case ExitedViaCondition exitedVia:
                        return TryCompileExitedVia(exitedVia, out node, out problem);

                    case EnteredFromCondition enteredFrom:
                        return TryCompileEnteredFrom(enteredFrom, out node, out problem);

                    case EnteredViaCondition enteredVia:
                        return TryCompileEnteredVia(enteredVia, out node, out problem);

                    case AlwaysCondition _:
                        problem = "Always must be the only condition in its rule.";
                        return false;

                    case WhenDoneCondition _:
                        node = _builder.WhenDone();
                        problem = null;
                        return true;

                    case IVariableCondition variable:
                        return TryCompileVariable(variable, out node, out problem);
                }

                if (!_graph.BuildsCondition(condition))
                {
                    problem = $"'{condition.GetType().Name}' doesn't build a runtime condition for {_context}: implement IConditionBuilder<{_context}>.";
                    return false;
                }

                RuntimeCondition runtime = _invokeBuilders ? Invoke(() => _graph.BuildCondition(condition), condition, "condition") : Placeholder.Condition;
                if (runtime == null)
                {
                    problem = "its condition couldn't be built (see the error on it).";
                    return false;
                }

                node = _builder.Condition(runtime);
                problem = null;
                return true;
            }

            bool TryCompileExitedVia(ExitedViaCondition condition, out int node, out string problem)
            {
                node = -1;
                Canvas box = _rule.Box;
                if (box == null)
                {
                    problem = "Exited Via only works on a transition leaving a sub-machine's box.";
                    return false;
                }

                if (!condition.Value.isValid)
                {
                    problem = box.Exits.Count == 0
                        ? $"'{box.Name}' has no Exit yet. Add one inside it, then pick it in Exited Via's row."
                        : "Exited Via has no Exit: pick one in its row.";
                    return false;
                }

                // The condition follows the Exit by ID, so renaming the Exit keeps it attached.
                Exit exit = box.Exits.FirstOrDefault(e => e.ID == condition.Value);
                if (exit == null)
                {
                    Canvas other = _canvases.FirstOrDefault(c => c.Exits.Any(e => e.ID == condition.Value));
                    problem = other != null
                        ? $"Exited Via names Exit '{other.Exits.First(e => e.ID == condition.Value).Name}' of '{other.Name}', not one of '{box.Name}': pick another in its row."
                        : "Exited Via names an Exit that was deleted: pick another in its row.";
                    return false;
                }

                if (!_exits.TryGetValue(exit, out int index))
                {
                    problem = $"Exit '{exit.Name}' couldn't be compiled (see the problem on it).";
                    return false;
                }

                node = _builder.ExitedVia(index);
                problem = null;
                return true;
            }

            bool TryCompileEnteredFrom(EnteredFromCondition condition, out int node, out string problem)
            {
                node = -1;
                Canvas canvas = _rule.Canvas;
                if (_rule.Source.Kind != RuleSource.SourceKind.Entry || canvas?.Box == null)
                {
                    problem = _rule.Source.Kind == RuleSource.SourceKind.Entry
                        ? "Entered From only works on a sub-machine's Entry: this Entry runs when the machine starts, when no state has been left."
                        : "Entered From only works on a sub-machine's Entry, where it names the state the transition into the sub-machine left.";
                    return false;
                }

                if (!condition.Value.isValid)
                {
                    problem = "Entered From has no state: pick one in its row.";
                    return false;
                }

                // The condition follows the state by ID, so renaming the state keeps it attached.
                if (!_statesById.TryGetValue(condition.Value, out (int Index, Canvas Canvas, IState State) state))
                {
                    problem = "Entered From names a state that was deleted, or that doesn't build: pick another in its row.";
                    return false;
                }

                for (Canvas around = state.Canvas; around != null; around = around.Parent)
                {
                    if (around == canvas)
                    {
                        problem = $"Entered From names '{state.State.Title}', which is inside '{canvas.Name}', so no transition into '{canvas.Name}' can leave it: pick a state outside.";
                        return false;
                    }
                }

                node = _builder.EnteredFrom(state.Index);
                problem = null;
                return true;
            }

            bool TryCompileEnteredVia(EnteredViaCondition condition, out int node, out string problem)
            {
                node = -1;
                Canvas canvas = _rule.Canvas;
                if (_rule.Source.Kind != RuleSource.SourceKind.Entry || canvas?.Box == null)
                {
                    problem = _rule.Source.Kind == RuleSource.SourceKind.Entry
                        ? "Entered Via only works on a sub-machine's Entry: this Entry runs when the machine starts, when nothing has entered it."
                        : "Entered Via only works on a sub-machine's Entry, where it names a transition into the sub-machine's box.";
                    return false;
                }

                if (!condition.Value.isValid)
                {
                    problem = "Entered Via has no transition: pick one in its row.";
                    return false;
                }

                // The condition follows the transition by ID; redrawing the transition gives it a new one.
                bool leadsIn = canvas.Parent.Graph.GetStates()
                    .Any(s => s.GetOutgoingTransitions().Any(t => t.ID == condition.Value && t.ToState == canvas.Box));
                if (!leadsIn)
                {
                    problem = $"Entered Via names a transition that was deleted or redrawn, or that no longer leads into '{canvas.Name}': pick another in its row.";
                    return false;
                }

                node = _builder.EnteredVia(condition.Value);
                problem = null;
                return true;
            }

            bool TryCompileTicksVsVariable(TicksInStateVariableCondition condition, out int node, out string problem)
            {
                node = -1;
                if (!condition.Value.isValid)
                {
                    problem = "Ticks In State vs Variable has no variable: pick an int Blackboard variable in its row.";
                    return false;
                }

                // Each canvas has its own Blackboard; a sub-machine's conditions refer to its variables.
                Unity.GraphToolkit.Editor.StateMachine canvasGraph = _rule.Canvas?.Graph ?? _graph;
                IVariable variable = canvasGraph.GetVariables().FirstOrDefault(v => v.ID == condition.Value)
                    ?? _graph.GetVariables().FirstOrDefault(v => v.ID == condition.Value);
                if (variable == null)
                {
                    problem = "Ticks In State vs Variable compares with a variable that was deleted: pick another in its row.";
                    return false;
                }

                if (variable.DataType != typeof(int))
                {
                    problem = $"Ticks In State vs Variable compares with '{variable.Name}', which is now a {variable.DataType?.Name}; it needs an int.";
                    return false;
                }

                if (!ResolveValues(out problem))
                    return false;

                // The condition follows the variable by ID; the variable itself binds to a context value by name, as
                // every Blackboard variable does.
                if (!_values.Any(v => v.Name == variable.Name && v.Type == typeof(int)))
                {
                    problem = $"the variable '{variable.Name}' isn't an int value of {_valuesType.Name}. Rename it to one of: {string.Join(", ", _values.Where(v => v.Type == typeof(int)).Select(v => v.Name))}.";
                    return false;
                }

                node = _builder.TicksInState(ContextValueBinding.ToRuntime(condition.Comparison), variable.Name);
                problem = null;
                return true;
            }

            bool TryCompileVariable(IVariableCondition condition, out int node, out string problem)
            {
                node = -1;
                IVariable variable = condition.Variable;
                if (variable == null)
                {
                    problem = "a variable condition has no variable, or its variable was deleted.";
                    return false;
                }

                if (!ResolveValues(out problem))
                    return false;

                ContextValueDefinition definition = null;
                foreach (ContextValueDefinition candidate in _values)
                {
                    if (candidate.Name == variable.Name)
                    {
                        definition = candidate;
                        break;
                    }
                }

                if (definition == null)
                {
                    problem = $"the variable '{variable.Name}' isn't a value of {_valuesType.Name}. Rename it to one of: {string.Join(", ", _values.Select(v => v.Name))}.";
                    return false;
                }

                if (definition.Type != variable.DataType)
                {
                    problem = $"the variable '{variable.Name}' is a {variable.DataType?.Name}, but {_valuesType.Name} declares it as a {definition.Type.Name}.";
                    return false;
                }

                ValueComparison comparison = ContextValueBinding.ToRuntime(condition.Comparison);
                object operand = condition.Value;
                switch (definition.Kind)
                {
                    case ContextValueKind.Bool:
                        if (comparison != ValueComparison.Equal && comparison != ValueComparison.NotEqual)
                        {
                            problem = $"'{variable.Name}' is a bool, so it can only be compared with = or ≠.";
                            return false;
                        }

                        node = _builder.Value(variable.Name, ContextValueKind.Bool, comparison, intOperand: operand is true ? 1 : 0);
                        break;

                    case ContextValueKind.Float:
                        node = _builder.Value(variable.Name, ContextValueKind.Float, comparison, floatOperand: operand is float f ? f : 0f);
                        break;

                    default:
                        if (!ContextValueBinding.TryGetEnumInt(operand, out int integer))
                        {
                            problem = $"the value '{variable.Name}' is compared against couldn't be read ({operand?.GetType().Name ?? "null"}).";
                            return false;
                        }

                        node = _builder.Value(variable.Name, ContextValueKind.Int, comparison, intOperand: integer);
                        break;
                }

                problem = null;
                return true;
            }

            bool ResolveValues(out string problem)
            {
                if (!_valuesResolved)
                {
                    _valuesResolved = true;
                    IReadOnlyList<Type> types = _graph.FindValuesTypes();
                    if (types.Count == 1)
                    {
                        _valuesType = types[0];
                        _values = ContextValueBinding.Definitions(_valuesType);
                        if (_invokeBuilders)
                            _builder.Values = (ContextValues)Activator.CreateInstance(_valuesType);
                    }
                    else if (types.Count > 1)
                    {
                        _values = null;
                        _valuesType = null;
                        problem = $"there are several ContextValues<{_context}> classes ({string.Join(", ", types.Select(t => t.Name))}); keep one.";
                        return false;
                    }
                }

                if (_values == null)
                {
                    problem = _valuesType == null && _graph.FindValuesTypes().Count > 1
                        ? $"there are several ContextValues<{_context}> classes; keep one."
                        : $"Blackboard variables need a ContextValues<{_context}> class declaring them, and there is none.";
                    return false;
                }

                problem = null;
                return true;
            }
        }

        /// <summary>Stand-ins for validation, which walks the graph without running game code.</summary>
        [NoAutoStaticsCleanup] // immutable, stateless singletons
        static class Placeholder
        {
            public static readonly RuntimeState State = new PlaceholderState();
            public static readonly RuntimeCondition Condition = new PlaceholderCondition();

            [Serializable] sealed class PlaceholderState : RuntimeState<object> { }

            [Serializable]
            sealed class PlaceholderCondition : RuntimeCondition<object>
            {
                public override bool Evaluate(object context, in StateInfo info) => false;
            }
        }
    }
}
