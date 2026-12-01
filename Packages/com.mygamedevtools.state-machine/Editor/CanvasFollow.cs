using System;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Live highlighting's follow: when a state becomes active and its card isn't fully in view, the graph window's
    /// canvas pans to center it, at the same zoom, the way the Animator window follows its active state.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It moves the canvas only when the active state changes, or when the window opens on a running machine, so the
    /// canvas stays wherever the reader pans it while a state is held. A pan the reader starts while it's moving stops
    /// it. A state that's over before the pan to it finishes hands the pan on to the next one. Toggle it from the
    /// graph's canvas menu.
    /// </para>
    /// <para>
    /// Graph Toolkit has no public way to move the canvas, so this dispatches the toolkit's own reframe command, the
    /// one its Frame actions use, found by name. When it isn't there, nothing moves, and live highlighting works as
    /// before.
    /// </para>
    /// </remarks>
    [NoAutoStaticsCleanup] // stops itself, and holds nothing across play mode
    internal static class CanvasFollow
    {
        const string EnabledKey = "MyGameDevTools.StateMachine.FollowActiveState";
        const string GraphViewType = "Unity.GraphToolkit.Editor.GraphView";
        const string ReframeCommandType = "Unity.GraphToolkit.Editor.ReframeGraphViewCommand";

        /// <summary>How far inside the window's edges a card must sit to count as in view, in pixels.</summary>
        const float Margin = 32f;

        /// <summary>How long the pan takes, in real seconds.</summary>
        const double PanSeconds = 0.3;

        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static Type s_graphViewType;
        static PropertyInfo s_content;
        static ConstructorInfo s_reframe;
        static MethodInfo s_dispatch;
        static object s_noDiagnostics;
        static bool s_resolved;

        static VisualElement s_graphView;
        static Vector3 s_from, s_to, s_scale, s_lastSet;
        static double s_startedAt;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, true);
            set
            {
                EditorPrefs.SetBool(EnabledKey, value);
                if (!value)
                    Stop();
            }
        }

        /// <summary>Pans <paramref name="stateView"/>'s canvas to center it, unless it's already fully in view.</summary>
        public static void Reveal(VisualElement stateView)
        {
            if (!Enabled || stateView == null || !Resolve())
                return;

            VisualElement graphView;
            for (graphView = stateView.parent; graphView != null && !s_graphViewType.IsInstanceOfType(graphView); graphView = graphView.parent) { }
            if (graphView == null || !(s_content.GetValue(graphView) is VisualElement content))
                return;

            Rect card = stateView.layout;
            Vector2 viewport = graphView.layout.size;
            Vector3 pan = content.resolvedStyle.translate;
            Vector3 scale = content.resolvedStyle.scale.value;
            if (float.IsNaN(card.width) || float.IsNaN(viewport.x) || viewport.x <= 0f || scale.x <= 0f)
                return;

            // Judged where the canvas will come to rest: a pan still on its way to the last state, which may already be
            // over, mustn't carry this one out of view.
            Vector3 resting = s_graphView == graphView ? s_to : pan;

            // The card in the window's own coordinates: the canvas is panned, then scaled.
            var shown = new Rect(resting.x + card.x * scale.x, resting.y + card.y * scale.y, card.width * scale.x, card.height * scale.y);
            var inView = new Rect(Margin, Margin, viewport.x - 2f * Margin, viewport.y - 2f * Margin);
            if (inView.Contains(shown.min) && inView.Contains(shown.max))
                return;

            // From wherever the canvas is now, mid-pan or not. Mid-pan, that's the last step asked for: the canvas may
            // not have applied it yet, and reading it back would look like the reader dragging it, which stops the pan.
            Vector3 start = s_graphView == graphView ? s_lastSet : pan;
            Stop();
            s_graphView = graphView;
            s_from = s_lastSet = start;
            s_to = new Vector3(viewport.x / 2f - card.center.x * scale.x, viewport.y / 2f - card.center.y * scale.y, pan.z);
            s_scale = scale;
            s_startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Step;
        }

        static void Step()
        {
            if (s_graphView == null || s_graphView.panel == null || !(s_content.GetValue(s_graphView) is VisualElement content))
            {
                Stop();
                return;
            }

            // The reader panned or zoomed since the last step: theirs wins.
            Vector3 current = content.resolvedStyle.translate;
            if ((current - s_lastSet).sqrMagnitude > 1f || (content.resolvedStyle.scale.value - s_scale).sqrMagnitude > 0.0001f)
            {
                Stop();
                return;
            }

            float t = Mathf.Clamp01((float)((EditorApplication.timeSinceStartup - s_startedAt) / PanSeconds));
            Vector3 pan = Vector3.Lerp(s_from, s_to, Mathf.SmoothStep(0f, 1f, t));
            if (!Reframe(s_graphView, pan, s_scale))
            {
                Stop();
                return;
            }

            s_lastSet = pan;
            if (t >= 1f)
                Stop();
        }

        static bool Reframe(VisualElement graphView, Vector3 pan, Vector3 scale)
        {
            try
            {
                object command = s_reframe.Invoke(new object[] { pan, scale, null });
                s_dispatch.Invoke(graphView, new[] { command, s_noDiagnostics });
                return true;
            }
            catch (Exception)
            {
                // A toolkit that changed its internals: stop following, rather than break the window.
                s_resolved = true;
                s_reframe = null;
                return false;
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Step;
            s_graphView = null;
        }

        /// <summary>Finds the toolkit's graph view and reframe command, once. False when they've moved.</summary>
        static bool Resolve()
        {
            if (!s_resolved)
            {
                s_resolved = true;
                Assembly toolkit = typeof(Unity.GraphToolkit.Editor.Graph).Assembly;
                s_graphViewType = toolkit.GetType(GraphViewType);
                Type reframe = toolkit.GetType(ReframeCommandType);
                s_content = s_graphViewType?.GetProperty("ContentViewContainer", Members);
                s_reframe = reframe?.GetConstructors(Members).FirstOrDefault(c => c.GetParameters().Length == 3);
                s_dispatch = s_graphViewType?.GetMethods(Members).FirstOrDefault(m => m.Name == "Dispatch" && m.GetParameters().Length == 2);
                if (s_dispatch != null)
                    s_noDiagnostics = Activator.CreateInstance(s_dispatch.GetParameters()[1].ParameterType);
            }

            return s_graphViewType != null && s_content != null && s_reframe != null && s_dispatch != null;
        }
    }
}
