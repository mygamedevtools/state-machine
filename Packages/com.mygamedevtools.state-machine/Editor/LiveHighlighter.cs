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
    /// The active state is outlined in amber, with its progress toward its exit on time as a bar over
    /// its strip: the progress the state reports itself, or else its shortest exit on time. A held state, one with
    /// neither, which stays until something happens, shows stripes scrolling forward
    /// instead. Every transition steps back, Any State's included. When the state's card can't be found, Graph
    /// Toolkit's own animation marks it instead.
    /// </para>
    /// <para>
    /// For a moment after a state is entered, the transition just taken is drawn bold in amber, with a pulse running
    /// along it. Then it steps back too, and only the active state stays marked. When another state is entered, the one left and the transition taken into it
    /// turn tomato and fade out. Transitions fade between these looks rather than jump.
    /// </para>
    /// <para>
    /// In a sub-machine, a transition that went through Entry or Exit nodes lights up every one of them. While the
    /// window shows a canvas the active state isn't on, the boxes of the sub-machines around it animate instead.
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

        /// <summary>The boxes of the sub-machines around the active state, innermost first, animated with it when its card isn't found.</summary>
        static readonly List<StateReference> s_boxReferences = new List<StateReference>();
        static bool s_hasState;
        static bool s_stateAnimates;
        static double s_stateShownAt;
        /// <summary>The transitions just taken: one, or every one a chain through Entry and Exit nodes went through.</summary>
        static readonly List<TransitionReference> s_takenReferences = new List<TransitionReference>();
        static readonly List<Hash128> s_takenIds = new List<Hash128>();
        static bool s_hasTaken;
        static bool s_inMoment;
        static double s_momentUntil;
        static uint? s_exitTicks;
        static readonly ActiveStateDecoration s_decoration = new ActiveStateDecoration();

        /// <summary>The mark on the box of the sub-machine the active state sits in, when that box is on the canvas shown.</summary>
        static readonly ActiveStateDecoration s_boxDecoration = new ActiveStateDecoration(box: true);

        static readonly List<ActiveStateDecoration.Target> s_boxTargets = new List<ActiveStateDecoration.Target>();
        static uint s_shownBoxTick = uint.MaxValue;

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
        static Look Taken => new Look(StateMachineStyle.ActiveColor, StateMachineStyle.ActiveColor, TakenWidth);
        static Look Past(float width) => new Look(StateMachineStyle.PastColor, StateMachineStyle.PastColor, width);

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
                s_boxReferences.Clear();
                s_hasTaken = false;
                s_takenReferences.Clear();
                s_inMoment = false;
                s_shownLooks.Clear();
                s_fades.Clear();
                s_decoration.Clear();
                s_boxDecoration.Clear();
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

            bool animate = !s_decoration.IsShown && !s_boxDecoration.IsShown && EditorApplication.timeSinceStartup - s_stateShownAt >= FallbackSeconds;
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

            // On a canvas the state isn't on, the boxes around it say where it is.
            foreach (StateReference box in s_boxReferences)
                ClearStale(() =>
                {
                    if (animate)
                        s_context.Motion.Play(box, 1f);
                    else
                        s_context.Motion.Stop(box);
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
            foreach (StateReference box in s_boxReferences)
                ClearStale(() =>
                {
                    s_context.Motion.Stop(box);
                    box.ClearCustomization();
                });
            s_boxReferences.Clear();
            s_hasState = false;
            s_stateAnimates = false;
            StopPulse();

            s_machine = machine;
            s_shownState = machine.ActiveState;
            s_shownTick = machine.EnteredTick;
            s_shownProgressTick = uint.MaxValue;
            StateMachineAsset asset = machine.Asset;

            s_stateReference = s_context.GetStateReference(asset.GetStateId(machine.ActiveState));
            for (int subMachine = asset.GetSubMachineOf(machine.ActiveState); subMachine > 0; subMachine = asset.GetParentSubMachine(subMachine))
                s_boxReferences.Add(s_context.GetStateReference(asset.SubMachines[subMachine].StateId));
            s_stateShownAt = EditorApplication.timeSinceStartup;
            s_hasState = true;

            // Only a transition that just happened is news. One taken before the window opened, or before this character
            // was selected, rests with the others.
            var taken = new List<Hash128>();
            if (JustEntered(machine))
                for (int i = 0; i < machine.LastTransitionCount; i++)
                    if (machine.GetLastTransitionId(i).isValid)
                        taken.Add(machine.GetLastTransitionId(i));
            ReadTransitions(asset);
            foreach (KeyValuePair<Hash128, Look> rest in s_restLooks)
            {
                if (taken.Contains(rest.Key))
                    continue;
                if (s_takenIds.Contains(rest.Key) && IsLit(rest.Key))
                {
                    // The transition taken into the last state turns tomato and trails off behind the new one, even if
                    // it was already stepping back.
                    float width = s_shownLooks.TryGetValue(rest.Key, out Look shown) ? shown.Width : TakenWidth;
                    FadeTo(rest.Key, Past(width), Dimmed, LeaveSeconds);
                }
                else
                {
                    FadeTo(rest.Key, Dimmed, DimSeconds);
                }
            }

            s_inMoment = true;
            s_momentUntil = EditorApplication.timeSinceStartup + MomentSeconds;
            s_takenIds.Clear();
            s_takenIds.AddRange(taken);
            foreach (Hash128 id in taken)
            {
                TransitionReference reference = s_context.GetTransitionReference(id);
                if (TryStyle(() =>
                    {
                        reference.IsDashed = false;
                        s_context.Motion.Play(reference, PulseSpeed);
                    }))
                {
                    s_takenReferences.Add(reference);
                    s_hasTaken = true;
                }

                FadeTo(id, Taken, LightSeconds);
            }

            s_exitTicks = LiveProgress.ExitTicks(asset, machine.ActiveState, machine.Context);
            int canvas = asset.GetSubMachineOf(machine.ActiveState);
            s_decoration.Show(asset.name, canvas == 0 ? null : asset.GetSubMachineName(canvas), asset.GetStateName(machine.ActiveState));

            // Each box around the state, innermost first, with what's inside it: whichever is on the canvas shown is marked.
            s_boxTargets.Clear();
            string inside = asset.GetStateName(machine.ActiveState);
            for (int subMachine = canvas; subMachine > 0; subMachine = asset.GetParentSubMachine(subMachine))
            {
                int parent = asset.GetParentSubMachine(subMachine);
                string name = asset.GetSubMachineName(subMachine);
                s_boxTargets.Add(new ActiveStateDecoration.Target(parent == 0 ? null : asset.GetSubMachineName(parent), name, inside));
                inside = name + " › " + inside;
            }

            s_boxDecoration.ShowBox(asset.name, s_boxTargets);
            s_shownBoxTick = uint.MaxValue;
        }

        /// <summary>Whether the active state was entered within the last <see cref="MomentSeconds"/> of game time.</summary>
        static bool JustEntered(IDrivenStateMachine machine) =>
            StateMachineReadout.TicksInState(machine) * Time.fixedDeltaTime < MomentSeconds;

        /// <summary>The moment is over: the transition just taken steps back with the rest.</summary>
        static void EndMoment()
        {
            StopPulse();
            foreach (Hash128 id in s_takenIds)
                FadeTo(id, Dimmed, RestSeconds);
            s_inMoment = false;
        }

        /// <summary>Stops the pulse on the transition just taken, and gives it back its dashes if it had them.</summary>
        static void StopPulse()
        {
            foreach (TransitionReference reference in s_takenReferences)
                ClearStale(() =>
                {
                    s_context.Motion.Stop(reference);
                    reference.IsDashed = s_dashedIds.Contains(reference.TransitionID);
                });
            s_takenReferences.Clear();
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
            FadeTo(id, from, to, seconds);
        }

        /// <summary>Starts <paramref name="id"/> toward <paramref name="to"/>, from <paramref name="from"/>.</summary>
        static void FadeTo(Hash128 id, Look from, Look to, float seconds)
        {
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
            // A sub-machine has no length of its own, so its box always shows the held stripes, running on through moves
            // between the states inside it.
            uint now = StateMachineDriver.Clock.Tick;
            uint stripePeriod = (uint)Mathf.Max(1, Mathf.RoundToInt(StripeSeconds / Time.fixedDeltaTime));
            if (now != s_shownBoxTick || !s_boxDecoration.IsShown)
            {
                s_shownBoxTick = now;
                s_boxDecoration.Refresh();
                s_boxDecoration.SetHeld(LiveProgress.Phase(now, stripePeriod));
            }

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

        /// <summary>
        /// Every authored transition the compiled asset knows, Entry's included, with the look it's authored with and
        /// whether it's dashed.
        /// </summary>
        static void ReadTransitions(StateMachineAsset asset)
        {
            s_restLooks.Clear();
            s_dashedIds.Clear();
            var ids = new HashSet<Hash128>();

            // Every sub-machine's Entry and Any State, the root's first.
            foreach (CompiledSubMachine subMachine in asset.SubMachines)
                AddRules(asset, subMachine.Entry, ids);
            AddLooks(ids, new Look(StateMachineStyle.EntryColor, StateMachineStyle.EntryArrowColor, StateMachineStyle.TransitionWidth));
            foreach (CompiledSubMachine subMachine in asset.SubMachines)
                AddRules(asset, subMachine.AnyState, ids);
            AddLooks(ids, new Look(StateMachineStyle.AnyStateColor, StateMachineStyle.AnyStateArrowColor, StateMachineStyle.TransitionWidth));
            for (int state = 0; state < asset.StateCount; state++)
                AddRules(asset, asset.StateRules(state), ids);
            foreach (CompiledSubMachine subMachine in asset.SubMachines)
            {
                AddRules(asset, subMachine.Edges, ids);
                AddRules(asset, subMachine.Routes, ids);
            }

            AddLooks(ids, new Look(StateMachineStyle.TransitionColor, StateMachineStyle.TransitionArrowColor, StateMachineStyle.TransitionWidth));

            // Only Entries have fallbacks, their Always rules.
            foreach (CompiledSubMachine subMachine in asset.SubMachines)
                if (subMachine.Entry.HasFallback && subMachine.Entry.FallbackTransitionId.isValid)
                    s_dashedIds.Add(subMachine.Entry.FallbackTransitionId);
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
            if (rules.HasFallback && rules.FallbackTransitionId.isValid)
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
            s_boxDecoration.Clear();
            s_boxTargets.Clear();
            s_shownBoxTick = uint.MaxValue;
            s_context = null;
            s_graphId = default;
            s_machine = null;
            s_shownState = StateInfo.None;
            s_shownTick = 0;
            s_shownProgressTick = uint.MaxValue;
            s_hasState = false;
            s_stateAnimates = false;
            s_boxReferences.Clear();
            s_hasTaken = false;
            s_takenReferences.Clear();
            s_takenIds.Clear();
            s_inMoment = false;
            s_exitTicks = null;
            s_restLooks.Clear();
            s_dashedIds.Clear();
            s_shownLooks.Clear();
            s_fades.Clear();
        }
    }
}
