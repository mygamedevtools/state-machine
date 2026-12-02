using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Live highlighting's mark on the active state: an outline in the active color, and a track in place of the
    /// state's color strip. On the track, a state with an exit on time shows its progress as a highlight bar, and
    /// a held state, one with nothing to count down to, shows stripes that scroll forward. When the state is left, its
    /// outline turns the past color and fades out.
    /// </summary>
    /// <remarks>
    /// A second instance marks sub-machine boxes instead (<see cref="ShowBox"/>): while the active state sits in a
    /// sub-machine whose box is on the canvas the window shows, the box gets the outline and, since a sub-machine has
    /// no length of its own, the held stripes, and a line under its title names where inside the state is.
    /// </para>
    /// <para>
    /// Graph Toolkit's visualization API can animate a state and fill its strip, but not recolor it or outline it,
    /// so these are elements of the package's own, added to the state's view in the graph window. Graph Toolkit has
    /// no public way to find that view, so it's found by the window's title and the state's: when it can't be found,
    /// unambiguously, nothing is drawn, and the rest of live highlighting works as before.
    /// </remarks>
    internal sealed class ActiveStateDecoration
    {
        const string GraphWindowType = "GraphToolkitWindow";
        const string StateViewType = "StateView";
        const string BoxViewType = "SubgraphStateView";
        const string StripClass = "ge-state__color-line";
        const string ContentContainerName = "content-container";
        const float OutlineWidth = 3f;

        /// <summary>How often to look for the view again while the decoration isn't on one, in real seconds.</summary>
        const double SearchSeconds = 0.1;

        /// <summary>A stripe's width across the track, and the gap after it, as shares of the track's height.</summary>
        const float StripeWidth = 0.9f;
        const float StripeGap = 0.9f;

        /// <summary>Where the mark may go: a card's title, the canvas it's on (null for the root), and for a box, what's inside.</summary>
        internal readonly struct Target
        {
            public readonly string Canvas;
            public readonly string Title;
            public readonly string Inside;

            public Target(string canvas, string title, string inside = null)
            {
                Canvas = canvas;
                Title = title;
                Inside = inside;
            }
        }

        readonly bool _box;
        readonly List<Target> _targets = new List<Target>();
        string _graphName;
        VisualElement _view;
        Label _inside;
        Label _subtitle;
        VisualElement _outline;
        VisualElement _track;
        VisualElement _fill;
        VisualElement _stripes;
        float _progress;
        bool _held;
        float _stripePhase;
        double _nextSearch;

        /// <summary>The outlines of states just left, still fading out.</summary>
        readonly List<VisualElement> _leaving = new List<VisualElement>();

        /// <param name="box">Whether this one marks sub-machine boxes, through <see cref="ShowBox"/>, rather than states.</param>
        public ActiveStateDecoration(bool box = false) => _box = box;

        /// <summary>Whether the decoration is on a state's view right now.</summary>
        public bool IsShown => _view != null && _view.panel != null && _outline?.parent == _view;

        /// <summary>
        /// Moves the decoration to the state titled <paramref name="stateTitle"/> in the graph named
        /// <paramref name="graphName"/>, on the canvas of the sub-machine named <paramref name="canvasName"/>, or on
        /// the root canvas when that's null.
        /// </summary>
        /// <remarks>The state it was on keeps its outline for a moment, fading out, and the new one's mark fades in.</remarks>
        public void Show(string graphName, string canvasName, string stateTitle)
        {
            Leave();
            _graphName = graphName;
            _targets.Clear();
            _targets.Add(new Target(canvasName, stateTitle));
            _progress = 0f;
            _held = false;
            _stripePhase = 0f;
            _nextSearch = 0;
            Refresh();
        }

        /// <summary>
        /// Marks the first of <paramref name="boxes"/>, innermost first, whose box is on the canvas a window shows.
        /// When that's the box already marked, such as after moving between states inside it, the mark stays and only
        /// the line naming what's inside changes; otherwise the old box's outline fades out, as a state's does.
        /// </summary>
        public void ShowBox(string graphName, IReadOnlyList<Target> boxes)
        {
            _graphName = graphName;
            _targets.Clear();
            _targets.AddRange(boxes);
            _nextSearch = 0;

            VisualElement view = FindAny(out Target target);
            if (IsShown && view == _view)
            {
                SetInside(target.Inside);
                return;
            }

            Leave();
            _held = true;
            if (view != null)
                Attach(view, target);
        }

        /// <summary>Shows the progress bar, filled from 0 to 1.</summary>
        public void SetProgress(float progress)
        {
            _held = false;
            _progress = Mathf.Clamp01(progress);
            if (_fill != null)
                _fill.style.width = Length.Percent(_progress * 100f);
            ShowMode();
        }

        /// <summary>Shows the scrolling stripes, moved <paramref name="phase"/> of one stripe and its gap, from 0 to 1.</summary>
        public void SetHeld(float phase)
        {
            _held = true;
            _stripePhase = phase - Mathf.Floor(phase);
            ShowMode();
            if (_stripes != null)
            {
                _stripes.userData = _stripePhase;
                _stripes.MarkDirtyRepaint();
            }
        }

        /// <summary>
        /// Puts the decoration back when the view it was on is gone, such as after the window rebuilt its views, and
        /// keeps it matched to the view's strip and corners.
        /// </summary>
        public void Refresh()
        {
            if (_targets.Count == 0)
                return;

            if (!IsShown)
            {
                // The window may be closed or behind another tab: look again now and then, not on every tick.
                if (EditorApplication.timeSinceStartup < _nextSearch)
                    return;
                _nextSearch = EditorApplication.timeSinceStartup + SearchSeconds;

                Detach();
                VisualElement view = FindAny(out Target target);
                if (view == null)
                    return;
                Attach(view, target);
            }

            Fit();
        }

        VisualElement FindAny(out Target found)
        {
            foreach (Target target in _targets)
            {
                VisualElement view = FindView(_graphName, target.Canvas, target.Title, _box ? BoxViewType : StateViewType);
                if (view != null)
                {
                    found = target;
                    return view;
                }
            }

            found = default;
            return null;
        }

        /// <summary>The line under a box's title naming where inside the active state is, in place of its subtitle.</summary>
        void SetInside(string inside)
        {
            if (_inside != null)
                _inside.text = "▸ " + inside;
        }

        void RemoveInside()
        {
            _inside?.RemoveFromHierarchy();
            if (_subtitle != null)
                _subtitle.style.display = StyleKeyword.Null;
            _inside = null;
            _subtitle = null;
        }

        /// <summary>Removes the decoration at once, the marks still fading out included.</summary>
        public void Clear()
        {
            Detach();
            foreach (VisualElement element in _leaving)
                element.RemoveFromHierarchy();
            _leaving.Clear();
            _graphName = null;
            _targets.Clear();
        }

        /// <summary>
        /// Lets go of the current state's view: its outline fades out, and its progress goes at once, since a state
        /// that's been left has none.
        /// </summary>
        void Leave()
        {
            if (!IsShown)
            {
                Detach();
                return;
            }

            // What was just left turns tomato as it fades.
            SetOutlineColor(_outline, StateMachineStyle.PastColor);
            FadeOut(_outline);
            if (_stripes != null)
                _stripes.generateVisualContent -= DrawStripes;
            _track?.RemoveFromHierarchy();
            RemoveInside();
            _outline = _track = _fill = _stripes = null;
            _view = null;
        }

        void FadeOut(VisualElement outline)
        {
            // A state left while its outline was still fading in: stop that, and fade out from where it got to.
            if (outline.userData is ValueAnimation<float> fadingIn && fadingIn.isRunning)
                fadingIn.Stop();
            _leaving.Add(outline);
            outline.experimental.animation
                .Start(outline.resolvedStyle.opacity, 0f, Milliseconds(LiveHighlighter.LeaveSeconds), (e, opacity) => e.style.opacity = opacity)
                .Ease(Easing.InOutSine)
                .OnCompleted(() =>
                {
                    outline.RemoveFromHierarchy();
                    _leaving.Remove(outline);
                });
        }

        static void FadeIn(VisualElement element)
        {
            element.style.opacity = 0f;
            element.userData = element.experimental.animation
                .Start(0f, 1f, Milliseconds(LiveHighlighter.LightSeconds), (e, opacity) => e.style.opacity = opacity)
                .Ease(Easing.InOutSine);
        }

        static void SetOutlineColor(VisualElement outline, Color color)
        {
            outline.style.borderTopColor = outline.style.borderBottomColor = color;
            outline.style.borderLeftColor = outline.style.borderRightColor = color;
        }

        static int Milliseconds(float seconds) => Mathf.RoundToInt(seconds * 1000f);

        void Attach(VisualElement view, Target target)
        {
            _view = view;
            _track = Overlay("my-state-machine__active-track");
            _track.style.backgroundColor = StateMachineStyle.TrackColor;

            // The track clips its stripes to its own box; the content container rounds its corners.
            _track.style.overflow = Overflow.Hidden;

            _fill = Overlay("my-state-machine__active-progress");
            _fill.style.backgroundColor = StateMachineStyle.ActiveColor;
            _fill.style.width = Length.Percent(_progress * 100f);
            _track.Add(_fill);

            _stripes = Overlay("my-state-machine__active-stripes");
            _stripes.style.left = _stripes.style.top = _stripes.style.right = _stripes.style.bottom = 0;
            _stripes.userData = _stripePhase;
            _stripes.generateVisualContent += DrawStripes;
            _track.Add(_stripes);
            ShowMode();

            _outline = Overlay("my-state-machine__active-outline");
            _outline.style.left = _outline.style.top = _outline.style.right = _outline.style.bottom = 0;
            _outline.style.borderTopWidth = _outline.style.borderBottomWidth = OutlineWidth;
            _outline.style.borderLeftWidth = _outline.style.borderRightWidth = OutlineWidth;
            SetOutlineColor(_outline, StateMachineStyle.ActiveColor);

            // The track goes in the view's content container, next to the strip it covers, which clips it to the card's
            // rounded corners. The outline goes on the view itself, after the content container: the container has a
            // 1px border of its own and hides what's past it, so an outline inside it would leave that border showing.
            (view.Q(ContentContainerName) ?? view).Add(_track);
            view.hierarchy.Add(_outline);
            FadeIn(_track);
            FadeIn(_outline);

            if (_box)
            {
                // In place of the box's subtitle, while it's marked: where inside the active state is.
                _subtitle = view.Q<Label>("subtitle");
                _inside = new Label { name = "my-state-machine__active-inside", pickingMode = PickingMode.Ignore };
                _inside.style.color = StateMachineStyle.ActiveColor;
                _inside.style.unityFontStyleAndWeight = FontStyle.Bold;
                if (_subtitle?.parent != null)
                {
                    _inside.style.fontSize = _subtitle.resolvedStyle.fontSize;
                    _subtitle.parent.Insert(_subtitle.parent.IndexOf(_subtitle) + 1, _inside);
                    _subtitle.style.display = DisplayStyle.None;
                }
                else
                {
                    (view.Q(ContentContainerName) ?? view).Add(_inside);
                }

                SetInside(target.Inside);
            }

            // A state that just became active, or a window that just opened on one: bring it into view.
            CanvasFollow.Reveal(view);
        }

        /// <summary>Matches the track to the strip's height and both to the view's corners, which only layout knows.</summary>
        void Fit()
        {
            // The track shares the strip's parent in the hierarchy, the content container, so it takes the strip's own
            // rectangle. (Not the logical parent, which UI Toolkit reports differently for the two.) An
            // absolute element's insets count from inside the container's border, the strip's layout from outside it.
            VisualElement strip = _view.Q(className: StripClass);
            VisualElement container = _track.hierarchy.parent;
            Rect area = strip != null && strip.hierarchy.parent == container ? strip.layout : Rect.zero;
            if (float.IsNaN(area.height) || float.IsNaN(area.y))
                area = Rect.zero;
            float borderTop = container == null ? 0f : Number(container.resolvedStyle.borderTopWidth);
            float borderLeft = container == null ? 0f : Number(container.resolvedStyle.borderLeftWidth);
            float radius = _view.resolvedStyle.borderTopLeftRadius;
            if (float.IsNaN(radius))
                radius = 0f;

            // Exactly over the strip, the same height as the strip any other state shows. The container clips it to
            // the card's rounded corners, as it clips the strip.
            _track.style.left = area.x - borderLeft;
            _track.style.top = area.y - borderTop;
            _track.style.width = area.width;
            _track.style.height = area.height;
            _track.style.display = area.height > 0f ? DisplayStyle.Flex : DisplayStyle.None;

            _fill.style.left = 0;
            _fill.style.top = 0;
            _fill.style.bottom = 0;

            // The outline follows the view's own corners, so the two curves coincide.
            _outline.style.borderTopLeftRadius = _outline.style.borderTopRightRadius = radius;
            _outline.style.borderBottomLeftRadius = _outline.style.borderBottomRightRadius = radius;
        }

        static float Number(float value) => float.IsNaN(value) ? 0f : value;

        void ShowMode()
        {
            if (_fill != null)
                _fill.style.display = _held ? DisplayStyle.None : DisplayStyle.Flex;
            if (_stripes != null)
                _stripes.style.display = _held ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Angled highlight stripes across the track, shifted by the current phase so they scroll forward.</summary>
        /// <remarks>Reads the phase from the element it paints, which <see cref="SetHeld"/> keeps up to date.</remarks>
        static void DrawStripes(MeshGenerationContext context)
        {
            VisualElement stripes = context.visualElement;
            float stripePhase = stripes.userData is float phase ? phase : 0f;
            Rect area = stripes.contentRect;
            float height = area.height;
            if (height <= 0f || area.width <= 0f)
                return;

            float width = StripeWidth * height;
            float period = width + StripeGap * height;
            Painter2D painter = context.painter2D;
            painter.fillColor = StateMachineStyle.ActiveColor;

            // Each stripe leans forward by one track height; start far enough left that the first one covers the edge.
            for (float x = -height - period + stripePhase * period; x < area.width; x += period)
            {
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, height));
                painter.LineTo(new Vector2(x + height, 0f));
                painter.LineTo(new Vector2(x + height + width, 0f));
                painter.LineTo(new Vector2(x + width, height));
                painter.ClosePath();
                painter.Fill();
            }
        }

        void Detach()
        {
            if (_stripes != null)
                _stripes.generateVisualContent -= DrawStripes;
            _outline?.RemoveFromHierarchy();
            _track?.RemoveFromHierarchy();
            RemoveInside();
            _outline = _track = _fill = _stripes = null;
            _view = null;
        }

        /// <summary>
        /// Whether a graph window titled <paramref name="title"/> shows the canvas: the graph's name for the root
        /// canvas, and "(graph) Sub-Machine" for a sub-machine's, with the graph's name shortened to fit.
        /// </summary>
        internal static bool ShowsCanvas(string title, string graphName, string canvasName)
        {
            if (canvasName == null)
                return title == graphName;

            string suffix = ") " + canvasName;
            return title.StartsWith("(") && title.EndsWith(suffix);
        }

        static VisualElement Overlay(string name)
        {
            var element = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            element.style.position = Position.Absolute;
            return element;
        }

        /// <summary>
        /// The view of the state titled <paramref name="stateTitle"/>, when exactly one graph window showing the
        /// canvas it's on is on screen and has exactly one.
        /// </summary>
        static VisualElement FindView(string graphName, string canvasName, string stateTitle, string viewType)
        {
            VisualElement found = null;
            int matches = 0;
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().Name != GraphWindowType || !ShowsCanvas(window.titleContent.text.TrimEnd('*', ' '), graphName, canvasName))
                    continue;
                if (window.rootVisualElement.panel == null)
                    continue; // closed, or behind another tab

                window.rootVisualElement.Query<VisualElement>().ForEach(element =>
                {
                    if (element.GetType().Name != viewType || element.Q<Label>("label")?.text != stateTitle)
                        return;
                    found = element;
                    matches++;
                });
            }

            return matches == 1 ? found : null;
        }
    }
}
