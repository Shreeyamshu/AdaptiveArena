namespace AdaptiveArena.Data
{
    /// <summary>Cumulative values at one instant. Totals allow exact wave differences.</summary>
    public readonly struct TelemetrySnapshot
    {
        public readonly int ResetVersion;
        public readonly int Shots, RangedHits, Swings, SuccessfulSwings, MeleeHits;
        public readonly float DamageTaken, Health, MaxHealth, MovingSeconds;
        public readonly float DistanceSum;
        public readonly int DistanceSamples;

        public TelemetrySnapshot(int resetVersion, int shots, int rangedHits, int swings,
            int successfulSwings, int meleeHits, float damageTaken, float health,
            float maxHealth, float movingSeconds, float distanceSum, int distanceSamples)
        {
            ResetVersion = resetVersion;
            Shots = shots;
            RangedHits = rangedHits;
            Swings = swings;
            SuccessfulSwings = successfulSwings;
            MeleeHits = meleeHits;
            DamageTaken = damageTaken;
            Health = health;
            MaxHealth = maxHealth;
            MovingSeconds = movingSeconds;
            DistanceSum = distanceSum;
            DistanceSamples = distanceSamples;
        }
    }
}
