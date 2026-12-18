using UnityEngine;
using AdaptiveArena.Data;
using System;

namespace AdaptiveArena.Combat
{
    /// <summary>
    /// Shared base for all player weapons. Handles the common timing/cooldown
    /// rules and equip/unequip behaviour so individual weapons only need to
    /// implement their own <see cref="PerformAttack"/> logic.
    ///
    /// Adding a new weapon later only requires a new subclass; the player
    /// controller and weapon switcher do not need to change.
    /// </summary>
    public abstract class WeaponBase : MonoBehaviour
    {
        [Header("Common Weapon Settings")]
        [SerializeField] protected string displayName = "Weapon";
        [SerializeField] protected float damage = 10f;
        [SerializeField] protected float cooldown = 0.3f;
        [SerializeField] protected LayerMask hitMask = ~0;

        protected float nextUseTime;

        public string DisplayName => displayName;
        public float Damage => damage;
        public float Cooldown => cooldown;
        public bool IsReady => Time.time >= nextUseTime;

        /// <summary>Raised after a successful attack (used by animation adapters).</summary>
        public event Action<WeaponBase> AttackPerformed;
        public event Action<Vector3> Impact;

        protected void ReportImpact(Vector3 point)
        {
            Impact?.Invoke(point);
        }

        /// <summary>Called when this weapon becomes the active weapon.</summary>
        public virtual void OnEquipped()
        {
            gameObject.SetActive(true);
        }

        /// <summary>Called when another weapon becomes active.</summary>
        public virtual void OnUnequipped()
        {
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Attempts to use the weapon. Returns true if the attempt was actually
        /// executed (i.e. the cooldown had elapsed).
        /// </summary>
        public bool TryUse(PlayerTelemetry telemetry)
        {
            if (!IsReady) return false;

            nextUseTime = Time.time + cooldown;
            PerformAttack(telemetry);
            AttackPerformed?.Invoke(this);
            return true;
        }

        /// <summary>Weapon-specific attack implementation.</summary>
        protected abstract void PerformAttack(PlayerTelemetry telemetry);
    }
}
