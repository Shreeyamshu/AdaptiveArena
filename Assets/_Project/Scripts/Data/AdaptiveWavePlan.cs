namespace AdaptiveArena.Data
{
    public enum EnemyRole { Basic, Rusher, Caster }

    /// <summary>One immutable decision. The authored wave remains the budget.</summary>
    public readonly struct AdaptiveWavePlan
    {
        public readonly int Wave, Total, Rushers, Casters;
        public readonly float Interval;
        public readonly string Reason;
        public readonly PlaystyleProfile Evidence;
        public readonly int Pressure;
        public int Basics => Total - Rushers - Casters;

        public AdaptiveWavePlan(int wave, WaveDefinition baseline, PlaystyleProfile evidence,
            int rushers, int casters, float interval, int pressure, string reason)
        {
            Wave = wave;
            Total = baseline.EnemyCount;
            Evidence = evidence;
            Rushers = rushers;
            Casters = casters;
            Interval = interval;
            Pressure = pressure;
            Reason = reason;
        }

        // Spread specialists across spawn slots, alternating roles when both are present.
        public EnemyRole RoleAt(int slot)
        {
            int special = Rushers + Casters;
            if (special == 0) return EnemyRole.Basic;
            int index = slot * special / Total;
            if ((slot + 1) * special / Total == index) return EnemyRole.Basic;
            if (index < 2 * System.Math.Min(Rushers, Casters))
                return index % 2 == 0 ? EnemyRole.Rusher : EnemyRole.Caster;
            return Rushers > Casters ? EnemyRole.Rusher : EnemyRole.Caster;
        }
    }
}
