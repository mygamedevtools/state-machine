using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Creates local sub-machines from code, for tests, through the package's <see cref="StateMachineAuthoring"/>.</summary>
    public static class TestSubMachines
    {
        /// <summary>Adds an empty local sub-machine named <paramref name="name"/> to <paramref name="parent"/> and returns its box.</summary>
        /// <remarks>Call it inside the parent's undo recording, like any other edit.</remarks>
        public static IState Add(Unity.GraphToolkit.Editor.StateMachine parent, string name, Vector2 position = default) =>
            parent.AddSubMachine(name, position);

        /// <summary>The state machine inside a box made by <see cref="Add"/>.</summary>
        public static Unity.GraphToolkit.Editor.StateMachine Inside(IState box) => ((ISubgraphState)box).GetSubgraphAsStateMachine();
    }
}
