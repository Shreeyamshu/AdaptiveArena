using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Player;

namespace AdaptiveArena.EditorTools
{
    /// <summary>
    /// Optional automated Play Mode smoke test. Enters play mode, waits a few
    /// seconds for runtime systems to initialise, then verifies spawning,
    /// NavMesh agents, telemetry and weapon switching. Intended for CI/batch
    /// use; it is inert unless explicitly started.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeSmokeTest
    {
        private const string ActiveKey = "AA_SMOKE_ACTIVE";
        private const string StartKey = "AA_SMOKE_START";
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";

        private static readonly List<string> Errors = new List<string>();

        static PlayModeSmokeTest()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("Adaptive Arena/Run Play Mode Smoke Test", priority = 40)]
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
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(StartKey, 0f);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (type != LogType.Exception && type != LogType.Error) return;
            if (condition.Contains("Native extension")) return;
            Errors.Add(type + ": " + condition);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (!EditorApplication.isPlaying) return;

            float start = SessionState.GetFloat(StartKey, 0f);
            if (start <= 0f)
            {
                SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
                return;
            }

            if (EditorApplication.timeSinceStartup - start < 3.0) return;

            SessionState.SetBool(ActiveKey, false);

            bool ok = RunAssertions(out string report);
            Debug.Log(report);
            Debug.Log(ok ? "SMOKE_PASS" : "SMOKE_FAIL");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool RunAssertions(out string report)
        {
            StringBuilder sb = new StringBuilder();
            bool ok = true;

            void Check(bool condition, string message)
            {
                sb.AppendLine((condition ? "[PASS] " : "[FAIL] ") + message);
                if (!condition) ok = false;
            }

            BasicEnemy[] enemies = Object.FindObjectsOfType<BasicEnemy>();
            Check(enemies.Length == 2, "Two prototype enemies spawned (found " + enemies.Length + ")");

            foreach (BasicEnemy enemy in enemies)
            {
                Check(enemy.Agent != null && enemy.Agent.isOnNavMesh,
                    "Enemy '" + enemy.name + "' is on the NavMesh");
                Check(enemy.CurrentStateName != "None",
                    "Enemy '" + enemy.name + "' FSM initialised (" + enemy.CurrentStateName + ")");
            }

            GameObject player = GameObject.Find("Player");
            Check(player != null, "Player present in play mode");

            PlayerTelemetry telemetry = player != null ? player.GetComponent<PlayerTelemetry>() : null;
            WeaponSwitcher switcher = player != null ? player.GetComponent<WeaponSwitcher>() : null;
            RangedWeapon gun = player != null ? player.GetComponentInChildren<RangedWeapon>(true) : null;
            MeleeWeapon sword = player != null ? player.GetComponentInChildren<MeleeWeapon>(true) : null;

            Check(telemetry != null, "PlayerTelemetry present");
            Check(gun != null, "Gun weapon present");
            Check(sword != null, "Sword weapon present");

            ThirdPersonCamera cameraMode = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
            Check(cameraMode != null, "Camera mode controller present");
            if (cameraMode != null)
            {
                bool wasFirstPerson = cameraMode.IsFirstPerson;
                cameraMode.ToggleMode();
                Check(cameraMode.IsFirstPerson != wasFirstPerson, "Camera toggles to the other view");
                cameraMode.ToggleMode();
                Check(cameraMode.IsFirstPerson == wasFirstPerson, "Camera toggles back");
            }

            if (switcher != null)
            {
                switcher.Select(0, true);
                Check(switcher.CurrentWeaponName == "Gun", "Gun equipped via Select(0)");

                if (gun != null && telemetry != null)
                {
                    int before = telemetry.RangedShots;
                    gun.TryUse(telemetry);
                    Check(telemetry.RangedShots == before + 1, "Gun records a ranged shot");
                }

                switcher.Select(1);
                Check(switcher.CurrentWeaponName == "Sword", "Sword equipped via Select(1)");

                if (sword != null && telemetry != null)
                {
                    int before = telemetry.MeleeAttacks;
                    sword.TryUse(telemetry);
                    Check(telemetry.MeleeAttacks == before + 1, "Sword records a melee attack");
                }

                int beforeCycle = switcher.CurrentIndex;
                switcher.CycleWeapon(1);
                Check(switcher.CurrentIndex != beforeCycle, "CycleWeapon changes the equipped weapon");
                switcher.Select(0, true);
            }

            if (enemies.Length > 0)
            {
                EnemyHealth health = enemies[0].GetComponent<EnemyHealth>();
                if (health != null)
                {
                    float before = health.CurrentHealth;
                    health.TakeDamage(10f, health.transform.position, Vector3.up, null);
                    Check(health.CurrentHealth < before, "Enemy health decreases when damaged");
                }
            }

            Check(Errors.Count == 0, "No runtime exceptions/errors (" + Errors.Count + ")");
            foreach (string error in Errors)
            {
                sb.AppendLine("    " + error);
            }

            report = "===== PLAY MODE SMOKE TEST =====\n" + sb + (ok ? "RESULT: PASS" : "RESULT: FAIL");
            return ok;
        }
    }
}
