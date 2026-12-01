using System;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>How far the active state has run toward the end of its time, for live highlighting's progress bar.</summary>
    /// <remarks>
    /// A state that reports its own <see cref="RuntimeState{TContext}.Progress"/> is the authority, and
    /// <see cref="StateProgress"/> reads it. For the others, the bar is a reading of the graph: the state's time is its
    /// shortest exit on time alone: the earliest tick by which one of its rules is sure to pass, whatever else
    /// happens, through Ticks In State lower bounds such as <c>Ticks In State ≥ 20</c>. A rule that also waits for
    /// something else, like a combo window that needs a press, isn't sure to pass, so it doesn't count. An Or is sure
    /// to pass once any of its branches is, so <c>When Done</c> OR <c>Ticks In State ≥ 30</c> leaves by tick 30 at the
    /// latest. A state with neither is held: it has no progress to show.
    /// </remarks>
    internal static class LiveProgress
    {
        /// <summary>
        /// The ticks after which <paramref name="state"/> leaves on time alone, or null when no rule of its own does.
        /// <paramref name="context"/> supplies Ticks In State vs Variable operands.
        /// </summary>
        public static uint? ExitTicks(StateMachineAsset asset, int state, object context)
        {
            if (asset == null || state < 0 || state >= asset.StateCount)
                return null;

            uint? shortest = null;
            ref readonly RuleSet rules = ref asset.StateRules(state);
            for (int i = rules.First, end = rules.First + rules.Count; i < end; i++)
            {
                if (TimeOnly(asset, asset.Rules[i].Root, context, out uint ticks) && (shortest == null || ticks < shortest))
                    shortest = ticks;
            }

            return shortest;
        }

        /// <summary>The share of <paramref name="exitTicks"/> that <paramref name="ticksInState"/> covers, from 0 to 1.</summary>
        public static float Fraction(uint ticksInState, uint exitTicks) =>
            exitTicks == 0 ? 1f : Math.Min(1f, (float)ticksInState / exitTicks);

        /// <summary>
        /// The progress <paramref name="state"/> reports itself, from 0 to 1, or null when it reports none, or throws.
        /// </summary>
        public static float? StateProgress(StateMachineAsset asset, int state, object context, in StateInfo info)
        {
            if (asset == null || state < 0 || state >= asset.StateCount)
                return null;

            float? progress;
            try
            {
                progress = asset.GetState(state)?.ProgressOf(context, info);
            }
            catch (Exception)
            {
                // Game code that throws here would throw in the game too; the editor shows no progress rather than break.
                return null;
            }

            if (progress is not float value || float.IsNaN(value))
                return null;
            return Math.Max(0f, Math.Min(1f, value));
        }

        /// <summary>Where a held state's stripes are in their cycle of <paramref name="periodTicks"/>, from 0 up to 1.</summary>
        public static float Phase(uint ticksInState, uint periodTicks) =>
            periodTicks == 0 ? 0f : (float)(ticksInState % periodTicks) / periodTicks;

        /// <summary>Whether a condition tree is sure to pass on time alone, and the tick it's sure to pass by.</summary>
        static bool TimeOnly(StateMachineAsset asset, int node, object context, out uint ticks)
        {
            ticks = 0;
            ref readonly ConditionNode n = ref asset.Nodes[node];
            switch (n.Kind)
            {
                case ConditionNodeKind.TicksInState:
                    return LowerBound(asset, asset.Ticks[n.Leaf], context, out ticks);

                case ConditionNodeKind.And:
                {
                    if (n.Count == 0)
                        return false;

                    // Sure to pass only if every child is, once the latest of them is.
                    for (int i = n.First, end = n.First + n.Count; i < end; i++)
                    {
                        if (!TimeOnly(asset, asset.Children[i], context, out uint child))
                            return false;
                        ticks = Math.Max(ticks, child);
                    }

                    return true;
                }

                case ConditionNodeKind.Or:
                {
                    // Sure to pass once any child is: the earliest of those that are. The others may pass sooner, but
                    // nothing says when.
                    bool sure = false;
                    ticks = uint.MaxValue;
                    for (int i = n.First, end = n.First + n.Count; i < end; i++)
                    {
                        if (TimeOnly(asset, asset.Children[i], context, out uint child))
                        {
                            sure = true;
                            ticks = Math.Min(ticks, child);
                        }
                    }

                    if (!sure)
                        ticks = 0;
                    return sure;
                }

                default:
                    return false;
            }
        }

        /// <summary>The tick a Ticks In State leaf starts passing on, when it's a lower bound (≥ or &gt;).</summary>
        static bool LowerBound(StateMachineAsset asset, in TickLeaf leaf, object context, out uint ticks)
        {
            ticks = 0;
            long operand;
            if (!leaf.ReadsValue)
                operand = leaf.Operand;
            else if (!TryReadInt(asset, asset.Values[leaf.ValueLeaf].Name, context, out int value))
                return false;
            else
                operand = value;

            switch (leaf.Comparison)
            {
                case ValueComparison.GreaterOrEqual:
                    ticks = (uint)Math.Max(0L, operand);
                    return true;
                case ValueComparison.Greater:
                    ticks = (uint)Math.Max(0L, operand + 1);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Reads an int context value through the getter the graph's conditions use.</summary>
        static bool TryReadInt(StateMachineAsset asset, string name, object context, out int value)
        {
            value = 0;
            if (context == null || asset.ContextValues == null)
                return false;

            foreach (ContextValueDefinition definition in asset.ContextValues.Definitions)
            {
                if (definition.Name != name || definition.Kind != ContextValueKind.Int)
                    continue;

                try
                {
                    value = (int)definition.Getter.DynamicInvoke(context);
                    return true;
                }
                catch (Exception)
                {
                    // A getter that throws, or a context of another type: no progress, rather than a broken editor.
                    return false;
                }
            }

            return false;
        }
    }
}
