using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// The package's canvas menu entries: one creates a Blackboard variable for every context value the graph
    /// doesn't have yet, the others toggle live highlighting and its following of the active state.
    /// </summary>
    static class StateMachineCanvasMenu
    {
        [StateMachineMenu(typeof(StateMachineGraph))]
        static void AddEntries(StateMachineMenuContext context)
        {
            if (context.ClickedObject != null || !(context.StateMachine is StateMachineGraph graph))
                return;

            List<ContextValueDefinition> missing = Missing(graph);
            if (missing.Count > 0)
                context.AppendAction($"Add Context Values ({missing.Count})", () => AddMissing(graph));

            bool highlighting = LiveHighlighter.Enabled;
            context.AppendAction(highlighting ? "Turn Off Live Highlighting" : "Turn On Live Highlighting", () => LiveHighlighter.Enabled = !highlighting);

            bool following = CanvasFollow.Enabled;
            context.AppendAction(following ? "Stop Following the Active State" : "Follow the Active State", () => CanvasFollow.Enabled = !following);
        }

        internal static List<ContextValueDefinition> Missing(StateMachineGraph graph)
        {
            IReadOnlyList<Type> types = graph.FindValuesTypes();
            if (types.Count != 1)
                return new List<ContextValueDefinition>();

            var existing = new HashSet<string>(graph.GetVariables().Select(v => v.Name));
            return ContextValueBinding.Definitions(types[0]).Where(d => !existing.Contains(d.Name)).ToList();
        }

        internal static void AddMissing(StateMachineGraph graph)
        {
            List<ContextValueDefinition> missing = Missing(graph);
            if (missing.Count == 0)
                return;

            graph.UndoBeginRecordStateMachine("Add Context Values");
            foreach (ContextValueDefinition definition in missing)
                graph.CreateVariable(definition.Name, definition.Type, Activator.CreateInstance(definition.Type), VariableKind.Local);
            graph.UndoEndRecordStateMachine();
        }
    }
}
