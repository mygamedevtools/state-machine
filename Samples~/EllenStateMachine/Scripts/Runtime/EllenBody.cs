using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Ellen's simulated body: where she is, how fast she's falling, and her health.</summary>
    /// <remarks>
    /// Changed only from state <c>OnTick</c> callbacks, so it moves once per fixed step whatever the frame rate.
    /// The ground is the plane y = 0, which keeps the sample about states rather than physics. Her capsule only
    /// keeps her out of solid things, such as an intact box; nothing pushes her.
    /// </remarks>
    [AddComponentMenu("My State Machine/Samples/Ellen Body")]
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class EllenBody : MonoBehaviour
    {
        [SerializeField]
        int _maxHealth = 3;

        [SerializeField]
        float _gravity = -18f;

        Vector3 _spawnPosition;
        Quaternion _spawnRotation;
        CapsuleCollider _capsule;
        readonly Collider[] _overlaps = new Collider[8];

        public int Health { get; set; }

        public int MaxHealth => _maxHealth;

        public float VerticalSpeed { get; set; }

        /// <summary>Increments whenever the body jumps somewhere instead of moving there, so presentation can snap.</summary>
        public int Teleports { get; private set; }

        public bool IsGrounded => transform.position.y <= 0.001f && VerticalSpeed <= 0f;

        void Awake()
        {
            Health = _maxHealth;
            _capsule = GetComponent<CapsuleCollider>();
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        /// <summary>One fixed step: horizontal velocity as given, gravity applied, the ground respected.</summary>
        public void Step(Vector3 horizontalVelocity, float deltaTime)
        {
            VerticalSpeed += _gravity * deltaTime;
            Vector3 position = transform.position + horizontalVelocity * deltaTime + Vector3.up * (VerticalSpeed * deltaTime);
            if (position.y <= 0f)
            {
                position.y = 0f;
                VerticalSpeed = 0f;
            }

            transform.position = StayOutOfSolids(position);
        }

        /// <summary>Slides the capsule horizontally out of whatever solid collider it ended up in.</summary>
        Vector3 StayOutOfSolids(Vector3 position)
        {
            Quaternion rotation = transform.rotation;
            float half = Mathf.Max(0f, _capsule.height * 0.5f - _capsule.radius);
            Vector3 center = position + rotation * _capsule.center;
            int count = Physics.OverlapCapsuleNonAlloc(
                center + Vector3.down * half, center + Vector3.up * half, _capsule.radius, _overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                if (other == _capsule)
                    continue;

                if (Physics.ComputePenetration(_capsule, position, rotation, other, other.transform.position, other.transform.rotation,
                        out Vector3 direction, out float distance))
                {
                    direction.y = 0f;
                    position += direction * distance;
                }
            }

            return position;
        }

        public void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction);
        }

        public void Respawn()
        {
            Health = _maxHealth;
            VerticalSpeed = 0f;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            Teleports++;
        }
    }
}
