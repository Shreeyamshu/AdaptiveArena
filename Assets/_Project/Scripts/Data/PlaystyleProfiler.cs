using AdaptiveArena.Combat;
using AdaptiveArena.Managers;
using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>Observes completed waves only. WaveManager remains the sole owner of run state.</summary>
    public sealed class PlaystyleProfiler : MonoBehaviour
    {
        [SerializeField] private WaveManager waves;
        [SerializeField] private MonoBehaviour telemetrySource;
        [SerializeField] private RangedWeapon gun;
        [SerializeField] private MeleeWeapon sword;
        [SerializeField] private PlaystyleSettings settings;

        private IPlayerTelemetryReader reader;
        private TelemetrySnapshot start;
        private float startedAt;
        private int observingWave;
        private PlaystyleProfile current;
        private PlaystyleProfile previousQualified;

        // A debug reset invalidates the displayed reading immediately, even in intermission.
        public PlaystyleProfile Current => reader != null && start.ResetVersion == reader.ResetVersion
            ? current : default;

        private void OnEnable()
        {
            reader = telemetrySource as IPlayerTelemetryReader;
            if (reader == null || !waves || !gun || !sword || !settings || !settings.IsValid)
            {
                Debug.LogError("PlaystyleProfiler needs a telemetry reader, wave manager, both weapons and valid settings.", this);
                enabled = false;
                return;
            }
            waves.StateChanged += HandleState;
            waves.WaveStarted += BeginWave;
            waves.WaveCompleted += CompleteWave;
        }

        private void OnDisable()
        {
            if (waves)
            {
                waves.StateChanged -= HandleState;
                waves.WaveStarted -= BeginWave;
                waves.WaveCompleted -= CompleteWave;
            }
            Clear();
            reader = null;
        }

        private void Clear()
        {
            observingWave = 0;
            current = default;
            previousQualified = default;
        }

        private void HandleState(WaveManager.RunState state)
        {
            if (state == WaveManager.RunState.StartingRun || state == WaveManager.RunState.Idle)
                Clear();
            if (state == WaveManager.RunState.PlayerDead) observingWave = 0;
        }

        private void BeginWave(int number, int total)
        {
            if (start.ResetVersion != reader.ResetVersion) Clear();
            start = reader.Capture();
            startedAt = Time.time;
            observingWave = number;
        }

        private void CompleteWave(int number)
        {
            if (observingWave != number) return;
            observingWave = 0;
            TelemetrySnapshot end = reader.Capture();
            if (start.ResetVersion != end.ResetVersion)
            {
                // R can clear statistics mid-wave. Never subtract across a reset.
                Clear();
                return;
            }
            current = new PlaystyleProfile(number, waves.EnemiesDefeated, Time.time - startedAt,
                start, end, gun.Cooldown, sword.Cooldown, settings, previousQualified);
            if (current.Classification != PlaystyleProfile.Style.InsufficientData)
                previousQualified = current;
        }
    }
}
