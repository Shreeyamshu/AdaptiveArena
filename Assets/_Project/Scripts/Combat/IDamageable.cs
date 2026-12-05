using UnityEngine;

namespace AdaptiveArena.Combat
{
    /// <summary>
    /// Anything that can receive damage from a weapon or an enemy attack.
    /// Implemented by PlayerHealth and EnemyHealth.
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        Transform Transform { get; }

        /// <param name="amount">Damage to apply.</param>
        /// <param name="hitPoint">World-space contact point.</param>
        /// <param name="hitNormal">World-space surface normal at the contact.</param>
        /// <param name="source">The object that caused the damage (weapon or enemy).</param>
        void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, GameObject source);
    }
}
