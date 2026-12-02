using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>The look of a state machine graph, from the My Gamedev Tools design system.</summary>
    /// <remarks>
    /// <para>
    /// Entry is green and Any State blue, each with its own icon, and every other state has a gray strip. In a
    /// sub-machine, Exit is red with its own icon, and a sub-machine's box is teal, with Graph Toolkit's subgraph icon
    /// (colored by <see cref="SubMachineBoxColor"/>, since the toolkit ignores a color set on a box).
    /// Transitions out of Entry and Any State take their state's color, the rest are neutral, and Entry's Always
    /// fallback is dashed. In play mode, live highlighting marks the active state and the transition just taken in amber, and
    /// what was just left in tomato. Each color follows the Editor skin: the design system's dark theme on the dark
    /// skin, and tints of the same hues chosen to read on the light skin's gray canvas. The icons follow it too,
    /// through Unity's <c>d_</c> naming.
    /// </para>
    /// <para>
    /// Colors and dashes are display properties: Graph Toolkit doesn't save them in the graph file, so the package
    /// sets them each time a graph loads or changes, and graph files never change because of them. A color an author
    /// picks for a state in the editor is saved, and wins. A state whose own <c>OnEnable</c> sets
    /// <c>DefaultColor</c> keeps it too.
    /// </para>
    /// <para>
    /// Graph Toolkit draws its own icon on a state that doesn't name one. Give your states the plain look, with no
    /// icon, through the stylesheet argument of their <c>[State]</c> attribute:
    /// </para>
    /// <code>
    /// [Serializable, State("Combat", null, "Dashing", StateMachineStyle.PlainState)]
    /// class DashingState : State, IStateBuilder&lt;CharacterContext&gt; { ... }
    /// </code>
    /// </remarks>
    public static class StateMachineStyle
    {
        const string Icons = "Packages/com.mygamedevtools.state-machine/Editor/Icons/";

        /// <summary>Entry's icon: a play arrow.</summary>
        public const string EntryIcon = Icons + "Entry.png";

        /// <summary>Any State's icon: an asterisk, for "from any state".</summary>
        public const string AnyStateIcon = Icons + "AnyState.png";

        /// <summary>Exit's icon: an arrow leaving a bracket, Entry's counterpart.</summary>
        public const string ExitIcon = Icons + "Exit.png";

        /// <summary>
        /// A state card with no icon: pass it as the fourth argument, the stylesheet, of your states' <c>[State]</c>
        /// attribute.
        /// </summary>
        public const string PlainState = "Packages/com.mygamedevtools.state-machine/Editor/Styles/PlainState.uss";

        // As (dark skin, light skin): the design system's dark tokens, and light tints of the same hues.
        internal static Color EntryColor => Skin(0x4E9F3D, 0x3F8F33);      // success
        internal static Color AnyStateColor => Skin(0x4182DA, 0x3478D4);   // info
        internal static Color ExitColor => Skin(0xDE5060, 0xC9404F);       // error
        internal static Color SubMachineColor => Skin(0x29A19C, 0x1F8A85); // teal: a sub-machine's box
        internal static Color StateColor => Skin(0x5F5F69, 0x8E8C86);      // gray strip
        internal static Color TransitionColor => Skin(0xC9C5BA, 0x45433E); // dust, stone

        // Live highlighting.
        internal static Color ActiveColor => Skin(0xF3A712, 0xE89A00);     // amber: the active state, the transition just taken
        internal static Color PastColor => Skin(0xE4572E, 0xDC4A22);       // tomato: what was just left, fading out
        internal static Color TrackColor => StateColor;                   // the active state's strip, under its progress
        internal static Color DimmedColor => Skin(0x3A3A44, 0x7A7A7A);     // at rest

        // Arrow heads carry a transition's rule count, in white on the dark skin and black on the light one, so their
        // fill takes a deeper shade than the line on the dark skin and a lighter one on the light skin.
        internal static Color EntryArrowColor => Skin(0x408232, 0xA9D49A);
        internal static Color AnyStateArrowColor => Skin(0x3875C8, 0xA9C6EE);
        internal static Color TransitionArrowColor => Skin(0x7D7A72, 0xC9C5BA);

        /// <summary>Graph Toolkit's width for a transition's line, which a transition shows until something sets another.</summary>
        internal const float TransitionWidth = 2f;

        /// <summary>Graph Toolkit's own color for a state's strip, which a state shows until something sets another.</summary>
        static readonly Color s_toolkitStateColor = new Color(0.294f, 0.533f, 0.675f);

        /// <summary>Colors every state and transition of <paramref name="graph"/>. Changes nothing that's saved.</summary>
        internal static void Apply(Unity.GraphToolkit.Editor.StateMachine graph)
        {
            foreach (IState state in graph.GetStates())
            {
                if (state is State own)
                {
                    if (own is Entry)
                        own.DefaultColor = EntryColor;
                    else if (own is AnyState)
                        own.DefaultColor = AnyStateColor;
                    else if (own is Exit)
                        own.DefaultColor = ExitColor;
                    else if (Approximately(own.DefaultColor, s_toolkitStateColor))
                        own.DefaultColor = StateColor;
                }


                Color line = state is Entry ? EntryColor : state is AnyState ? AnyStateColor : TransitionColor;
                Color arrow = state is Entry ? EntryArrowColor : state is AnyState ? AnyStateArrowColor : TransitionArrowColor;
                foreach (ITransition transition in state.GetOutgoingTransitions())
                {
                    transition.LineColor = line;
                    transition.FillColor = arrow;
                    transition.IsDashed = transition.GetRules().Any(StateMachineCompiler.IsFallback);
                }
            }
        }

        static bool Approximately(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.005f && Mathf.Abs(a.g - b.g) < 0.005f && Mathf.Abs(a.b - b.b) < 0.005f && Mathf.Abs(a.a - b.a) < 0.005f;

        static Color Skin(int dark, int light) => Hex(EditorGUIUtility.isProSkin ? dark : light);

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
