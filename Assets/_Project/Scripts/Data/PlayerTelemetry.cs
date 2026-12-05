using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>
    /// Lightweight container that records the player's combat behaviour.
    ///
    /// PHASE 1 SCOPE: This component only RECORDS statistics. No enemy or
    /// adaptive system reads these values yet. The data is intentionally
    /// exposed through read-only properties so future phases (performance
    /// scoring / combat-style classification) can consume it safely.
    /// </summary>
    public class PlayerTelemetry : MonoBehaviour
    {
        [Header("Health Snapshot (mirrored from PlayerHealth)")]
        [SerializeField] private float currentHealth;
        [SerializeField] private float maxHealth = 100f;

        // ---- Ranged weapon statistics ----
        public int RangedShots { get; private set; }
        public int RangedHits { get; private set; }

        // ---- Melee weapon statistics ----
        public int MeleeAttacks { get; private set; }
        public int MeleeHits { get; private set; }

        // ---- Damage / health ----
        public float DamageTaken { get; private set; }
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;

        // ---- Distance tracking (recorded when an attack lands) ----
        private float _attackDistanceSum;
        private int _attackDistanceSamples;
        private float _rangedDistanceSum;
        private int _rangedDistanceSamples;
        private float _meleeDistanceSum;
        private int _meleeDistanceSamples;

        /// <summary>Average player-to-enemy distance across all landed attacks.</summary>
        public float AverageAttackDistance =>
            _attackDistanceSamples > 0 ? _attackDistanceSum / _attackDistanceSamples : 0f;

        public float AverageRangedAttackDistance =>
            _rangedDistanceSamples > 0 ? _rangedDistanceSum / _rangedDistanceSamples : 0f;

        public float AverageMeleeAttackDistance =>
            _meleeDistanceSamples > 0 ? _meleeDistanceSum / _meleeDistanceSamples : 0f;

        // ---- Movement / time ----
        public float TimeSpentMoving { get; private set; }
        public float TimeAlive { get; private set; }

        // ---- Derived accuracy helpers (handy for later phases) ----
        public float RangedAccuracy => RangedShots > 0 ? (float)RangedHits / RangedShots : 0f;
        public float MeleeAccuracy => MeleeAttacks > 0 ? (float)MeleeHits / MeleeAttacks : 0f;

        private void Update()
        {
            // Time survived is useful for future performance scoring.
            TimeAlive += Time.deltaTime;
        }

        // ------------------------------------------------------------------
        // Recording API used by weapons and health.
        // ------------------------------------------------------------------

        public void SetHealth(float current, float max)
        {
            currentHealth = current;
            maxHealth = Mathf.Max(1f, max);
        }

        public void AddDamageTaken(float amount)
        {
            if (amount <= 0f) return;
            DamageTaken += amount;
        }

        public void RecordRangedShot()
        {
            RangedShots++;
        }

        public void RecordRangedHit(float distance)
        {
            RangedHits++;
            RecordDistance(distance, ranged: true);
        }

        public void RecordMeleeAttack()
        {
            MeleeAttacks++;
        }

        public void RecordMeleeHit(float distance)
        {
            MeleeHits++;
            RecordDistance(distance, ranged: false);
        }

        public void AddMovingTime(float deltaTime)
        {
            if (deltaTime > 0f) TimeSpentMoving += deltaTime;
        }

        private void RecordDistance(float distance, bool ranged)
        {
            if (distance < 0f) distance = 0f;

            _attackDistanceSum += distance;
            _attackDistanceSamples++;

            if (ranged)
            {
                _rangedDistanceSum += distance;
                _rangedDistanceSamples++;
            }
            else
            {
                _meleeDistanceSum += distance;
                _meleeDistanceSamples++;
            }
        }

        /// <summary>
        /// Clears all recorded combat statistics. Intended to be called at the
        /// beginning of a new round in a future phase.
        /// </summary>
        public void ResetStats()
        {
            RangedShots = 0;
            RangedHits = 0;
            MeleeAttacks = 0;
            MeleeHits = 0;
            DamageTaken = 0f;

            _attackDistanceSum = 0f;
            _attackDistanceSamples = 0;
            _rangedDistanceSum = 0f;
            _rangedDistanceSamples = 0;
            _meleeDistanceSum = 0f;
            _meleeDistanceSamples = 0;

            TimeSpentMoving = 0f;
            TimeAlive = 0f;
        }
    }
}
