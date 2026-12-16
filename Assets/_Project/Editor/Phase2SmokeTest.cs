using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Managers;
using AdaptiveArena.Player;
using AdaptiveArena.UI;

namespace AdaptiveArena.EditorTools
{
    /// <summary>
    /// Automated Play Mode test for the Phase 2 wave loop. It drives a real run
    /// with short test configurations (3 waves, then 4/5 wave configuration
    /// checks), verifies spawning, wave completion, intermission, restart and
    /// player death, then exits with a pass/fail code for CI.
    /// </summary>
    [InitializeOnLoad]
    public static class Phase2SmokeTest
    {
        private const string ActiveKey = "AA_P2_SMOKE_ACTIVE";
        private const string PhaseKey = "AA_P2_SMOKE_PHASE";
        private const string PhaseStartKey = "AA_P2_SMOKE_PHASE_START";
        private const string SawIntermissionKey = "AA_P2_SMOKE_SAW_INTERMISSION";
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
        private const float PhaseTimeout = 30f;

        private static readonly List<string> Errors = new List<string>();
        private static readonly StringBuilder Report = new StringBuilder();
        private static bool _ok = true;
        private static bool _logHooked;

        static Phase2SmokeTest()
        {
            EditorApplication.update += Tick;
            HookLog();
        }

        [MenuItem("Adaptive Arena/Run Phase 2 Smoke Test", priority = 41)]
        public static void RunMenu()
        {
            Start();
        }

        public static void RunBatch()
        {
            Start();
        }

        private static void Start()
        {
            Errors.Clear();
            Report.Clear();
            _ok = true;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PhaseKey, 0);
            SessionState.SetFloat(PhaseStartKey, 0f);
            SessionState.SetBool(SawIntermissionKey, false);
            HookLog();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void HookLog()
        {
            if (_logHooked) return;
            _logHooked = true;
            Application.logMessageReceived += OnLog;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (type != LogType.Exception && type != LogType.Error) return;
            if (condition.Contains("Native extension")) return;
            Errors.Add(type + ": " + condition);
        }

        private static void Check(bool condition, string message)
        {
            Report.AppendLine((condition ? "[PASS] " : "[FAIL] ") + message);
            if (!condition) _ok = false;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (!EditorApplication.isPlaying) return;

            WaveManager manager = Object.FindObjectOfType<WaveManager>();
            if (manager == null) return;

            int phase = SessionState.GetInt(PhaseKey, 0);
            float start = SessionState.GetFloat(PhaseStartKey, 0f);
            float now = Time.realtimeSinceStartup;

            if (start <= 0f)
            {
                SessionState.SetFloat(PhaseStartKey, now);
                return;
            }

            if (now - start > PhaseTimeout)
            {
                Check(false, "Phase " + phase + " timed out after " + PhaseTimeout + "s (state "
                    + manager.State + ")");
                Finish();
                return;
            }

            if (manager.State == WaveManager.RunState.Intermission)
            {
                SessionState.SetBool(SawIntermissionKey, true);
            }

            switch (phase)
            {
                case 0:
                    PhaseConfigureThreeWaveRun(manager);
                    Advance(1);
                    break;

                case 1:
                    if (manager.State != WaveManager.RunState.WaveInProgress) break;
                    if (FindAliveEnemies() < 1) break;
                    Check(manager.TotalWaves == 3, "Three-wave test configuration loaded");
                    Check(manager.CurrentWaveNumber == 1, "Run started at Wave 1");
                    Check(manager.EnemiesAlive <= 1, "Active enemies respect the max-active cap");
                    Check(FindAliveEnemies() >= 1, "Wave 1 spawned an enemy");
                    Check(HudExists(), "HUD is present during the run");

                    PlayerAnimationAdapter adapter = Object.FindObjectOfType<PlayerAnimationAdapter>();
                    Check(adapter != null, "PlayerAnimationAdapter is active");
                    PlayerHealth playerActor = Object.FindObjectOfType<PlayerHealth>();
                    Animator animator = playerActor != null
                        ? playerActor.GetComponentInChildren<Animator>(true)
                        : null;
                    Check(animator != null && animator.runtimeAnimatorController != null,
                        "Player Animator is driven by a controller");
                    EnemyAnimationAdapter enemyAdapter = Object.FindObjectOfType<EnemyAnimationAdapter>();
                    Check(enemyAdapter != null, "EnemyAnimationAdapter is active on spawned enemies");

                    WeaponSwitcher switcher = Object.FindObjectOfType<WeaponSwitcher>();
                    Check(switcher != null, "WeaponSwitcher present in play mode");
                    if (switcher != null)
                    {
                        switcher.Select(0, true);
                        Check(switcher.CurrentWeaponName == "Gun", "Gun equips via Select(0)");
                        switcher.Select(1);
                        Check(switcher.CurrentWeaponName == "Sword", "Sword equips via Select(1)");
                        switcher.Select(0, true);
                    }

                    Advance(2);
                    break;

                case 2:
                    KillAllEnemies();
                    if (manager.State != WaveManager.RunState.RunComplete) break;

                    Check(SessionState.GetBool(SawIntermissionKey, false),
                        "Intermission occurred between waves");
                    Check(manager.LastRunSummary.WavesCompleted == 3,
                        "Run summary reports 3 completed waves");
                    Check(manager.LastRunSummary.EnemiesDefeated == 3,
                        "Run summary reports 3 defeated enemies");
                    Check(FindAliveEnemies() == 0, "No enemies remain after RunComplete");
                    manager.RestartRun();
                    Advance(3);
                    break;

                case 3:
                    if (manager.State != WaveManager.RunState.WaveInProgress) break;

                    PlayerHealth health = Object.FindObjectOfType<PlayerHealth>();
                    PlayerMotor motor = Object.FindObjectOfType<PlayerMotor>();
                    PlayerTelemetry telemetry = Object.FindObjectOfType<PlayerTelemetry>();

                    Check(manager.CurrentWaveNumber == 1, "Restart returns to Wave 1");
                    Check(health != null && Mathf.Approximately(health.CurrentHealth, health.MaxHealth),
                        "Restart restores full health");
                    Check(motor != null && Vector3.Distance(motor.transform.position,
                        new Vector3(0f, 0f, -26f)) < 1.5f, "Restart returns the player to the spawn point");
                    Check(telemetry != null && telemetry.RangedShots == 0 && telemetry.DamageTaken == 0f,
                        "Restart resets telemetry");

                    manager.StopRun();
                    manager.ApplyWaveDefinitions(BuildConfig(4));
                    Check(manager.TotalWaves == 4, "Four-wave configuration applied");
                    manager.StartRun();
                    Advance(4);
                    break;

                case 4:
                    if (manager.State != WaveManager.RunState.WaveInProgress) break;
                    Check(manager.TotalWaves == 4, "Four-wave run reports four waves");

                    manager.StopRun();
                    manager.ApplyWaveDefinitions(BuildConfig(5));
                    Check(manager.TotalWaves == 5, "Five-wave configuration applied");
                    manager.StartRun();
                    Advance(5);
                    break;

                case 5:
                    if (manager.State != WaveManager.RunState.WaveInProgress) break;
                    Check(manager.TotalWaves == 5, "Five-wave run reports five waves");

                    manager.StopRun();
                    manager.ApplyWaveDefinitions(BuildConfig(3));
                    manager.StartRun();
                    Advance(6);
                    break;

                case 6:
                    if (manager.State != WaveManager.RunState.WaveInProgress) break;
                    if (FindAliveEnemies() < 1) break;
                    Check(FindAliveEnemies() >= 1, "Player-death test wave spawned an enemy");

                    PlayerHealth playerHealth = Object.FindObjectOfType<PlayerHealth>();
                    Check(playerHealth != null, "PlayerHealth available for the death test");
                    if (playerHealth != null)
                    {
                        playerHealth.TakeDamage(9999f, playerHealth.transform.position, Vector3.up, null);
                    }
                    Advance(7);
                    break;

                case 7:
                    if (manager.State != WaveManager.RunState.PlayerDead) break;

                    Check(manager.State == WaveManager.RunState.PlayerDead, "Player death stops the run");
                    Check(FindAliveEnemies() == 0, "Player death clears active enemies");
                    Check(manager.CanRestart, "Restart is available after death");

                    manager.RestartRun();
                    Advance(8);
                    break;

                case 8:
                    if (manager.State != WaveManager.RunState.WaveInProgress) break;

                    PlayerHealth revived = Object.FindObjectOfType<PlayerHealth>();
                    Check(revived != null && revived.IsAlive, "Restart after death revives the player");
                    Check(manager.CurrentWaveNumber == 1, "Restart after death begins at Wave 1");
                    Check(manager.EnemiesRemaining > 0, "Restart after death begins spawning again");

                    Finish();
                    break;
            }
        }

        private static void PhaseConfigureThreeWaveRun(WaveManager manager)
        {
            manager.StopRun();
            bool applied = manager.ApplyWaveDefinitions(BuildConfig(3));
            Check(applied, "Three-wave configuration accepted");
            Check(manager.ValidateConfiguration(out string error), "Three-wave configuration valid: " + error);
            manager.StartRun();
        }

        private static WaveDefinition[] BuildConfig(int waveCount)
        {
            WaveDefinition[] definitions = new WaveDefinition[waveCount];
            for (int i = 0; i < waveCount; i++)
            {
                definitions[i] = new WaveDefinition(1, 0.05f, 1, 0.15f);
            }
            return definitions;
        }

        private static void KillAllEnemies()
        {
            EnemyHealth[] enemies = Object.FindObjectsOfType<EnemyHealth>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] == null || !enemies[i].IsAlive) continue;
                enemies[i].TakeDamage(10000f, enemies[i].transform.position, Vector3.up, null);
            }
        }

        private static int FindAliveEnemies()
        {
            EnemyHealth[] enemies = Object.FindObjectsOfType<EnemyHealth>();
            int alive = 0;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null && enemies[i].IsAlive) alive++;
            }
            return alive;
        }

        private static bool HudExists()
        {
            HUDController hud = Object.FindObjectOfType<HUDController>();
            return hud != null && Object.FindObjectOfType<Canvas>() != null;
        }

        private static void Advance(int nextPhase)
        {
            SessionState.SetInt(PhaseKey, nextPhase);
            SessionState.SetFloat(PhaseStartKey, Time.realtimeSinceStartup);
        }

        private static void Finish()
        {
            Check(Errors.Count == 0, "No runtime exceptions/errors (" + Errors.Count + ")");
            for (int i = 0; i < Errors.Count; i++)
            {
                Report.AppendLine("    " + Errors[i]);
            }

            Report.AppendLine(_ok ? "PHASE2_SMOKE_PASS" : "PHASE2_SMOKE_FAIL");
            Debug.Log("===== PHASE 2 SMOKE TEST =====\n" + Report);

            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(_ok ? 0 : 1);
        }
    }
}
