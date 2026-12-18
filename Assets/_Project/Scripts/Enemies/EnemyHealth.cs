using System;
using UnityEngine;
using AdaptiveArena.Combat;

namespace AdaptiveArena.Enemies
{
    /// <summary>
    /// Enemy health. Implements <see cref="IDamageable"/> so both the gun
    /// raycast and the sword overlap can damage it. Raises <see cref="OnDied"/>
    /// for the enemy controller and is destroyed after a short delay.
    /// </summary>
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField] private float maxHealth = 60f;

        [Header("Death")]
        [SerializeField] private float destroyDelay = 1.5f;

        public float CurrentHealth { get; private set; }
        public float MaxHealth => maxHealth;
        public bool IsAlive => CurrentHealth > 0f;
        public Transform Transform => transform;
        public float DestroyDelay => destroyDelay;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDied;

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, GameObject source)
        {
            if (!IsAlive || amount <= 0f) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0f)
            {
                // The dying model remains visible, but must release the firing lane immediately.
                if (TryGetComponent(out CapsuleCollider capsule)) capsule.enabled = false;
                OnDied?.Invoke();
                Destroy(gameObject, destroyDelay);
            }
        }

        public void ResetHealth()
        {
            if (TryGetComponent(out CapsuleCollider capsule)) capsule.enabled = true;
            CurrentHealth = maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }
    }
}
