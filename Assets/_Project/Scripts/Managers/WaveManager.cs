using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Player;

namespace AdaptiveArena.Managers
{
    /// <summary>
    /// Phase 2 run controller. Owns the wave state machine, enemy counters,
    /// intermission countdown, player-death flow and restart. It does not spawn
    /// enemies directly and does not render UI; those responsibilities belong
    /// to <see cref="EnemySpawner"/> and the HUD.
    /// </summary>
    public class WaveManager : MonoBehaviour
    {
        public enum RunState
        {
            Idle,
            StartingRun,
            WaveStarting,
            WaveInProgress,
            WaveCompleted,
            Intermission,
            RunComplete,
            PlayerDead
        }

        [Serializable]
        public struct RunSummary
        {
            public int WavesCompleted;
            public int EnemiesDefeated;
            public float RunDuration;
            public float DamageTaken;
            public int RangedShots;
            public int RangedHits;
            public int MeleeAttacks;
            public int MeleeHits;
            public float RangedAccuracy;
            public float MeleeAccuracy;

            public RunSummary(
                int wavesCompleted,
                int enemiesDefeated,
                float runDuration,
                float damageTaken,
                int rangedShots,
                int rangedHits,
                int meleeAttacks,
                int meleeHits,
                float rangedAccuracy,
                float meleeAccuracy)
            {
                WavesCompleted = wavesCompleted;
                EnemiesDefeated = enemiesDefeated;
                RunDuration = runDuration;
                DamageTaken = damageTaken;
                RangedShots = rangedShots;
                RangedHits = rangedHits;
                MeleeAttacks = meleeAttacks;
                MeleeHits = meleeHits;
                RangedAccuracy = rangedAccuracy;
                MeleeAccuracy = meleeAccuracy;
            }
        }

        [Header("Wave Configuration (3-5 waves)")]
        [SerializeField] private WaveDefinition[] waves;

        [Header("Scene References")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private PlayerTelemetry telemetry;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private ThirdPersonCamera cameraController;
        [SerializeField] private Transform playerSpawnPoint;

        [Header("Run Flow")]
        [SerializeField] private bool autoStart = true;
        [SerializeField] private float startDelay = 1.5f;

        [SerializeField] private AdaptiveStrategy strategy;
        [SerializeField] private PlaystyleProfiler profiler;
        private readonly List<AdaptiveWavePlan> decisions = new List<AdaptiveWavePlan>(5);
        public IReadOnlyList<AdaptiveWavePlan> Decisions => decisions;
        public bool AdaptiveMode { get; private set; }
        private ResearchPair pair;
        private bool? pendingOrder;
        private float confirmUntil;
        public bool Comparing => pair != null;
        public string ResearchFolder => pair?.DirectoryPath;
        public string ResearchDisplay => pendingOrder.HasValue && Time.unscaledTime < confirmUntil
            ? "Press " + (pendingOrder.Value ? "F6" : "F5") + " again to restart for research\n" +
              (pendingOrder.Value ? "Adaptive then Standard" : "Standard then Adaptive") + "   •   Local CSV recording"
            : pair?.Display ?? "";

        public void RequestComparison(bool adaptiveFirst)
        {
            if (Comparing || !strategy || !strategy.IsValid || !profiler || !profiler.isActiveAndEnabled ||
                !telemetry || !ValidateConfiguration(out _)) return;
            if (pendingOrder != adaptiveFirst || Time.unscaledTime >= confirmUntil)
            {
                pendingOrder = adaptiveFirst;
                confirmUntil = Time.unscaledTime + 4;
                return;
            }
            StopRun();
            string root = Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath;
            pair = new ResearchPair(telemetry, adaptiveFirst,
                System.IO.Path.Combine(root, Application.isBatchMode ? "ResearchTests" : "Research"));
            StartRun();
        }
        public AdaptiveWavePlan CurrentPlan => decisions.Count == 0 ? default : decisions[decisions.Count - 1];
        public AdaptiveWavePlan UpcomingPlan { get; private set; }

        private AdaptiveWavePlan PlanFor(int index)
        {
            var profile = profiler ? profiler.Current : default;
            if (strategy) return strategy.Select(index + 1, waves[index], profile, CurrentPlan, AdaptiveMode);
            return new AdaptiveWavePlan(index + 1, waves[index], profile, 0, 0,
                waves[index].SpawnInterval, 0, "Standard mode");
        }

        private int _currentWaveIndex;
        private int _spawnedThisWave;
        private int _defeatedThisWave;
        private int _totalDefeated;
        private float _intermissionEndTime;
        private float _runStartTime;
        private bool _completionHandled;
        private Coroutine _runRoutine;

        public event Action RunStarted;
        public event Action<int, int> WaveStarted;
        public event Action<int> WaveCompleted;
        public event Action<float> IntermissionStarted;
        public event Action<RunSummary> RunCompleted;
        public event Action PlayerDied;
        public event Action<RunState> StateChanged;
        public event Action<string, float> Announcement;

        public RunState State { get; private set; } = RunState.Idle;
        public int TotalWaves => waves != null ? waves.Length : 0;
        public int CurrentWaveNumber => HasCurrentWave ? _currentWaveIndex + 1 : 0;
        public int EnemiesSpawned => _spawnedThisWave;
        public int EnemiesDefeated => _defeatedThisWave;
        public int EnemiesAlive => spawner != null ? spawner.ActiveCount : 0;
        public int EnemiesRemaining => HasCurrentWave
            ? Mathf.Max(0, waves[_currentWaveIndex].EnemyCount - _defeatedThisWave)
            : 0;
        public int EnemiesPending => HasCurrentWave
            ? Mathf.Max(0, waves[_currentWaveIndex].EnemyCount - _spawnedThisWave)
            : 0;
        public float IntermissionRemaining => State == RunState.Intermission
            ? Mathf.Max(0f, _intermissionEndTime - Time.time)
            : 0f;
        public bool CanRestart => State == RunState.PlayerDead || State == RunState.RunComplete;
        public RunSummary LastRunSummary { get; private set; }
        public WaveDefinition CurrentWave => HasCurrentWave ? waves[_currentWaveIndex] : null;

        private bool HasCurrentWave =>
            waves != null && _currentWaveIndex >= 0 && _currentWaveIndex < waves.Length;

        private void OnValidate()
        {
            // Initialise defaults only when nothing is configured. Existing
            // Inspector values are never overwritten here.
            if (waves == null || waves.Length == 0)
            {
                waves = WaveDefinition.CreateDefaultProgression();
            }
        }

        private void OnEnable()
        {
            if (spawner != null)
            {
                spawner.OnEnemySpawned += HandleEnemySpawned;
                spawner.OnEnemyDefeated += HandleEnemyDefeated;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            if (spawner != null)
            {
                spawner.OnEnemySpawned -= HandleEnemySpawned;
                spawner.OnEnemyDefeated -= HandleEnemyDefeated;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        private void Start()
        {
            if (autoStart)
            {
                StartRun();
            }
        }

        private void Update()
        {
            if (State == RunState.Intermission && Time.time >= _intermissionEndTime)
            {
                StartNextWave();
            }
        }

        /// <summary>Starts a fresh run from Wave 1.</summary>
        public void StartRun()
        {
            if (State != RunState.Idle) return;

            if (!ValidateConfiguration(out string error))
            {
                Debug.LogError("[WaveManager] Cannot start run: " + error);
                return;
            }

            StopAllCoroutines();
            if (spawner != null) spawner.StopSpawning(true);

            ResetRunCounters();
            ResetPlayerForRun();
            SetState(RunState.StartingRun);

            _runStartTime = Time.time;
            RunStarted?.Invoke();
            _runRoutine = StartCoroutine(BeginRunRoutine());
        }

        /// <summary>Restarts after player death or run completion.</summary>
        public void RestartRun()
        {
            if (!CanRestart) return;

            StopAllCoroutines();
            if (spawner != null) spawner.StopSpawning(true);

            ResetRunCounters();
            ResetPlayerForRun();
            SetState(RunState.StartingRun);

            _runStartTime = Time.time;
            RunStarted?.Invoke();
            _runRoutine = StartCoroutine(BeginRunRoutine());
        }

        /// <summary>Stops the run and clears active enemies without restarting.</summary>
        public void StopRun()
        {
            pair = null;
            pendingOrder = null;
            StopAllCoroutines();
            _runRoutine = null;

            if (spawner != null)
            {
                spawner.StopSpawning(true);
            }

            decisions.Clear();
            UpcomingPlan = default;
            SetState(RunState.Idle);
        }

        private IEnumerator BeginRunRoutine()
        {
            if (startDelay > 0f)
            {
                yield return new WaitForSeconds(startDelay);
            }
            else
            {
                yield return null;
            }

            _runRoutine = null;
            StartWave(0);
        }

        private void StartWave(int index)
        {
            if (waves == null || index < 0 || index >= waves.Length)
            {
                Debug.LogError("[WaveManager] StartWave called with an invalid wave index.");
                return;
            }

            _currentWaveIndex = index;
            _spawnedThisWave = 0;
            _defeatedThisWave = 0;
            _completionHandled = false;

            WaveDefinition wave = waves[index];
            string error = "wave definition is missing.";
            if (wave == null || !wave.Validate(out error))
            {
                Debug.LogError("[WaveManager] Invalid wave " + (index + 1) + ": " + error);
                StopRun();
                return;
            }

            SetState(RunState.WaveStarting);
            Announcement?.Invoke("WAVE " + (index + 1), 1.5f);

            // Recheck evidence after intermission in case the player reset the counters.
            var plan = PlanFor(index);
            UpcomingPlan = default;
            if (spawner == null || !spawner.BeginWave(plan.Total, plan.Interval, wave.MaxActiveEnemies, plan))
            {
                Debug.LogError("[WaveManager] EnemySpawner could not begin wave " + (index + 1) + ".");
                StopRun();
                return;
            }

            decisions.Add(plan);
            pair?.BeginWave();
            SetState(RunState.WaveInProgress);
            WaveStarted?.Invoke(index + 1, TotalWaves);
        }

        private void HandleEnemySpawned()
        {
            if (State != RunState.WaveInProgress) return;
            _spawnedThisWave++;
        }

        private void HandleEnemyDefeated()
        {
            if (State != RunState.WaveInProgress) return;

            _defeatedThisWave++;
            _totalDefeated++;
            CheckWaveCompletion();
        }

        private void CheckWaveCompletion()
        {
            if (_completionHandled) return;
            if (!HasCurrentWave) return;

            WaveDefinition wave = waves[_currentWaveIndex];
            if (wave == null) return;

            // A wave only completes after every configured enemy has spawned
            // and every spawned enemy has died.
            if (_spawnedThisWave < wave.EnemyCount) return;
            if (spawner != null && spawner.ActiveCount > 0) return;

            _completionHandled = true;
            CompleteWave();
        }

        private void CompleteWave()
        {
            if (spawner != null) spawner.StopSpawning(false);

            SetState(RunState.WaveCompleted);
            WaveCompleted?.Invoke(_currentWaveIndex + 1);
            pair?.EndWave(CurrentPlan, CurrentWave, _spawnedThisWave, _defeatedThisWave, profiler.Current, false);

            bool isFinalWave = _currentWaveIndex >= TotalWaves - 1;
            if (isFinalWave)
            {
                CompleteRun();
                return;
            }

            WaveDefinition wave = waves[_currentWaveIndex];
            UpcomingPlan = PlanFor(_currentWaveIndex + 1);
            float duration = wave != null ? wave.IntermissionDuration : 0f;
            if (duration <= 0f)
            {
                StartWave(_currentWaveIndex + 1);
                return;
            }

            Announcement?.Invoke("WAVE CLEARED", 1.5f);
            _intermissionEndTime = Time.time + duration;
            SetState(RunState.Intermission);
            IntermissionStarted?.Invoke(duration);
        }

        private void StartNextWave()
        {
            if (State != RunState.Intermission) return;

            int next = _currentWaveIndex + 1;
            if (next >= TotalWaves)
            {
                CompleteRun();
                return;
            }

            StartWave(next);
        }

        private void CompleteRun()
        {
            if (spawner != null) spawner.StopSpawning(true);

            LastRunSummary = BuildRunSummary();
            pair?.Finish(false, TotalWaves, _totalDefeated, LastRunSummary.RunDuration);
            SetState(RunState.RunComplete);

            if (playerMotor != null) playerMotor.SetInputEnabled(false);
            if (weaponSwitcher != null) weaponSwitcher.SetInputEnabled(false);
            if (cameraController != null) cameraController.SetCursorLocked(false);

            Announcement?.Invoke("RUN COMPLETE", 3f);
            RunCompleted?.Invoke(LastRunSummary);
        }

        private void HandlePlayerDied()
        {
            if (State == RunState.PlayerDead || State == RunState.RunComplete) return;

            StopAllCoroutines();
            _runRoutine = null;

            if (spawner != null)
            {
                spawner.StopSpawning(true);
            }

            if (State == RunState.WaveInProgress)
                pair?.EndWave(CurrentPlan, CurrentWave, _spawnedThisWave, _defeatedThisWave, default, true);
            pair?.Finish(true, State == RunState.Intermission ? decisions.Count : _currentWaveIndex,
                _totalDefeated, Time.time - _runStartTime);
            SetState(RunState.PlayerDead);

            if (cameraController != null) cameraController.SetCursorLocked(false);

            Announcement?.Invoke("YOU DIED", 3f);
            PlayerDied?.Invoke();
        }

        private void ResetRunCounters()
        {
            decisions.Clear();
            UpcomingPlan = default;
            pendingOrder = null;
            if (pair != null && pair.Finished && pair.Trial == 2) pair = null;
            _currentWaveIndex = 0;
            _spawnedThisWave = 0;
            _defeatedThisWave = 0;
            _totalDefeated = 0;
            _intermissionEndTime = 0f;
            _completionHandled = false;
        }

        private void ResetPlayerForRun()
        {
            if (playerHealth != null) playerHealth.ResetHealth();
            if (playerMotor != null && playerSpawnPoint != null)
            {
                playerMotor.TeleportTo(playerSpawnPoint.position, playerSpawnPoint.rotation);
            }
            if (playerMotor != null) playerMotor.SetInputEnabled(true);
            if (weaponSwitcher != null) weaponSwitcher.Select(0, true);
            if (telemetry != null) telemetry.ResetStats();
            pair?.BeginRun();
            AdaptiveMode = pair?.Adaptive ?? (strategy && strategy.Adaptive);
            if (cameraController != null)
            {
                cameraController.ResetView();
                cameraController.SetCursorLocked(true);
            }
        }

        private RunSummary BuildRunSummary()
        {
            float damageTaken = telemetry != null ? telemetry.DamageTaken : 0f;
            int rangedShots = telemetry != null ? telemetry.RangedShots : 0;
            int rangedHits = telemetry != null ? telemetry.RangedHits : 0;
            int meleeAttacks = telemetry != null ? telemetry.MeleeAttacks : 0;
            int meleeHits = telemetry != null ? telemetry.MeleeHits : 0;

            return new RunSummary(
                TotalWaves,
                _totalDefeated,
                Time.time - _runStartTime,
                damageTaken,
                rangedShots,
                rangedHits,
                meleeAttacks,
                meleeHits,
                telemetry != null ? telemetry.RangedAccuracy : 0f,
                telemetry != null ? telemetry.MeleeAccuracy : 0f);
        }

        public bool ValidateConfiguration(out string error)
        {
            if (waves == null || waves.Length == 0)
            {
                error = "No wave definitions are configured.";
                return false;
            }

            if (waves.Length < 3 || waves.Length > 5)
            {
                error = "Wave count must be between 3 and 5 (found " + waves.Length + ").";
                return false;
            }

            for (int i = 0; i < waves.Length; i++)
            {
                if (waves[i] == null)
                {
                    error = "Wave " + (i + 1) + " is null.";
                    return false;
                }

                if (!waves[i].Validate(out string waveError))
                {
                    error = "Wave " + (i + 1) + ": " + waveError;
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Replaces the wave configuration. Used by ArenaBuilder when
        /// initialising defaults and by tests. Rejected while a run is active.
        /// </summary>
        public bool ApplyWaveDefinitions(WaveDefinition[] definitions)
        {
            if (Comparing) return false;
            if (State == RunState.StartingRun ||
                State == RunState.WaveStarting ||
                State == RunState.WaveInProgress ||
                State == RunState.WaveCompleted ||
                State == RunState.Intermission)
            {
                return false;
            }

            waves = WaveDefinition.CloneAll(definitions);
            return true;
        }

        /// <summary>Used by ArenaBuilder to preserve Inspector edits across rebuilds.</summary>
        public WaveDefinition[] GetWaveDefinitionsCopy()
        {
            return WaveDefinition.CloneAll(waves);
        }

        /// <summary>Builder-only initialisation; does not run the configuration.</summary>
        public void SetWaveDefinitions(WaveDefinition[] definitions)
        {
            waves = WaveDefinition.CloneAll(definitions);
        }

        private void SetState(RunState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(State);
        }
    }
}
