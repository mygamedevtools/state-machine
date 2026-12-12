using System.Collections.Generic;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Everything Ellen's states and conditions need, built once per character.</summary>
    /// <remarks>
    /// States are shared by every character running the graph, so anything that belongs to one character lives
    /// here: her input, her body, and the presentation's memory of what it last showed.
    /// </remarks>
    public sealed class EllenContext
    {
        public readonly EllenInput Input;
        public readonly EllenBody Body;
        public readonly EllenPresenter Presenter;

        /// <summary>Scratch space for a swing's overlap query, so finding what she hits allocates nothing.</summary>
        public readonly Collider[] HitBuffer = new Collider[8];

        /// <summary>What the current swing has already hit, so each box is hit at most once per swing.</summary>
        public readonly List<BoxBody> SwingHits = new List<BoxBody>(8);

        public EllenContext(GameObject gameObject)
        {
            Input = gameObject.GetComponent<EllenInput>();
            Body = gameObject.GetComponent<EllenBody>();
            Presenter = new EllenPresenter(Body, gameObject.GetComponentInChildren<Animator>());
        }

        /// <summary>The move input as a world direction on the ground.</summary>
        public Vector3 MoveDirection => new Vector3(Input.Move.x, 0f, Input.Move.y);
    }
}
