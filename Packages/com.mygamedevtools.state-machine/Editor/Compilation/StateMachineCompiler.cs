using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;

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
        internal readonly struct Diagnostic
        {
            public readonly string Message;
            public readonly object Context;
            public readonly bool IsError;

            /// <summary>Found by running game code, so validation, which runs none, can't show it on the graph.</summary>
            public readonly bool FromBuild;

            public Diagnostic(string message, object context, bool isError, bool fromBuild = false)
            {
                Message = message;
                Context = context;
                IsError = isError;
                FromBuild = fromBuild;
            }

            public override string ToString() => (IsError ? "error: " : "warning: ") + Message;
        }

        public static StateMachineAssetBuilder Compile(StateMachineGraph graph, bool invokeBuilders, List<Diagnostic> diagnostics)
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
            readonly StateMachineGraph _graph;
            readonly bool _invokeBuilders;
            readonly List<Diagnostic> _diagnostics;
            readonly StateMachineAssetBuilder _builder = new StateMachineAssetBuilder();
            readonly Dictionary<IState, int> _indices = new Dictionary<IState, int>();
            readonly List<IState> _built = new List<IState>();
            readonly Dictionary<int, RuntimeState> _runtimes = new Dictionary<int, RuntimeState>();
            readonly string _context;
            IReadOnlyList<ContextValueDefinition> _values;
            Type _valuesType;
            bool _valuesResolved;

            public Walk(StateMachineGraph graph, bool invokeBuilders, List<Diagnostic> diagnostics)
            {
                _graph = graph;
                _invokeBuilders = invokeBuilders;
                _diagnostics = diagnostics;
                _context = graph.ContextType.Name;
            }

            void Error(string message, object context) => _diagnostics.Add(new Diagnostic(message, context, true));
            void Warning(string message, object context) => _diagnostics.Add(new Diagnostic(message, context, false));
            void BuildError(string message, object context) => _diagnostics.Add(new Diagnostic(message, context, true, fromBuild: true));
            void BuildWarning(string message, object context) => _diagnostics.Add(new Diagnostic(message, context, false, fromBuild: true));

            static string Describe(object context) => context switch
            {
                IState state => state.Title,
                ICondition condition => condition.GetType().Name,
                _ => context?.ToString(),
            };

            public StateMachineAssetBuilder Run()
            {
                _builder.GraphId = _graph.ID;
                List<IState> states = _graph.GetStates().ToList();
                List<IState> entries = states.Where(s => s is Entry).ToList();
                List<IState> anyStates = states.Where(s => s is AnyState).ToList();

                foreach (IState state in states)
                {
                    if (state is Entry || state is AnyState)
                        continue;
                    AddState(state);
                }

                // A brand-new graph has nothing to report on yet.
                if (entries.Count == 0 && states.Count > 0)
                    Error("This state machine has no Entry state, so it has nowhere to start. Add an Entry and give it an Always transition.", states.FirstOrDefault());
                for (int i = 1; i < entries.Count; i++)
                    Error("A state machine has exactly one Entry. Remove this one.", entries[i]);

                if (entries.Count > 0)
                {
                    bool hasFallback = CompileRules(entries[0], StateMachineAssetBuilder.Entry, canTransitionToSelf: false);
                    if (!hasFallback)
                        Error("Entry needs a transition whose only condition is Always, so the machine always has a state to start in.", entries[0]);
                }

                foreach (IState anyState in anyStates)
                    CompileRules(anyState, StateMachineAssetBuilder.AnyState, ((AnyState)anyState).CanTransitionToSelf);

                foreach (IState state in _built)
                    CompileRules(state, _indices[state], canTransitionToSelf: false);

                return _builder;
            }

            void AddState(IState state)
            {
                if (!_graph.BuildsState(state))
                {
                    Error($"'{state.Title}' ({state.GetType().Name}) doesn't build a runtime state for {_context}: implement IStateBuilder<{_context}>.", state);
                    return;
                }

                RuntimeState runtime = _invokeBuilders ? Invoke(() => _graph.BuildState(state), state, "state") : Placeholder.State;
                if (runtime == null)
                    return;

                int index = _builder.AddState(state.Title, runtime, state.ID);
                _indices[state] = index;
                _runtimes[index] = runtime;
                _built.Add(state);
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

            /// <returns>Whether the state got a fallback.</returns>
            bool CompileRules(IState from, int fromIndex, bool canTransitionToSelf)
            {
                bool hasFallback = false;
                foreach (ITransition transition in from.GetOutgoingTransitions())
                {
                    IState to = transition.ToState;
                    string label = $"{from.Title} → {to?.Title}";
                    if (to == null || !_indices.TryGetValue(to, out int toIndex))
                    {
                        if (to is Entry || to is AnyState)
                            Warning($"'{label}' leads into {to.Title}, which can't be entered. The transition is ignored.", transition);
                        continue; // a state that doesn't build is already reported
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
                            if (fromIndex == StateMachineAssetBuilder.AnyState)
                                Error($"Any State can't have an Always transition ('{label}'): it would fire from every state on every tick.", transition);
                            else if (fromIndex != StateMachineAssetBuilder.Entry)
                                Error($"'{from.Title}' can't have an Always transition ('{label}'): only Entry can. To leave the state when it finishes, use When Done.", transition);
                            else if (hasFallback)
                                Error($"Entry has more than one Always transition. Keep one: it's the only one ever taken.", transition);
                            else
                            {
                                _builder.SetFallback(fromIndex, toIndex, transition.ID);
                                hasFallback = true;
                            }

                            continue;
                        }

                        if (Contains<WhenDoneCondition>(root))
                        {
                            if (fromIndex == StateMachineAssetBuilder.Entry)
                            {
                                Error($"Entry can't use When Done ('{label}'): no state has run yet, so nothing can be done. Use Always or another condition.", transition);
                                continue;
                            }

                            // Only the built state can tell whether it ever finishes; validation runs no game code.
                            if (_runtimes.TryGetValue(fromIndex, out RuntimeState runtime) && _invokeBuilders && !runtime.CanFinish)
                                BuildWarning($"'{label}' waits for When Done, but {runtime.GetType().Name} never finishes: override Progress or IsDone in it, or use another condition.", transition);
                        }

                        if (!TryCompile(root, out int node, out string problem))
                        {
                            Warning($"Skipped a rule on '{label}': {problem}", transition);
                            continue;
                        }

                        _builder.AddRule(fromIndex, toIndex, node, canTransitionToSelf, transition.ID);
                    }
                }

                return hasFallback;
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

            bool TryCompileTicksVsVariable(TicksInStateVariableCondition condition, out int node, out string problem)
            {
                node = -1;
                if (!condition.Value.isValid)
                {
                    problem = "Ticks In State vs Variable has no variable: pick an int Blackboard variable in its row.";
                    return false;
                }

                IVariable variable = _graph.GetVariables().FirstOrDefault(v => v.ID == condition.Value);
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
