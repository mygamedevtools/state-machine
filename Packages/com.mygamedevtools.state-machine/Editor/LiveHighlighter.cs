using Unity.GraphToolkit.Editor;
using Unity.GraphToolkit.Editor.GraphVisualization;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// In play mode, follows the state machine on the selected GameObject and shows it in its open graph window: the
    /// active state's accent animates, and the transition taken last is drawn in the debug "true" color.
    /// </summary>
    /// <remarks>
    /// One character at a time, chosen by selection, so a thousand running machines cost nothing here. It only
    /// reads the runner, and does nothing when the graph's window is closed. Toggle it from the graph's canvas menu.
    /// </remarks>
    [InitializeOnLoad]
    [NoAutoStaticsCleanup] // state is cleared explicitly whenever play mode ends
    internal static partial class LiveHighlighter
    {
        const string EnabledKey = "MyGameDevTools.StateMachine.LiveHighlighting";

        static Context s_context;
        static Hash128 s_graphId;
        static IDrivenStateMachine s_machine;
        static int s_shownState = StateInfo.None;
        static uint s_shownTick;
        static Hash128 s_shownTransition;
        static StateReference s_stateReference;
        static TransitionReference s_transitionReference;
        static bool s_hasState;
        static bool s_hasTransition;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, true);
            set
            {
                EditorPrefs.SetBool(EnabledKey, value);
                if (!value)
                    Clear();
            }
        }

        static LiveHighlighter()
        {
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.EnteredEditMode)
                Clear();
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying || !Enabled)
            {
                if (s_context != null)
                    Clear();
                return;
            }

            IDrivenStateMachine machine = Selected();
            if (machine == null || !machine.IsRunning || machine.Asset == null)
            {
                if (s_context != null)
                    Clear();
                return;
            }

            if (s_context == null || !s_context.IsValid || s_graphId != machine.Asset.GraphId)
            {
                Clear();
                s_graphId = machine.Asset.GraphId;
                s_context = Registry.CreateVisualizationContext(s_graphId);
            }

            if (!s_context.IsGraphLoaded)
            {
                // The window is closed, and its views went with it: forget them, and show everything afresh when it opens.
                s_shownState = StateInfo.None;
                s_hasState = false;
                s_hasTransition = false;
                return;
            }

            if (machine == s_machine && machine.ActiveState == s_shownState && machine.EnteredTick == s_shownTick)
                return;

            Show(machine);
        }

        static IDrivenStateMachine Selected()
        {
            GameObject selected = Selection.activeGameObject;
            return selected != null && selected.TryGetComponent(out IStateMachineHost host) ? host.Machine : null;
        }

        static void Show(IDrivenStateMachine machine)
        {
            bool hadState = s_hasState;
            bool hadTransition = s_hasTransition;
            s_hasState = false;
            s_hasTransition = false;
            if (hadState)
                ClearStale(s_stateReference.ClearCustomization);
            if (hadTransition)
                ClearStale(s_transitionReference.ClearCustomization);

            s_machine = machine;
            s_shownState = machine.ActiveState;
            s_shownTick = machine.EnteredTick;

            s_stateReference = s_context.GetStateReference(machine.Asset.GetStateId(machine.ActiveState));
            s_context.Motion.Play(s_stateReference, 1f);
            s_hasState = true;

            s_shownTransition = machine.LastTransitionId;
            s_hasTransition = s_shownTransition.isValid;
            if (s_hasTransition)
            {
                s_transitionReference = s_context.GetTransitionReference(s_shownTransition);
                s_transitionReference.LineColor = DebugStyles.True;
                s_transitionReference.WidthOverride = 3f;
            }
        }

        /// <summary>
        /// Clears a customization that may point at a view the window no longer has, such as a state deleted or a
        /// graph reloaded while playing. The toolkit throws for those; there's nothing left to clear.
        /// </summary>
        static void ClearStale(System.Action clear)
        {
            try
            {
                clear();
            }
            catch (System.ArgumentException)
            {
            }
        }

        static void Clear()
        {
            if (s_context != null && s_context.IsValid)
            {
                s_context.ClearAllVisualization();
                s_context.Dispose();
            }

            s_context = null;
            s_graphId = default;
            s_machine = null;
            s_shownState = StateInfo.None;
            s_shownTick = 0;
            s_shownTransition = default;
            s_hasState = false;
            s_hasTransition = false;
        }
    }
}
