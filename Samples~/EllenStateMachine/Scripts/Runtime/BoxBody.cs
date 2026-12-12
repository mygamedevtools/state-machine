using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>A breakable box: its health, the damage waiting to be taken, its collider, and its two models.</summary>
    /// <remarks>
    /// Whatever hits the box only adds to <see cref="PendingDamage"/>. The box's graph decides when, and whether, to
    /// take it, so the hit is never lost to the order machines tick in, and a state that ignores hits simply leaves
    /// it pending.
    /// </remarks>
    [AddComponentMenu("My State Machine/Samples/Box Body")]
    public sealed class BoxBody : MonoBehaviour
    {
        [SerializeField]
        int _maxHealth = 3;

        [SerializeField]
        GameObject _intact;

        [SerializeField]
        GameObject _broken;

        Collider _collider;

        public int Health { get; set; }

        public int MaxHealth => _maxHealth;

        /// <summary>Damage dealt to the box that its graph hasn't taken yet.</summary>
        public int PendingDamage { get; private set; }

        public GameObject Intact => _intact;

        public GameObject Broken => _broken;

        void Awake()
        {
            Health = _maxHealth;
            _collider = GetComponent<Collider>();
        }

        /// <summary>Records a hit. It changes nothing else: the box's graph reacts to the pending damage.</summary>
        public void Strike(int damage) => PendingDamage += damage;

        /// <summary>Returns the pending damage and clears it.</summary>
        public int TakePendingDamage()
        {
            int damage = PendingDamage;
            PendingDamage = 0;
            return damage;
        }

        /// <summary>Whether Ellen's swings can find it.</summary>
        public bool Solid
        {
            get => _collider.enabled;
            set => _collider.enabled = value;
        }
    }
}
