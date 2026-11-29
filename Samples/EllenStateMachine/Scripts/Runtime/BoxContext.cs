using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Everything a box's states need, built once per box.</summary>
    public sealed class BoxContext
    {
        public readonly BoxBody Body;
        public readonly BoxPresenter Presenter;

        public BoxContext(GameObject gameObject)
        {
            Body = gameObject.GetComponent<BoxBody>();
            Presenter = new BoxPresenter(Body);
        }
    }
}
