using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Colors the strip of every sub-machine box in this package's graph windows teal.</summary>
    /// <remarks>
    /// A box is Graph Toolkit's own subgraph state, and the toolkit ignores <c>DefaultColor</c> set on it, so
    /// <see cref="StateMachineStyle"/> can't color it the way it colors states. This colors the box's card in the
    /// window instead, a display property like every other color in the style: nothing is saved. Graph Toolkit has no
    /// public way to find the card, so it's found by its view's type name; when that changes, boxes keep the
    /// toolkit's color, and everything else works as before.
    /// </remarks>
    [InitializeOnLoad]
    [NoAutoStaticsCleanup] // holds only a timestamp
    internal static class SubMachineBoxColor
    {
        const string GraphWindowType = "GraphToolkitWindow";
        const string BoxViewType = "SubgraphStateView";
        const string StripClass = "ge-state__color-line";

        /// <summary>How often to look for boxes to color, in real seconds: often enough that a new box turns teal at once.</summary>
        const double IntervalSeconds = 0.2;

        static double s_next;

        static SubMachineBoxColor()
        {
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
        }

        static void Update()
        {
            if (EditorApplication.timeSinceStartup < s_next)
                return;
            s_next = EditorApplication.timeSinceStartup + IntervalSeconds;

            Color teal = StateMachineStyle.SubMachineColor;
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().Name != GraphWindowType || window.rootVisualElement.panel == null || !ShowsStateMachineGraph(window))
                    continue;

                window.rootVisualElement.Query<VisualElement>().ForEach(element =>
                {
                    if (element.GetType().Name != BoxViewType)
                        return;
                    VisualElement strip = element.Q(className: StripClass);
                    if (strip != null && strip.style.backgroundColor.value != teal)
                        strip.style.backgroundColor = teal;
                });
            }
        }

        /// <summary>Whether the window edits one of this package's graphs, so other Graph Toolkit tools keep their own look.</summary>
        static bool ShowsStateMachineGraph(EditorWindow window) =>
            window.GetType().GetProperty("StateMachine", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(window) is StateMachineGraph;
    }
}
