using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>
    /// Every <see cref="StateMachineHost{TContext}"/>'s inspector, with an Info section in play mode: the active
    /// state, how long it has run, and each context value as the graph's conditions see it right now.
    /// </summary>
    /// <remarks>
    /// The Blackboard in the graph window shows only defaults, so this is where live values are read, the way a
    /// Rigidbody's Info section shows its velocity. It reads, never writes, and refreshes while it's visible. A
    /// host with its own custom editor replaces this one.
    /// </remarks>
    [CustomEditor(typeof(StateMachineHost<>), true)]
    internal sealed class StateMachineHostEditor : UnityEditor.Editor
    {
        const int RefreshMilliseconds = 100;

        Foldout _info;
        TextField _state;
        LongField _ticks;
        VisualElement _values;
        Type _valuesContext;
        readonly List<(ContextValueDefinition Definition, VisualElement Field)> _fields = new List<(ContextValueDefinition, VisualElement)>();

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            InspectorElement.FillDefaultInspector(root, serializedObject, this);

            _info = new Foldout { text = "Info", value = true, viewDataKey = "MyGameDevTools.StateMachine.HostInfo" };
            _state = ReadOnly(new TextField("State"));
            _ticks = ReadOnly(new LongField("Ticks In State"));
            _values = new VisualElement();
            _info.Add(_state);
            _info.Add(_ticks);
            _info.Add(_values);
            root.Add(_info);

            Refresh();
            root.schedule.Execute(Refresh).Every(RefreshMilliseconds);
            return root;
        }

        static T ReadOnly<T>(T field) where T : VisualElement
        {
            field.SetEnabled(false);
            field.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            return field;
        }

        void Refresh()
        {
            bool playing = EditorApplication.isPlaying;
            _info.style.display = playing ? DisplayStyle.Flex : DisplayStyle.None;
            if (!playing || !_info.value)
                return;

            IDrivenStateMachine machine = (target as IStateMachineHost)?.Machine;
            if (machine == null || !machine.IsRunning || machine.Asset == null)
            {
                _state.SetValueWithoutNotify("(not running)");
                _ticks.SetValueWithoutNotify(0);
                _values.style.display = DisplayStyle.None;
                return;
            }

            _state.SetValueWithoutNotify(machine.Asset.GetStatePath(machine.ActiveState));
            _ticks.SetValueWithoutNotify(StateMachineReadout.TicksInState(machine));
            _values.style.display = DisplayStyle.Flex;

            if (_valuesContext != machine.ContextType)
                BuildValueFields(machine.ContextType);

            foreach ((ContextValueDefinition definition, VisualElement field) in _fields)
                Show(field, definition, machine.Context);
        }

        void BuildValueFields(Type contextType)
        {
            _valuesContext = contextType;
            _values.Clear();
            _fields.Clear();
            IReadOnlyList<ContextValueDefinition> definitions = StateMachineReadout.Values(contextType);
            if (definitions.Count == 0)
                return;

            _values.Add(new Label("Context Values") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4, marginLeft = 3 } });
            foreach (ContextValueDefinition definition in definitions)
            {
                VisualElement field = definition.Type == typeof(bool) ? new Toggle(definition.Name)
                    : definition.Type == typeof(int) ? new IntegerField(definition.Name)
                    : definition.Type == typeof(float) ? new FloatField(definition.Name)
                    : definition.Type.IsEnum ? new EnumField(definition.Name, (Enum)Enum.ToObject(definition.Type, 0))
                    : new TextField(definition.Name);
                _values.Add(ReadOnly(field));
                _fields.Add((definition, field));
            }
        }

        static void Show(VisualElement field, ContextValueDefinition definition, object context)
        {
            object value;
            try
            {
                value = StateMachineReadout.Read(definition, context);
                field.tooltip = null;
            }
            catch (Exception exception)
            {
                // A getter can fail mid-play, for example on a destroyed component. Say so, rather than log every refresh.
                field.tooltip = $"Couldn't read '{definition.Name}': {(exception.InnerException ?? exception).Message}";
                return;
            }

            switch (field)
            {
                case Toggle toggle: toggle.SetValueWithoutNotify((bool)value); break;
                case IntegerField integer: integer.SetValueWithoutNotify((int)value); break;
                case FloatField number: number.SetValueWithoutNotify((float)value); break;
                case EnumField enumeration: enumeration.SetValueWithoutNotify((Enum)value); break;
                case TextField text: text.SetValueWithoutNotify(value?.ToString()); break;
            }
        }
    }
}
