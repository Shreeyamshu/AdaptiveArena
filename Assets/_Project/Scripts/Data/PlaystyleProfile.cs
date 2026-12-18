using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>Immutable observations for one completed wave. No tactics or difficulty decisions.</summary>
    public readonly struct PlaystyleProfile
    {
        public enum Style { InsufficientData, Ranged, Melee, Balanced }

        public readonly int Wave, Defeats;
        public readonly int Shots, Swings, RangedHits, SuccessfulSwings, MeleeHits, DistanceSamples;
        public readonly float Duration, MovingSeconds, DamageTaken, Health, MaxHealth, AverageHitDistance;
        public readonly float RangedShare, SmoothedRangedShare, Confidence;
        public readonly Style Classification;

        public int Attacks => Shots + Swings;
        public float RangedAccuracy => Ratio(RangedHits, Shots);
        public float MeleeAccuracy => Ratio(SuccessfulSwings, Swings);
        public float MovementFraction => Ratio(MovingSeconds, Duration);
        public float HealthFraction => Ratio(Health, MaxHealth);
        private static float Ratio(float value, float total) => total > 0 ? Mathf.Clamp01(value / total) : 0;

        public PlaystyleProfile(int wave, int defeats, float seconds,
            TelemetrySnapshot start, TelemetrySnapshot end, float gunCooldown, float swordCooldown,
            PlaystyleSettings settings, PlaystyleProfile previous)
        {
            this = default;
            if (start.ResetVersion != end.ResetVersion) return;

            Wave = wave;
            Defeats = defeats;
            Duration = Mathf.Max(0, seconds);
            Shots = end.Shots - start.Shots;
            Swings = end.Swings - start.Swings;
            RangedHits = end.RangedHits - start.RangedHits;
            SuccessfulSwings = end.SuccessfulSwings - start.SuccessfulSwings;
            MeleeHits = end.MeleeHits - start.MeleeHits;
            DamageTaken = end.DamageTaken - start.DamageTaken;
            Health = end.Health;
            MaxHealth = end.MaxHealth;
            MovingSeconds = end.MovingSeconds - start.MovingSeconds;
            DistanceSamples = end.DistanceSamples - start.DistanceSamples;
            if (DistanceSamples > 0)
                AverageHitDistance = (end.DistanceSum - start.DistanceSum) / DistanceSamples;

            if (!settings || !settings.IsValid || !(gunCooldown > 0) || !(swordCooldown > 0)
                || float.IsInfinity(gunCooldown) || float.IsInfinity(swordCooldown)) return;

            // Weight by nominal use time so a faster weapon does not dominate equal use.
            float ranged = Shots * gunCooldown;
            float melee = Swings * swordCooldown;
            RangedShare = Ratio(ranged, ranged + melee);
            if (Attacks < settings.MinimumAttacks) return;

            // Confidence describes sample support, not success or probability of correctness.
            Confidence = Mathf.Clamp01(Attacks / (2f * settings.MinimumAttacks));
            SmoothedRangedShare = previous.Classification == Style.InsufficientData
                ? RangedShare
                : Mathf.Lerp(previous.SmoothedRangedShare, RangedShare, settings.NewWaveWeight);

            float rangedThreshold = previous.Classification == Style.Ranged ? settings.Retention : settings.Dominance;
            float meleeThreshold = previous.Classification == Style.Melee ? settings.Retention : settings.Dominance;
            if (SmoothedRangedShare >= rangedThreshold) Classification = Style.Ranged;
            else if (1f - SmoothedRangedShare >= meleeThreshold) Classification = Style.Melee;
            else Classification = Style.Balanced;
        }
    }
}
