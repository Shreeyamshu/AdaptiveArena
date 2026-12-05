using UnityEngine;
using AdaptiveArena.Data;

namespace AdaptiveArena.Managers
{
    /// <summary>
    /// Minimal Phase 1 game manager. Its only job right now is to provide a
    /// convenient way to reset the telemetry statistics (R key) so the
    /// recording behaviour can be tested. Round/boss/wave logic is intentionally
    /// NOT implemented in this phase.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerTelemetry telemetry;

        [Header("Debug")]
        [SerializeField] private bool resetStatsWithKey = true;
        [SerializeField] private KeyCode resetStatsKey = KeyCode.R;

        private void Update()
        {
            if (resetStatsWithKey && telemetry != null && Input.GetKeyDown(resetStatsKey))
            {
                telemetry.ResetStats();
                Debug.Log("[GameManager] Player telemetry reset.");
            }
        }

        /// <summary>Resets round statistics. Hook for a future round manager.</summary>
        public void ResetRoundStats()
        {
            if (telemetry != null) telemetry.ResetStats();
        }
    }
}
