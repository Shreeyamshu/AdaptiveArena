using System;
using System.Collections;
using System.IO;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Managers;
using AdaptiveArena.Player;
using AdaptiveArena.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Style = AdaptiveArena.Data.PlaystyleProfile.Style;

namespace AdaptiveArena.EditorTools
{
    /// <summary>Isolated Play Mode run. Uses the real weapons, damage, spawning and wave events.</summary>
    [InitializeOnLoad]
    public static class Phase3SmokeTest
    {
        private const string Key = "AdaptiveArena.Phase3Smoke";
        private static IEnumerator test;
        private static string runtimeError;
        private static double deadline;

        static Phase3SmokeTest()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += RecordError;
        }

        public static void RunBatch()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Arena.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        private static void RecordError(string message, string trace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (SessionState.GetBool(Key, false)) runtimeError = message + "\n" + trace;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            try
            {
                if (runtimeError != null) throw new InvalidOperationException(runtimeError);
                if (Time.timeSinceLevelLoad < .25f) return;
                if (test == null)
                {
                    deadline = EditorApplication.timeSinceStartup + 150;
                    test = Run();
                }
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Profile run timed out.");
                if (test.MoveNext()) return;
                SessionState.EraseBool(Key);
                Debug.Log("PHASE3_SMOKE_PASS");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                SessionState.EraseBool(Key);
                Debug.LogError("PHASE3_SMOKE_FAIL " + error);
                EditorApplication.Exit(1);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Debug.Log("[PASS] " + message);
        }

        private static IEnumerator Run()
        {
            var waves = Object.FindObjectOfType<WaveManager>();
            var profiler = Object.FindObjectOfType<PlaystyleProfiler>();
            var telemetry = Object.FindObjectOfType<PlayerTelemetry>();
            var weapons = telemetry.GetComponent<WeaponSwitcher>();
            var health = telemetry.GetComponent<PlayerHealth>();
            var reader = (IPlayerTelemetryReader)telemetry;
            var hud = Object.FindObjectOfType<HUDController>();
            var debugText = hud.transform.Find("Telemetry Panel/Telemetry Text").GetComponent<Text>();
            Check(!debugText.gameObject.activeInHierarchy, "Profile hidden at startup");
            hud.SetTelemetryVisible(true);
            waves.StopRun();
            // Exercise documented defaults independently of Inspector tuning, in memory only.
            var observer = new SerializedObject(profiler);
            observer.FindProperty("settings").objectReferenceValue = ScriptableObject.CreateInstance<PlaystyleSettings>();
            observer.ApplyModifiedPropertiesWithoutUndo();
            var testStrategy = ScriptableObject.CreateInstance<AdaptiveStrategy>();
            var setup = new SerializedObject(waves);
            setup.FindProperty("strategy").objectReferenceValue = testStrategy;
            setup.ApplyModifiedPropertiesWithoutUndo();
            var counts = new[] { 2, 3, 3, 3, 1 };
            var fixture = new WaveDefinition[counts.Length];
            for (int i = 0; i < counts.Length; i++)
                fixture[i] = new WaveDefinition(counts[i], .1f, 1, i == 0 ? 1.3f : 0);
            Check(waves.ApplyWaveDefinitions(fixture), "Temporary five-wave fixture accepted");
            waves.StartRun();
            int epoch = reader.ResetVersion;
            Check(profiler.Current.Wave == 0, "No prediction on a fresh run");

            for (int number = 1; number <= counts.Length; number++)
            {
                while (waves.State != WaveManager.RunState.WaveInProgress || waves.CurrentWaveNumber != number)
                    yield return null;

                bool melee = number == 2 || number == 4;
                weapons.Select(melee ? 1 : 0);
                if (number == 1) health.TakeDamage(10, telemetry.transform.position, Vector3.up, null);
                int attacks = 0;
                for (int i = 0; i < counts[number-1]; i++)
                {
                    while (waves.EnemiesAlive == 0) yield return null;
                    var enemy = Array.Find(Object.FindObjectsOfType<EnemyHealth>(), e => e.IsAlive);
                    if (number == 2 && i == 2)
                    {
                        var rusher = enemy.GetComponent<BasicEnemy>();
                        Check(rusher.Role == EnemyRole.Rusher && rusher.ChaseSpeed > 4.5f &&
                            waves.CurrentPlan.Rushers == 1, "Ranged play produces a faster rusher");
                        if (!rusher.Agent.Warp(new Vector3(0,0,-16))) throw new InvalidOperationException("Rusher placement failed");
                        float until = Time.time + 2;
                        while (Time.time < until && rusher.DistanceToPlayer() > 7) yield return null;
                        Check(rusher.DistanceToPlayer() <= 7 && rusher.Agent.isOnNavMesh, "Rusher closes distance");
                    }
                    enemy.GetComponent<BasicEnemy>().enabled = false;
                    var agent = enemy.GetComponent<NavMeshAgent>();
                    agent.isStopped = true;
                    if (!agent.Warp(new Vector3(0, 0, melee ? -24.4f : -18f)))
                        throw new InvalidOperationException("Could not place a live target.");
                    while (enemy.IsAlive)
                    {
                        while (!weapons.CurrentWeapon.IsReady) yield return null;
                        Physics.SyncTransforms();
                        Camera.main.transform.LookAt(enemy.transform.position + Vector3.up);
                        float before = enemy.CurrentHealth;
                        if (!weapons.CurrentWeapon.TryUse(telemetry) || enemy.CurrentHealth >= before)
                            throw new InvalidOperationException($"Wave {number} missed target {i+1}.");
                        attacks++;
                        if (number == 3 && attacks == 1)
                        {
                            Object.FindObjectOfType<GameManager>().ResetRoundStats();
                            Check(reader.ResetVersion != epoch && profiler.Current.Wave == 0,
                                "Debug reset immediately invalidates profile");
                        }
                        if (number == 1 && attacks == 5)
                            Check(profiler.Current.Wave == 0, "No mid-wave classification");
                    }
                }

                var p = profiler.Current;
                Debug.Log($"[PROFILE] wave={number} observed={p.Wave} style={p.Classification} " +
                    $"shots={p.Shots} swings={p.Swings} share={p.SmoothedRangedShare:F3} confidence={p.Confidence:F2}");
                if (number == 1)
                {
                    Check(p.Wave == 1 && p.Defeats == 2 && p.Shots == 6 && p.RangedHits == 6 &&
                        p.Classification == Style.Ranged && p.Confidence == .5f && p.Duration > 0,
                        "Final shot included with all defeats in the first wave");
                    Check(p.DamageTaken == 10 && p.Health == 90 && p.DistanceSamples == 6 &&
                        Mathf.Abs(p.AverageHitDistance - 8f) < .2f, "Real damage, health and hit distances");
                    while (!weapons.CurrentWeapon.IsReady) yield return null;
                    Check(waves.State == WaveManager.RunState.Intermission && weapons.CurrentWeapon.TryUse(telemetry)
                        && telemetry.RangedShots == 7 && profiler.Current.Shots == 6, "Intermission shot outside snapshot");
                    Check(waves.UpcomingPlan.Rushers == 1 && waves.UpcomingPlan.Wave == 2, "Intermission previews upcoming plan");
                    Check(debugText.text.Contains("Wave 1") && debugText.text.Contains("Ranged") &&
                        debugText.text.Contains("Confidence"), "Opt-in HUD shows last completed profile");
                }
                if (number == 2)
                {
                    Check(waves.CurrentWaveNumber == 3 && p.Wave == 2 && p.Swings == 6 && p.Shots == 0 &&
                        p.MeleeAccuracy == 1 && p.DamageTaken == 0, "Zero intermission and wave-only deltas");
                    Check(p.Classification == Style.Ranged && Mathf.Approximately(p.SmoothedRangedShare, .6f),
                        "First weapon reversal resisted");
                }
                if (number == 3)
                    Check(p.Wave == 0 && telemetry.RangedShots >= 6, "Partial wave rejected even after counters recover");
                if (number == 4)
                    Check(p.Wave == 4 && p.Classification == Style.Melee && p.SmoothedRangedShare == 0,
                        "Next complete wave starts with fresh evidence");
                if (number == 5)
                    Check(p.Wave == 5 && p.Classification == Style.InsufficientData && p.Attacks == 3 &&
                        p.Confidence == 0, "Sparse final wave fallback");
            }
            Check(waves.State == WaveManager.RunState.RunComplete && waves.LastRunSummary.EnemiesDefeated == 12,
                "Fixed-wave run still completes with 12 defeats");
            waves.RestartRun();
            Check(profiler.Current.Wave == 0 && telemetry.RangedShots == 0, "Completed run restart clears history");
            // Same starting wave. Use two gunshots then one slash on each 60 HP target.
            for (int target = 0; target < 2; target++)
            {
                while (waves.EnemiesAlive == 0) yield return null;
                var enemy = Array.Find(Object.FindObjectsOfType<EnemyHealth>(), e => e.IsAlive);
                enemy.GetComponent<BasicEnemy>().enabled = false;
                var agent = enemy.GetComponent<NavMeshAgent>();
                agent.isStopped = true;
                for (int hit = 0; hit < 3; hit++)
                {
                    bool slash = hit == 2;
                    weapons.Select(slash ? 1 : 0);
                    while (!weapons.CurrentWeapon.IsReady) yield return null;
                    if (!agent.Warp(new Vector3(0, 0, slash ? -24.4f : -18f)))
                        throw new InvalidOperationException("Could not place mixed target.");
                    Physics.SyncTransforms();
                    Camera.main.transform.LookAt(enemy.transform.position + Vector3.up);
                    if (!weapons.CurrentWeapon.TryUse(telemetry) || (slash ? enemy.IsAlive : !enemy.IsAlive))
                        throw new InvalidOperationException("Unexpected mixed attack result.");
                }
            }
            var balanced = profiler.Current;
            Check(balanced.Classification == Style.Balanced && balanced.Shots == 4 && balanced.Swings == 2 &&
                balanced.SuccessfulSwings == 2 && balanced.RangedHits == 4 &&
                Mathf.Approximately(balanced.SmoothedRangedShare, 1f / 2.1f),
                "Real weapon switches yield a balanced profile after restart");
            while (waves.State == WaveManager.RunState.Intermission) yield return null;
            while (waves.EnemiesAlive == 0) yield return null;
            Check(debugText.text.Contains("Balanced") && profiler.Current.Wave == 1,
                "Balanced profile remains visible into wave 2");
            string[] args = System.Environment.GetCommandLineArgs();
            int option = Array.IndexOf(args, "-reviewDir");
            if (option >= 0)
            {
                float captureAt = Time.time + 1.6f;
                while (Time.time < captureAt) yield return null;
                string path = args[option+1];
                System.IO.Directory.CreateDirectory(path);
                Canvas canvas = debugText.canvas;
                canvas.worldCamera = Camera.main;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.planeDistance = .2f;
                ArenaReview.Render(Camera.main, path, "profile");
            }
            hud.SetTelemetryVisible(false);
            Check(!debugText.gameObject.activeInHierarchy, "F3 panel can be hidden again");
            health.TakeDamage(health.MaxHealth, Vector3.zero, Vector3.up, null);
            Check(waves.State == WaveManager.RunState.PlayerDead && profiler.Current.Wave == 1 &&
                profiler.Current.Classification == Style.Balanced, "Death preserves only the completed profile");
            waves.RestartRun();
            Check(health.IsAlive && profiler.Current.Wave == 0, "Death restart stays unclassified");
            waves.StopRun();
            Check(waves.ApplyWaveDefinitions(new[] {
                new WaveDefinition(3, .1f, 1, 0), new WaveDefinition(5, .1f, 3, 0),
                new WaveDefinition(3, .1f, 1, 0) }), "Caster scenario configured");
            waves.StartRun();
            weapons.Select(1);
            for (int i = 0; i < 3; i++)
            {
                while (waves.EnemiesAlive == 0) yield return null;
                var target = Array.Find(Object.FindObjectsOfType<EnemyHealth>(), e => e.IsAlive);
                target.GetComponent<BasicEnemy>().enabled = false;
                var nav = target.GetComponent<NavMeshAgent>();
                nav.isStopped = true;
                if (!nav.Warp(new Vector3(0,0,-24.4f))) throw new InvalidOperationException("Melee placement failed");
                Physics.SyncTransforms();
                while (target.IsAlive)
                {
                    while (!weapons.CurrentWeapon.IsReady) yield return null;
                    weapons.CurrentWeapon.TryUse(telemetry);
                }
            }
            while (waves.EnemiesAlive < 3) yield return null;
            var caster = Array.Find(Object.FindObjectsOfType<BasicEnemy>(), e => e.IsAlive && e.Role == EnemyRole.Caster);
            Check(caster && waves.CurrentPlan.Casters == 2 && waves.CurrentPlan.Basics == 3 &&
                waves.CurrentPlan.Wave == 2 && waves.Decisions.Count == 2, "Live melee wave produces casters within cap");
            while (!caster.PlayerTransform) yield return null;
            caster.enabled = false;
            var bolt = caster.GetComponentInChildren<DemonBolt>(true);
            caster.Agent.isStopped = true;
            if (!caster.Agent.Warp(new Vector3(0, 0, -18))) throw new InvalidOperationException("Caster placement failed");
            var screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
            screen.layer = LayerMask.NameToLayer("Environment");
            screen.transform.position = new Vector3(0,1,-22);
            screen.transform.localScale = new Vector3(3,3,.3f);
            Physics.SyncTransforms();
            Check(!caster.TryAttackPlayer(), "Cover blocks caster launch");
            screen.SetActive(false);
            Physics.SyncTransforms();
            Check(caster.TryAttackPlayer() && bolt.gameObject.activeSelf && !caster.TryAttackPlayer(),
                "Visible bolt with attack cooldown");
            screen.SetActive(true);
            Physics.SyncTransforms();
            while (bolt.gameObject.activeSelf) yield return null;
            Check(health.CurrentHealth == health.MaxHealth, "Cover intercepts a travelling bolt");
            Object.Destroy(screen);
            while (!caster.TryAttackPlayer()) yield return null;
            while (bolt.gameObject.activeSelf) yield return null;
            Check(health.CurrentHealth == health.MaxHealth - 8, "Clear projectile hits once");
            if (!caster.Agent.Warp(new Vector3(0, 0, -22))) throw new InvalidOperationException("Retreat placement failed");
            caster.enabled = true;
            float waitUntil = Time.time + 1.6f;
            while (Time.time < waitUntil && caster.DistanceToPlayer() < 5.2f) yield return null;
            Check(caster.Agent.isOnNavMesh && caster.DistanceToPlayer() >= 5.2f, "Caster retreats on navigable ground");
            waves.StopRun();
            Check(waves.Decisions.Count == 0 && waves.EnemiesAlive == 0, "Stopping clears roles and decisions");
            var mode = new SerializedObject(testStrategy);
            mode.FindProperty("adaptive").boolValue = false;
            mode.ApplyModifiedPropertiesWithoutUndo();
            waves.StartRun();
            Check(!waves.AdaptiveMode, "Standard mode latched on new run");

            waves.RequestComparison(false);
            Check(!waves.Comparing && waves.ResearchDisplay.Contains("F5"), "Study requires confirmation");
            waves.RequestComparison(false);
            string folder = waves.ResearchFolder;
            Check(waves.Comparing && !waves.AdaptiveMode && !waves.ApplyWaveDefinitions(fixture),
                "Study locks the baseline and starts Standard first");
            string runs = Path.Combine(folder, "runs.csv");
            string rows = Path.Combine(folder, "waves.csv");
            for (int trial = 1; trial <= 2; trial++)
            {
                bool adaptive = trial == 2;
                Check(waves.AdaptiveMode == adaptive && telemetry.MeleeAttacks == 0 &&
                    health.CurrentHealth == health.MaxHealth && waves.Decisions.Count == 0,
                    "Clean trial start " + trial);
                weapons.Select(1);
                // Match actual sword use on the first wave, then clear the rest synthetically.
                for (int i = 0; i < 3; i++)
                {
                    while (waves.EnemiesAlive == 0) yield return null;
                    var target = Array.Find(Object.FindObjectsOfType<EnemyHealth>(), e => e.IsAlive);
                    target.GetComponent<BasicEnemy>().enabled = false;
                    var nav = target.GetComponent<NavMeshAgent>();
                    nav.isStopped = true;
                    if (!nav.Warp(new Vector3(0,0,-24.4f))) throw new InvalidOperationException("Trial placement failed");
                    Physics.SyncTransforms();
                    while (target.IsAlive)
                    {
                        while (!weapons.CurrentWeapon.IsReady) yield return null;
                        weapons.CurrentWeapon.TryUse(telemetry);
                    }
                }
                Check(profiler.Current.Classification == Style.Melee && waves.CurrentPlan.Wave == 2 &&
                    waves.CurrentPlan.Casters == (adaptive ? 2 : 0), "Matched melee input, mode-specific response " + trial);
                health.TakeDamage(12.5f, Vector3.zero, Vector3.up, null);
                while (!waves.CanRestart)
                {
                    foreach (var enemy in Object.FindObjectsOfType<EnemyHealth>())
                        if (enemy.IsAlive) enemy.TakeDamage(enemy.MaxHealth, Vector3.zero, Vector3.up, null);
                    yield return null;
                }
                var summaries = File.ReadAllLines(runs);
                var history = File.ReadAllLines(rows);
                Check(summaries.Length == trial + 1 && history.Length == 3 * trial + 1 &&
                    summaries[trial].Contains((adaptive ? "Adaptive" : "Standard") + ",Victory,0,3,11,") &&
                    summaries[trial].Contains(",87.5,100,12.5,") && summaries[trial].Split(',')[0] == Path.GetFileName(folder),
                    "Run CSV records trial, pair, victory and decimal damage " + trial);
                string wave = history[trial * 3 - 1];
                Check(wave.Split(',').Length == history[0].Split(',').Length &&
                    wave.EndsWith(adaptive ? ",3,0,2,3,0,2" : ",5,0,0,5,0,0"),
                    "Wave CSV matches plan and actual spawns " + trial);
                if (trial == 1) waves.RestartRun();
            }
            yield return null;
            var display = hud.transform.Find("Research Text").GetComponent<Text>();
            Check(display.text.Contains("Standard") && display.text.Contains("Adaptive") &&
                display.text.Contains("CSV saved"), "Paired results visible on the HUD");
            if (option >= 0) ArenaReview.Render(Camera.main, args[option+1], "comparison");
            waves.RestartRun();
            Check(!waves.Comparing && !waves.AdaptiveMode && waves.ResearchFolder == null,
                "Normal mode restored after pair");
            waves.RequestComparison(true);
            waves.RequestComparison(true);
            Check(waves.AdaptiveMode && waves.ResearchFolder != folder, "Reverse order creates an independent pair");
            string reverse = waves.ResearchFolder;
            for (int trial = 1; trial <= 2; trial++)
            {
                while (waves.EnemiesAlive == 0) yield return null;
                health.TakeDamage(health.MaxHealth, Vector3.zero, Vector3.up, null);
                var death = File.ReadAllLines(Path.Combine(reverse, "waves.csv"))[trial];
                Check(death.Contains((trial == 1 ? "Adaptive" : "Standard") + ",1,Death,") &&
                    death.Contains(",Incomplete,") && death.EndsWith(",3,0,0,1,0,0") &&
                    File.ReadAllLines(Path.Combine(reverse, "runs.csv"))[trial].Contains(",Death,1,0,0,"),
                    "Partial death exports actual spawns and no fabricated profile " + trial);
                if (trial == 1) waves.RestartRun();
            }

            yield return null;
            Check(runtimeError == null, "No runtime errors or exceptions");
        }
    }
}
