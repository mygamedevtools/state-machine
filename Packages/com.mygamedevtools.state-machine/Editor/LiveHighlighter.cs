using System.Collections.Generic;
using Unity.GraphToolkit.Editor;
using Unity.GraphToolkit.Editor.GraphVisualization;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// In play mode, follows the state machine on the selected GameObject and shows it in its open graph window.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The active state is outlined in the highlight color, with its progress toward its exit on time as a bar over
    /// its strip: the progress the state reports itself, or else its shortest exit on time. A held state, one with
    /// neither, which stays until something happens, shows stripes scrolling forward
    /// instead. Every transition steps back, Any State's included. When the state's card can't be found, Graph
    /// Toolkit's own animation marks it instead.
    /// </para>
    /// <para>
    /// For a moment after a state is entered, the transition just taken is drawn bold in the highlight color, with a
    /// pulse running along it, and the state's own transitions stand out. Then they step back too, and only the
    /// active state stays marked. Transitions fade between these looks rather than jump.
    /// </para>
    /// <para>
    /// One character at a time, chosen by selection, so a thousand running machines cost nothing here. It only
    /// reads the runner, and does nothing when the graph's window is closed. Toggle it from the graph's canvas menu.
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    [NoAutoStaticsCleanup] // state is cleared explicitly whenever play mode ends
    internal static partial class LiveHighlighter
    {
        const string EnabledKey = "MyGameDevTools.StateMachine.LiveHighlighting";
        const float TakenWidth = 6f;
        const float NextWidth = 2.5f;

        /// <summary>
        /// How long the transitions stay highlighted after a state is entered, in real seconds, so the moment reads
        /// while the game is paused too.
        /// </summary>
        const double MomentSeconds = 0.5;

        /// <summary>
        /// The speed of Graph Toolkit's pulse along the transition just taken. Its band travels 1.6 line lengths per pass
        /// (on at -0.3, off at 1.3), so at this speed one pass takes exactly the moment.
        /// </summary>
        const float PulseSpeed = (float)(3.2 / MomentSeconds);

        /// <summary>How long a held state's stripes take to move by one stripe and its gap, in game seconds.</summary>
        const float StripeSeconds = 0.5f;

        /// <summary>
        /// How long the active state's card may go unfound before Graph Toolkit's own animation marks the state
        /// instead, in real seconds. Long enough that the card's views, rebuilt as play mode starts, are found first.
        /// </summary>
        const double FallbackSeconds = 1.0;

        /// <summary>How long transitions take to light up when a state is entered, in real seconds: quick, it's news.</summary>
        internal const float LightSeconds = 0.08f;

        /// <summary>How long the others take to step back when a state is entered, in real seconds.</summary>
        const float DimSeconds = 0.15f;

        /// <summary>How long the highlighted ones take to step back when the moment ends, in real seconds: slow, it isn't.</summary>
        const float RestSeconds = 0.25f;

        /// <summary>
        /// How long what marked the last state takes to fade out once another state is entered, in real seconds: its
        /// outline, and the transition taken into it. Slow, so they trail behind the new state.
        /// </summary>
        internal const float LeaveSeconds = 1f;

        static Context s_context;
        static Hash128 s_graphId;
        static IDrivenStateMachine s_machine;
        static int s_shownState = StateInfo.None;
        static uint s_shownTick;
        static uint s_shownProgressTick = uint.MaxValue;
        static StateReference s_stateReference;
        static bool s_hasState;
        static bool s_stateAnimates;
        static double s_stateShownAt;
        static TransitionReference s_takenReference;
        static bool s_hasTaken;
        static Hash128 s_takenId;
        static bool s_inMoment;
        static double s_momentUntil;
        static readonly List<Hash128> s_nextIds = new List<Hash128>();
        static uint? s_exitTicks;
        static readonly ActiveStateDecoration s_decoration = new ActiveStateDecoration();

        /// <summary>Each transition's authored look, by the state it leaves, as <see cref="StateMachineStyle"/> draws it.</summary>
        static readonly Dictionary<Hash128, Look> s_restLooks = new Dictionary<Hash128, Look>();

        /// <summary>The transitions authored dashed: Entry's Always fallback.</summary>
        static readonly HashSet<Hash128> s_dashedIds = new HashSet<Hash128>();

        /// <summary>The look each customized transition shows right now, where its next fade starts from.</summary>
        static readonly Dictionary<Hash128, Look> s_shownLooks = new Dictionary<Hash128, Look>();

        static readonly Dictionary<Hash128, Fade> s_fades = new Dictionary<Hash128, Fade>();
        static readonly List<Hash128> s_finishedFades = new List<Hash128>();

        /// <summary>How a transition is drawn: its line, its arrow, and its width.</summary>
        readonly struct Look
        {
            public readonly Color Line;
            public readonly Color Fill;
            public readonly float Width;

            public Look(Color line, Color fill, float width)
            {
                Line = line;
                Fill = fill;
                Width = width;
            }

            public Look WithWidth(float width) => new Look(Line, Fill, width);

            public static Look Lerp(in Look from, in Look to, float t) =>
                new Look(Color.Lerp(from.Line, to.Line, t), Color.Lerp(from.Fill, to.Fill, t), Mathf.Lerp(from.Width, to.Width, t));
        }

        /// <summary>A transition on its way from one look to another, in real time.</summary>
        struct Fade
        {
            public TransitionReference Reference;
            public Look From;
            public Look To;
            public double Start;
            public float Duration;
        }

        static Look Dimmed => new Look(StateMachineStyle.DimmedColor, StateMachineStyle.DimmedColor, StateMachineStyle.TransitionWidth);
        static Look Taken => new Look(StateMachineStyle.HighlightColor, StateMachineStyle.HighlightColor, TakenWidth);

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
                s_stateAnimates = false;
                s_hasTaken = false;
                s_inMoment = false;
                s_nextIds.Clear();
                s_shownLooks.Clear();
                s_fades.Clear();
                s_decoration.Clear();
                return;
            }

            if (machine != s_machine || machine.ActiveState != s_shownState || machine.EnteredTick != s_shownTick)
                Show(machine);
            else if (s_inMoment && EditorApplication.timeSinceStartup >= s_momentUntil)
                EndMoment();

            StepFades();
            ShowProgress(machine);
            ShowFallback();
        }

        /// <summary>Animates the active state in Graph Toolkit's own way while its card can't be found, and only then.</summary>
        static void ShowFallback()
        {
            if (!s_hasState)
                return;

            bool animate = !s_decoration.IsShown && EditorApplication.timeSinceStartup - s_stateShownAt >= FallbackSeconds;
            if (animate == s_stateAnimates)
                return;

            s_stateAnimates = animate;
            ClearStale(() =>
            {
                if (animate)
                    s_context.Motion.Play(s_stateReference, 1f);
                else
                    s_context.Motion.Stop(s_stateReference);
            });
        }

        static IDrivenStateMachine Selected()
        {
            GameObject selected = Selection.activeGameObject;
            return selected != null && selected.TryGetComponent(out IStateMachineHost host) ? host.Machine : null;
        }

        static void Show(IDrivenStateMachine machine)
        {
            // The transitions keep their looks, and fade from them to the new ones; only the old state lets go at once.
            if (s_hasState)
                ClearStale(() =>
                {
                    s_context.Motion.Stop(s_stateReference);
                    s_stateReference.ClearCustomization();
                });
            s_hasState = false;
            s_stateAnimates = false;
            StopPulse();
            s_nextIds.Clear();

            s_machine = machine;
            s_shownState = machine.ActiveState;
            s_shownTick = machine.EnteredTick;
            s_shownProgressTick = uint.MaxValue;
            StateMachineAsset asset = machine.Asset;

            s_stateReference = s_context.GetStateReference(asset.GetStateId(machine.ActiveState));
            s_stateShownAt = EditorApplication.timeSinceStartup;
            s_hasState = true;

            // Only a transition that just happened is news. One taken before the window opened, or before this character
            // was selected, rests with the others.
            Hash128 taken = JustEntered(machine) ? machine.LastTransitionId : default;
            HashSet<Hash128> next = NextTransitions(asset, machine.ActiveState);
            ReadTransitions(asset);
            foreach (KeyValuePair<Hash128, Look> rest in s_restLooks)
            {
                if (rest.Key == taken)
                    continue;
                if (next.Contains(rest.Key))
                {
                    // One of the state's own transitions: as it's authored, a little bolder.
                    FadeTo(rest.Key, rest.Value.WithWidth(NextWidth), LightSeconds);
                    s_nextIds.Add(rest.Key);
                }
                else
                {
                    // The transition taken into the last state trails off behind the new one, even if it was already
                    // stepping back; the last state's own transitions, which only mattered while it was active, go at once.
                    float seconds = !IsLit(rest.Key) ? DimSeconds : rest.Key == s_takenId ? LeaveSeconds : 0f;
                    FadeTo(rest.Key, Dimmed, seconds);
                }
            }

            s_inMoment = true;
            s_momentUntil = EditorApplication.timeSinceStartup + MomentSeconds;
            s_takenId = taken;
            if (taken.isValid)
            {
                s_takenReference = s_context.GetTransitionReference(taken);
                s_hasTaken = TryStyle(() =>
                {
                    s_takenReference.IsDashed = false;
                    s_context.Motion.Play(s_takenReference, PulseSpeed);
                });
                FadeTo(taken, Taken, LightSeconds);
            }

            s_exitTicks = LiveProgress.ExitTicks(asset, machine.ActiveState, machine.Context);
            s_decoration.Show(asset.name, asset.GetStateName(machine.ActiveState));
        }

        /// <summary>Whether the active state was entered within the last <see cref="MomentSeconds"/> of game time.</summary>
        static bool JustEntered(IDrivenStateMachine machine) =>
            StateMachineReadout.TicksInState(machine) * Time.fixedDeltaTime < MomentSeconds;

        /// <summary>The moment is over: the transition just taken and the state's own step back with the rest.</summary>
        static void EndMoment()
        {
            Hash128 taken = s_hasTaken ? s_takenId : default;
            StopPulse();
            if (taken.isValid)
                FadeTo(taken, Dimmed, RestSeconds);

            foreach (Hash128 id in s_nextIds)
                FadeTo(id, Dimmed, RestSeconds);
            s_nextIds.Clear();
            s_inMoment = false;
        }

        /// <summary>Stops the pulse on the transition just taken, and gives it back its dashes if it had them.</summary>
        static void StopPulse()
        {
            if (s_hasTaken)
                ClearStale(() =>
                {
                    s_context.Motion.Stop(s_takenReference);
                    s_takenReference.IsDashed = s_dashedIds.Contains(s_takenId);
                });
            s_hasTaken = false;
        }

        /// <summary>Whether <paramref name="id"/> is drawn brighter or bolder than at rest right now.</summary>
        /// <remarks>A transition live highlighting hasn't drawn yet is as it's authored: not lit, just not dimmed yet.</remarks>
        static bool IsLit(Hash128 id)
        {
            if (!s_shownLooks.TryGetValue(id, out Look shown))
                return false;
            Look rest = Dimmed;
            return Mathf.Abs(shown.Width - rest.Width) > 0.01f || Distance(shown.Line, rest.Line) > 0.01f || Distance(shown.Fill, rest.Fill) > 0.01f;
        }

        static float Distance(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

        /// <summary>Starts <paramref name="id"/> toward <paramref name="to"/>, from wherever it is now.</summary>
        static void FadeTo(Hash128 id, Look to, float seconds)
        {
            if (!s_shownLooks.TryGetValue(id, out Look from) && !s_restLooks.TryGetValue(id, out from))
                from = to;
            s_fades[id] = new Fade
            {
                Reference = s_context.GetTransitionReference(id),
                From = from,
                To = to,
                Start = EditorApplication.timeSinceStartup,
                Duration = seconds,
            };
        }

        /// <summary>Moves every fade along, eased, and drops the ones that are done, or whose view is gone.</summary>
        static void StepFades()
        {
            if (s_fades.Count == 0)
                return;

            double now = EditorApplication.timeSinceStartup;
            s_finishedFades.Clear();
            foreach (KeyValuePair<Hash128, Fade> pair in s_fades)
            {
                Fade fade = pair.Value;
                float t = fade.Duration <= 0f ? 1f : Mathf.Clamp01((float)((now - fade.Start) / fade.Duration));
                Look look = Look.Lerp(fade.From, fade.To, Mathf.SmoothStep(0f, 1f, t));
                if (Apply(fade.Reference, look))
                    s_shownLooks[pair.Key] = look;
                else
                    t = 1f;
                if (t >= 1f)
                    s_finishedFades.Add(pair.Key);
            }

            foreach (Hash128 id in s_finishedFades)
                s_fades.Remove(id);
        }

        /// <summary>Draws a transition with <paramref name="look"/>, unless its view is gone. Returns whether it drew.</summary>
        static bool Apply(TransitionReference reference, in Look look)
        {
            try
            {
                reference.LineColor = look.Line;
                reference.FillColor = look.Fill;
                reference.WidthOverride = look.Width;
                return true;
            }
            catch (System.ArgumentException)
            {
                return false;
            }
        }

        /// <summary>Moves the active state's progress bar once per tick, and puts the decoration back if its view was rebuilt.</summary>
        static void ShowProgress(IDrivenStateMachine machine)
        {
            var info = new StateInfo(StateMachineDriver.Clock.Tick, machine.EnteredTick, StateInfo.None, StateInfo.None);
            uint ticks = info.TicksInState;
            if (ticks == s_shownProgressTick && s_decoration.IsShown)
                return;

            s_shownProgressTick = ticks;
            s_decoration.Refresh();
            if (LiveProgress.StateProgress(machine.Asset, machine.ActiveState, machine.Context, info) is float progress)
            {
                s_decoration.SetProgress(progress);
            }
            else if (s_exitTicks is uint exit)
            {
                s_decoration.SetProgress(LiveProgress.Fraction(ticks, exit));
            }
            else
            {
                // A held state has nothing to count down to, and stays until something happens: its stripes scroll, in
                // game time.
                uint period = (uint)Mathf.Max(1, Mathf.RoundToInt(StripeSeconds / Time.fixedDeltaTime));
                s_decoration.SetHeld(LiveProgress.Phase(ticks, period));
            }
        }

        /// <summary>The active state's own transitions. Any State's can fire from anywhere, so they don't single it out.</summary>
        static HashSet<Hash128> NextTransitions(StateMachineAsset asset, int state)
        {
            var next = new HashSet<Hash128>();
            AddRules(asset, asset.StateRules(state), next);
            return next;
        }

        /// <summary>
        /// Every authored transition the compiled asset knows, Entry's included, with the look it's authored with and
        /// whether it's dashed.
        /// </summary>
        static void ReadTransitions(StateMachineAsset asset)
        {
            s_restLooks.Clear();
            s_dashedIds.Clear();
            var ids = new HashSet<Hash128>();

            AddRules(asset, asset.EntryRules, ids);
            AddLooks(ids, new Look(StateMachineStyle.EntryColor, StateMachineStyle.EntryArrowColor, StateMachineStyle.TransitionWidth));
            AddRules(asset, asset.AnyStateRules, ids);
            AddLooks(ids, new Look(StateMachineStyle.AnyStateColor, StateMachineStyle.AnyStateArrowColor, StateMachineStyle.TransitionWidth));
            for (int state = 0; state < asset.StateCount; state++)
                AddRules(asset, asset.StateRules(state), ids);
            AddLooks(ids, new Look(StateMachineStyle.TransitionColor, StateMachineStyle.TransitionArrowColor, StateMachineStyle.TransitionWidth));

            // Only Entry has a fallback.
            ref readonly RuleSet entry = ref asset.EntryRules;
            if (entry.Fallback != StateInfo.None && entry.FallbackTransitionId.isValid)
                s_dashedIds.Add(entry.FallbackTransitionId);
        }

        static void AddLooks(HashSet<Hash128> ids, Look look)
        {
            foreach (Hash128 id in ids)
                s_restLooks.TryAdd(id, look);
            ids.Clear();
        }

        static void AddRules(StateMachineAsset asset, in RuleSet rules, HashSet<Hash128> into)
        {
            for (int i = rules.First, end = rules.First + rules.Count; i < end; i++)
                if (asset.Rules[i].TransitionId.isValid)
                    into.Add(asset.Rules[i].TransitionId);
            if (rules.Fallback != StateInfo.None && rules.FallbackTransitionId.isValid)
                into.Add(rules.FallbackTransitionId);
        }

        /// <summary>Applies a customization, unless its view is gone. Returns whether it applied.</summary>
        static bool TryStyle(System.Action style)
        {
            try
            {
                style();
                return true;
            }
            catch (System.ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// Clears a customization that may point at a view the window no longer has, such as a state deleted or a
        /// graph reloaded while playing. The toolkit throws for those; there's nothing left to clear.
        /// </summary>
        static void ClearStale(System.Action clear) => TryStyle(clear);

        static void Clear()
        {
            if (s_context != null && s_context.IsValid)
            {
                s_context.ClearAllVisualization();
                s_context.Dispose();
            }

            s_decoration.Clear();
            s_context = null;
            s_graphId = default;
            s_machine = null;
            s_shownState = StateInfo.None;
            s_shownTick = 0;
            s_shownProgressTick = uint.MaxValue;
            s_hasState = false;
            s_stateAnimates = false;
            s_hasTaken = false;
            s_takenId = default;
            s_inMoment = false;
            s_nextIds.Clear();
            s_exitTicks = null;
            s_restLooks.Clear();
            s_dashedIds.Clear();
            s_shownLooks.Clear();
            s_fades.Clear();
        }
    }
}
