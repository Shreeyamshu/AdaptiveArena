using System;
using UnityEngine;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;

namespace AdaptiveArena.Player
{
    /// <summary>
    /// Player health and damage handling. Implements <see cref="IDamageable"/>
    /// so enemies can damage the player through the same interface weapons use.
    /// On death the motor and weapons are disabled and an event is raised for
    /// the HUD.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField] private float maxHealth = 100f;

        [Header("References")]
        [SerializeField] private PlayerTelemetry telemetry;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private WeaponSwitcher weaponSwitcher;

        public float CurrentHealth { get; private set; }
        public float MaxHealth => maxHealth;
        public bool IsAlive => CurrentHealth > 0f;
        public Transform Transform => transform;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDied;
        public event Action OnRevived;

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        private void Start()
        {
            NotifyHealthChanged();
            PushTelemetry();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, GameObject source)
        {
            if (!IsAlive || amount <= 0f) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);

            if (telemetry != null)
            {
                telemetry.AddDamageTaken(amount);
            }

            NotifyHealthChanged();

            if (CurrentHealth <= 0f)
            {
                Die();
            }
        }

        private void NotifyHealthChanged()
        {
            PushTelemetry();
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        private void PushTelemetry()
        {
            if (telemetry != null)
            {
                telemetry.SetHealth(CurrentHealth, maxHealth);
            }
        }

        private void Die()
        {
            if (motor != null) motor.SetInputEnabled(false);
            if (weaponSwitcher != null) weaponSwitcher.SetInputEnabled(false);

            OnDied?.Invoke();
        }

        /// <summary>Restores full health; useful for a future round reset.</summary>
        public void ResetHealth()
        {
            CurrentHealth = maxHealth;
            if (motor != null) motor.SetInputEnabled(true);
            if (weaponSwitcher != null) weaponSwitcher.SetInputEnabled(true);
            NotifyHealthChanged();
            OnRevived?.Invoke();
        }
    }
}
