using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Reads a running machine's state and its context's values, for the host's play-mode inspector.</summary>
    /// <remarks>
    /// Graph Toolkit's Blackboard only shows a variable's default, stored in the graph asset; the live values exist
    /// only in each character's context. This reads them through the same getters the graph's conditions use.
    /// Editor-only and boxing, so it's meant for one selected character, a few times a second.
    /// </remarks>
    [NoAutoStaticsCleanup] // a cache of declarations, which only change with a domain reload
    internal static class StateMachineReadout
    {
        static readonly Dictionary<Type, IReadOnlyList<ContextValueDefinition>> s_values = new Dictionary<Type, IReadOnlyList<ContextValueDefinition>>();

        /// <summary>
        /// The values declared for a context type, in declaration order. Empty when it declares none, when several
        /// <c>ContextValues</c> classes compete for it, or when its declarations are invalid: compiling the graph
        /// reports those, and the inspector shouldn't break over them.
        /// </summary>
        public static IReadOnlyList<ContextValueDefinition> Values(Type contextType)
        {
            if (s_values.TryGetValue(contextType, out IReadOnlyList<ContextValueDefinition> values))
                return values;

            Type[] types = TypeCache.GetTypesDerivedFrom(typeof(ContextValues<>).MakeGenericType(contextType))
                .Where(type => !type.IsAbstract && !type.IsGenericTypeDefinition)
                .ToArray();
            values = Array.Empty<ContextValueDefinition>();
            if (types.Length == 1)
            {
                try
                {
                    values = ContextValueBinding.Definitions(types[0]);
                }
                catch (ArgumentException)
                {
                }
            }

            s_values[contextType] = values;
            return values;
        }

        /// <summary>A value as its declared type: a bool, an int, a float, or the enum member.</summary>
        public static object Read(ContextValueDefinition definition, object context)
        {
            object value = definition.Getter.DynamicInvoke(context);
            return definition.Type.IsEnum ? Enum.ToObject(definition.Type, (int)value) : value;
        }

        /// <summary>How many ticks the active state has run, on the driver's clock.</summary>
        public static uint TicksInState(IDrivenStateMachine machine) =>
            new StateInfo(StateMachineDriver.Clock.Tick, machine.EnteredTick, StateInfo.None, StateInfo.None).TicksInState;
    }
}
