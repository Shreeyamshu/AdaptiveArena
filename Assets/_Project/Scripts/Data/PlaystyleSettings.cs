using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>Tuning asset retained when the generated arena is rebuilt.</summary>
    public sealed class PlaystyleSettings : ScriptableObject
    {
        [SerializeField, Min(1)] private int minimumAttacks = 6;
        [Tooltip("Share required for either weapon to become dominant.")]
        [SerializeField, Range(.55f, 1f)] private float dominance = .7f;
        [Tooltip("How far below the entry threshold a dominant style can persist.")]
        [SerializeField, Range(0f, .2f)] private float hysteresis = .1f;
        [Tooltip("Weight given to each new qualifying wave after the first.")]
        [SerializeField, Range(.05f, 1f)] private float newWaveWeight = .4f;

        public int MinimumAttacks => minimumAttacks;
        public float Dominance => dominance;
        public float Retention => dominance - hysteresis;
        public float NewWaveWeight => newWaveWeight;

        public bool IsValid => minimumAttacks >= 1 && dominance > .5f && dominance <= 1f
            && hysteresis >= 0 && Retention > .5f && newWaveWeight > 0 && newWaveWeight <= 1;

        private void OnValidate()
        {
            minimumAttacks = Mathf.Max(1, minimumAttacks);
            dominance = Mathf.Clamp(dominance, .55f, 1f);
            hysteresis = Mathf.Clamp(hysteresis, 0f, dominance - .51f);
            newWaveWeight = Mathf.Clamp(newWaveWeight, .05f, 1f);
        }
    }
}
