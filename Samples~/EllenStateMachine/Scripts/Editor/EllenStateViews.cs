using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGameDevTools.StateMachine.Samples.Editor
{
    /// <summary>
    /// A one-line summary of a state's options under its title, so states built from the same class read apart on the
    /// canvas: Combo 1 to Combo 4 are one class with different hit windows. Options otherwise show only in the Graph
    /// Inspector.
    /// </summary>
    abstract class OptionSummaryView<TState> : StateView<TState> where TState : State
    {
        const long RefreshMilliseconds = 250;

        Label _summary;

        protected abstract string Summarize(TState state);

        public override void OnViewBuilt()
        {
            _summary = new Label();
            _summary.style.unityTextAlign = TextAnchor.MiddleCenter;
            _summary.style.fontSize = 10;
            _summary.style.opacity = 0.7f;
            _summary.style.marginBottom = 4;
            _summary.pickingMode = PickingMode.Ignore;
            // Options change in the Graph Inspector, which doesn't notify the state's view.
            _summary.schedule.Execute(Refresh).Every(RefreshMilliseconds);
            View.Root.Add(_summary);
            Refresh();
        }

        public override void OnViewAttached() => Refresh();

        public override void OnCullingChanged(bool cullingEnabled)
        {
            if (!cullingEnabled && _summary != null && _summary.parent == null)
                View.Root.Add(_summary);
        }

        void Refresh()
        {
            if (_summary == null || State == null)
                return;
            string text = Summarize(State);
            if (_summary.text != text)
                _summary.text = text;
        }

        protected static int Int(IState state, string name) => state.GetOptionByName(name) is { } o && o.TryGetValue(out int v) ? v : 0;

        protected static float Float(IState state, string name) => state.GetOptionByName(name) is { } o && o.TryGetValue(out float v) ? v : 0f;
    }

    sealed class MeleeAttackView : OptionSummaryView<MeleeAttackNode>
    {
        protected override string Summarize(MeleeAttackNode s) =>
            $"hits ticks {Int(s, MeleeAttackNode.HitFromOption)}–{Int(s, MeleeAttackNode.HitUntilOption)} · {Int(s, MeleeAttackNode.DamageOption)} damage";
    }

    sealed class LocomotionView : OptionSummaryView<LocomotionNode>
    {
        protected override string Summarize(LocomotionNode s) => $"{Float(s, LocomotionNode.SpeedOption):0.#} units/s";
    }
}
