using UnityEngine;
using AdaptiveArena.Data;

namespace AdaptiveArena.Managers
{
    /// <summary>
    /// Minimal game/session manager. It keeps the Phase 1 telemetry reset
    /// shortcut and forwards contextual restart requests to
    /// <see cref="WaveManager"/>. Run and wave state lives exclusively in
    /// WaveManager; this component does not duplicate it.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerTelemetry telemetry;
        [SerializeField] private WaveManager waveManager;

        [Header("Debug")]
        [SerializeField] private bool resetStatsWithKey = true;
        [SerializeField] private KeyCode resetStatsKey = KeyCode.R;
        [SerializeField] private KeyCode restartRunKey = KeyCode.R;

        private void Update()
        {
            if (waveManager && Input.GetKeyDown(KeyCode.F5)) waveManager.RequestComparison(false);
            if (waveManager && Input.GetKeyDown(KeyCode.F6)) waveManager.RequestComparison(true);
            // Contextual R: restart on death / run complete, otherwise reset
            // the Phase 1 telemetry readout.
            if (waveManager != null && waveManager.CanRestart && Input.GetKeyDown(restartRunKey))
            {
                waveManager.RestartRun();
                return;
            }

            if (resetStatsWithKey && telemetry != null && Input.GetKeyDown(resetStatsKey) &&
                (!waveManager || !waveManager.Comparing))
            {
                telemetry.ResetStats();
                Debug.Log("[GameManager] Player telemetry reset.");
            }
        }

        /// <summary>Resets round statistics.</summary>
        public void ResetRoundStats()
        {
            if (telemetry != null) telemetry.ResetStats();
        }
    }
}
