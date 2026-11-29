using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Keeps the camera at a fixed offset from a target, smoothly.</summary>
    [AddComponentMenu("My State Machine/Samples/Follow Camera")]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField]
        Transform _target;

        [SerializeField]
        Vector3 _offset = new Vector3(0f, 3.4f, -5.6f);

        [SerializeField]
        float _sharpness = 6f;

        void LateUpdate()
        {
            if (_target == null)
                return;

            Vector3 goal = _target.position + _offset;
            transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-_sharpness * Time.deltaTime));
            transform.LookAt(_target.position + Vector3.up * 1f);
        }
    }
}
