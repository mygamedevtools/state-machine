using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Binds Blackboard variables to context values, and reads variable condition operands.</summary>
    [NoAutoStaticsCleanup] // a reflection cache, safe to keep across play sessions
    internal static class ContextValueBinding
    {
        static PropertyInfo s_enumValueProperty;

        public static IReadOnlyList<ContextValueDefinition> Definitions(Type valuesType) =>
            ((ContextValues)Activator.CreateInstance(valuesType)).Definitions;

        public static ValueComparison ToRuntime(ConditionComparison comparison) => comparison switch
        {
            ConditionComparison.Equal => ValueComparison.Equal,
            ConditionComparison.NotEqual => ValueComparison.NotEqual,
            ConditionComparison.Less => ValueComparison.Less,
            ConditionComparison.LessOrEqual => ValueComparison.LessOrEqual,
            ConditionComparison.Greater => ValueComparison.Greater,
            ConditionComparison.GreaterOrEqual => ValueComparison.GreaterOrEqual,
            _ => throw new ArgumentOutOfRangeException(nameof(comparison), comparison, null),
        };

        /// <summary>
        /// The integer behind an enum operand. Graph Toolkit stores enum values as an internal
        /// <c>EnumValueReference</c> holding the underlying integer, so this is the one place the package reads a
        /// toolkit internal. An editor test fails loudly if a later version renames it.
        /// </summary>
        public static bool TryGetEnumInt(object operand, out int value)
        {
            switch (operand)
            {
                case null:
                    value = 0;
                    return false;
                case Enum enumValue:
                    value = Convert.ToInt32(enumValue);
                    return true;
                case int integer:
                    value = integer;
                    return true;
            }

            PropertyInfo property = s_enumValueProperty;
            if (property == null || property.DeclaringType != operand.GetType())
            {
                property = operand.GetType().GetProperty("Value", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (property == null || property.PropertyType != typeof(int))
                {
                    value = 0;
                    return false;
                }

                s_enumValueProperty = property;
            }

            value = (int)property.GetValue(operand);
            return true;
        }
    }
}
