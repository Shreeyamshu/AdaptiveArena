using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>
    /// Lightweight container that records the player's combat behaviour.
    ///
    /// Wave observers receive a value copy through IPlayerTelemetryReader.
    /// </summary>
    public class PlayerTelemetry : MonoBehaviour, IPlayerTelemetryReader
    {
        private int resetVersion;
        int IPlayerTelemetryReader.ResetVersion => resetVersion;

        TelemetrySnapshot IPlayerTelemetryReader.Capture() => new TelemetrySnapshot(
            resetVersion, RangedShots, RangedHits, MeleeAttacks, SuccessfulSwings, MeleeHits,
            DamageTaken, currentHealth, maxHealth, TimeSpentMoving, _attackDistanceSum, _attackDistanceSamples);

        [Header("Health Snapshot (mirrored from PlayerHealth)")]
        [SerializeField] private float currentHealth;
        [SerializeField] private float maxHealth = 100f;

        // ---- Ranged weapon statistics ----
        public int RangedShots { get; private set; }
        public int RangedHits { get; private set; }

        // ---- Melee weapon statistics ----
        public int MeleeAttacks { get; private set; }
        public int MeleeHits { get; private set; }
        public int SuccessfulSwings { get; private set; }
        private bool _hitThisSwing;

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
        public float MeleeAccuracy => MeleeAttacks > 0 ? (float)SuccessfulSwings / MeleeAttacks : 0f;

        private void Update()
        {
            // Time survived is useful for future performance scoring.
            if (currentHealth > 0f) TimeAlive += Time.deltaTime;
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
            _hitThisSwing = false;
        }

        public void RecordMeleeHit(float distance)
        {
            if (!_hitThisSwing && MeleeAttacks > 0)
            {
                SuccessfulSwings++;
                _hitThisSwing = true;
            }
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
            resetVersion++;
            RangedShots = 0;
            RangedHits = 0;
            MeleeAttacks = 0;
            MeleeHits = 0;
            SuccessfulSwings = 0;
            _hitThisSwing = false;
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
