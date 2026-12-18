using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>Independent style and pressure rules evaluated only at wave boundaries.</summary>
    public sealed class AdaptiveStrategy : ScriptableObject
    {
        [SerializeField] private bool adaptive = true;
        [SerializeField, Range(.1f,.5f)] private float specialistShare = .4f;
        [SerializeField, Range(1,6)] private int specialistLimit = 4;
        [SerializeField, Range(0,.15f)] private float intervalChange = .1f;
        [SerializeField, Min(.05f)] private float minimumInterval = .7f;
        [SerializeField, Range(.1f,.5f)] private float lowHealth = .35f;
        [SerializeField, Range(.1f,.6f)] private float heavyDamage = .25f;
        [SerializeField, Range(.6f,1)] private float highHealth = .8f;

        public bool Adaptive => adaptive;
        public bool IsValid => specialistShare > 0 && specialistShare <= .5f && specialistLimit > 0 &&
            intervalChange >= 0 && intervalChange <= .15f && minimumInterval >= .05f &&
            minimumInterval < float.PositiveInfinity && lowHealth > 0 && highHealth > lowHealth &&
            highHealth <= 1 && heavyDamage > 0 && heavyDamage <= 1;

        public AdaptiveWavePlan Select(int number, WaveDefinition baseline, PlaystyleProfile profile,
            AdaptiveWavePlan previous, bool enabled)
        {
            bool fresh = number > 1 && profile.Wave == number - 1 &&
                profile.Classification != PlaystyleProfile.Style.InsufficientData;
            if (!enabled || !fresh || !IsValid)
                return new AdaptiveWavePlan(number, baseline, profile, 0, 0, baseline.SpawnInterval, 0,
                    !enabled ? "Standard mode" : number == 1 ? "Opening wave" : "No usable profile");

            bool struggling = profile.HealthFraction <= lowHealth ||
                profile.DamageTaken >= heavyDamage * profile.MaxHealth;
            bool strong = profile.HealthFraction >= highHealth && profile.DamageTaken == 0;
            // Ease immediately when needed. Recover from relief through normal pace.
            int pressure = struggling ? -1 : strong && previous.Pressure >= 0 ? 1 : 0;
            float interval = baseline.SpawnInterval;
            if (pressure < 0) interval *= 1 + intervalChange;
            if (pressure > 0) interval = Mathf.Min(interval, Mathf.Max(minimumInterval, interval * (1 - intervalChange)));

            int budget = Mathf.Min(specialistLimit, Mathf.FloorToInt(baseline.EnemyCount * specialistShare));
            if (pressure < 0) budget /= 2;
            int rushers;
            string reason;
            switch (profile.Classification)
            {
                case PlaystyleProfile.Style.Ranged:
                    rushers = budget;
                    reason = "Ranged / rush";
                    break;
                case PlaystyleProfile.Style.Melee:
                    rushers = 0;
                    reason = "Melee / keep distance";
                    break;
                default:
                    rushers = (budget + 1) / 2;
                    reason = "Balanced / mix";
                    break;
            }
            reason += pressure < 0 ? " / relief" : pressure > 0 ? " / strong" : " / steady";
            return new AdaptiveWavePlan(number, baseline, profile, rushers, budget - rushers, interval, pressure, reason);
        }
    }
}
