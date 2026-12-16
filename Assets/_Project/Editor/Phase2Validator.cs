using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Environment;
using AdaptiveArena.Managers;
using AdaptiveArena.Player;
using AdaptiveArena.UI;

namespace AdaptiveArena.EditorTools
{
    /// <summary>
    /// Static Phase 2 acceptance checks: wave systems, spawner wiring, HUD wave
    /// elements, player/enemy gameplay components and removal of the Phase 1
    /// prototype spawner. Live gameplay is covered by Phase2SmokeTest.
    /// </summary>
    public static class Phase2Validator
    {
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
        private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab";

        [MenuItem("Adaptive Arena/Validate Phase 2 Scene", priority = 21)]
        public static void ValidateMenu()
        {
            bool ok = Validate(out string report);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Adaptive Arena - Phase 2 Validation", report, "OK");
        }

        public static void ValidateBatch()
        {
            bool ok = Validate(out string report);
            Debug.Log(report);
            Debug.Log(ok ? "PHASE2_VALIDATION_PASS" : "PHASE2_VALIDATION_FAIL");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Validate(out string report)
        {
            List<string> lines = new List<string>();
            bool ok = true;

            void Check(bool condition, string message)
            {
                lines.Add((condition ? "[PASS] " : "[FAIL] ") + message);
                if (!condition) ok = false;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Scene scene = SceneManager.GetActiveScene();

            // --- Build settings ---
            bool inBuild = false;
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                if (entry.path == ScenePath && entry.enabled) inBuild = true;
            }
            Check(inBuild, "Arena scene is enabled in Build Settings");

            // --- Single spawning system ---
            PrototypeSideGateSpawner prototype = Object.FindObjectOfType<PrototypeSideGateSpawner>();
            Check(prototype == null, "Phase 1 PrototypeSideGateSpawner is absent from the generated scene");

            WaveManager waveManager = Object.FindObjectOfType<WaveManager>();
            EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
            Check(waveManager != null, "WaveManager present");
            Check(spawner != null, "EnemySpawner present");

            if (waveManager != null)
            {
                Check(waveManager.TotalWaves >= 3 && waveManager.TotalWaves <= 5,
                    "Wave count is between 3 and 5 (found " + waveManager.TotalWaves + ")");
                Check(waveManager.ValidateConfiguration(out string configError), "Wave configuration valid: " + configError);
                Check(Ref(waveManager, "spawner") == spawner, "WaveManager references the EnemySpawner");
                Check(Ref(waveManager, "playerHealth") != null, "WaveManager references PlayerHealth");
                Check(Ref(waveManager, "playerMotor") != null, "WaveManager references PlayerMotor");
                Check(Ref(waveManager, "telemetry") != null, "WaveManager references PlayerTelemetry");
                Check(Ref(waveManager, "weaponSwitcher") != null, "WaveManager references WeaponSwitcher");
                Check(Ref(waveManager, "cameraController") != null, "WaveManager references ThirdPersonCamera");
                Check(Ref(waveManager, "playerSpawnPoint") != null, "WaveManager references PlayerSpawnPoint");

                Transform spawnPoint = Ref(waveManager, "playerSpawnPoint") as Transform;
                if (spawnPoint != null)
                {
                    Check(Vector3.Distance(spawnPoint.position, new Vector3(0f, 0f, -26f)) < 0.01f,
                        "PlayerSpawnPoint is at (0, 0, -26)");
                }
            }

            if (spawner != null)
            {
                Check(Ref(spawner, "enemyPrefab") != null, "EnemySpawner has an enemy prefab");
                Check(Ref(spawner, "leftSpawn") != null, "EnemySpawner has the left anchor");
                Check(Ref(spawner, "rightSpawn") != null, "EnemySpawner has the right anchor");
                Check(RefArrayLength(spawner, "patrolWaypoints") > 0, "EnemySpawner has patrol waypoints");

                Transform left = Ref(spawner, "leftSpawn") as Transform;
                Transform right = Ref(spawner, "rightSpawn") as Transform;
                if (left != null)
                {
                    Check(Vector3.Distance(left.position, new Vector3(-33f, 0f, 0f)) < 0.01f,
                        "Left spawn anchor is at (-33, 0, 0)");
                    Check(NavMesh.SamplePosition(left.position, out NavMeshHit _, 3f, NavMesh.AllAreas),
                        "NavMesh exists at the left spawn anchor");
                }
                if (right != null)
                {
                    Check(Vector3.Distance(right.position, new Vector3(33f, 0f, 0f)) < 0.01f,
                        "Right spawn anchor is at (33, 0, 0)");
                    Check(NavMesh.SamplePosition(right.position, out NavMeshHit _, 3f, NavMesh.AllAreas),
                        "NavMesh exists at the right spawn anchor");
                }
            }

            // --- Enemy prefab ---
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            Check(enemyPrefab != null, "BasicEnemy prefab exists");
            if (enemyPrefab != null)
            {
                Check(enemyPrefab.GetComponent<NavMeshAgent>() != null, "Enemy prefab has a NavMeshAgent on its root");
                Check(enemyPrefab.GetComponent<EnemyHealth>() != null, "Enemy prefab has EnemyHealth");
                Check(enemyPrefab.GetComponent<BasicEnemy>() != null, "Enemy prefab has BasicEnemy");
                Check(enemyPrefab.GetComponent<Collider>() != null, "Enemy prefab has a root collider");
                Check(enemyPrefab.layer == LayerMask.NameToLayer("Enemy"), "Enemy prefab is on the Enemy layer");

                Transform enemyBody = enemyPrefab.transform.Find("EnemyBody");
                Check(enemyBody != null, "Enemy prefab has an EnemyBody visual root");
                Animator enemyAnimator = enemyBody != null ? enemyBody.GetComponentInChildren<Animator>(true) : null;
                Check(enemyAnimator != null, "Enemy visual has an Animator");
                Check(enemyAnimator != null && enemyAnimator.runtimeAnimatorController != null,
                    "Enemy Animator has a controller");
                Check(enemyAnimator != null && !enemyAnimator.applyRootMotion, "Enemy root motion is disabled");
                Check(enemyPrefab.GetComponent<EnemyAnimationAdapter>() != null,
                    "EnemyAnimationAdapter present on the prefab");
            }

            // --- Player ---
            GameObject player = GameObject.Find("Player");
            Check(player != null, "Player present in the scene");
            if (player != null)
            {
                Check(player.GetComponent<CharacterController>() != null, "Player has a CharacterController");
                Check(player.GetComponent<PlayerMotor>() != null, "Player has PlayerMotor");
                Check(player.GetComponent<PlayerHealth>() != null, "Player has PlayerHealth");
                Check(player.GetComponent<PlayerTelemetry>() != null, "Player has PlayerTelemetry");
                Check(player.GetComponent<WeaponSwitcher>() != null, "Player has WeaponSwitcher");
                Check(player.CompareTag("Player"), "Player uses the Player tag");
                Check(player.layer == LayerMask.NameToLayer("Player"), "Player is on the Player layer");
                Check(player.GetComponentInChildren<RangedWeapon>(true) != null, "Gun weapon present");
                Check(player.GetComponentInChildren<MeleeWeapon>(true) != null, "Sword weapon present");
                Check(player.transform.Find("PlayerBody") != null, "PlayerBody visual root present");

                Transform playerBody = player.transform.Find("PlayerBody");
                Animator playerAnimator = playerBody != null ? playerBody.GetComponentInChildren<Animator>(true) : null;
                Check(playerAnimator != null, "Player visual has an Animator");
                Check(playerAnimator != null && playerAnimator.runtimeAnimatorController != null,
                    "Player Animator has a controller");
                Check(playerAnimator != null && !playerAnimator.applyRootMotion, "Player root motion is disabled");
                Check(player.GetComponent<PlayerAnimationAdapter>() != null, "PlayerAnimationAdapter present");
            }

            // --- HUD ---
            HUDController hud = Object.FindObjectOfType<HUDController>();
            Check(hud != null, "HUDController present");
            if (hud != null)
            {
                Check(Ref(hud, "waveManager") == waveManager, "HUD references WaveManager");
                Check(Ref(hud, "waveText") != null, "HUD has a wave counter");
                Check(Ref(hud, "enemiesText") != null, "HUD has an enemies-remaining label");
                Check(Ref(hud, "announcementText") != null, "HUD has an announcement label");
                Check(Ref(hud, "deathPanel") != null, "HUD has a death panel");
                Check(Ref(hud, "deathRestartButton") != null, "HUD has a death restart button");
                Check(Ref(hud, "runCompletePanel") != null, "HUD has a run-complete panel");
                Check(Ref(hud, "runCompleteStatsText") != null, "HUD has run-complete stats");
                Check(Ref(hud, "runCompleteRestartButton") != null, "HUD has a run-complete restart button");
            }

            // --- Manager separation ---
            GameManager manager = Object.FindObjectOfType<GameManager>();
            Check(manager != null, "GameManager present");
            if (manager != null)
            {
                Check(Ref(manager, "waveManager") == waveManager, "GameManager forwards restart to WaveManager");
            }

            // --- Wave definition validation ---
            Check(WaveDefinitionArray(3), "A 3-wave configuration validates");
            Check(WaveDefinitionArray(4), "A 4-wave configuration validates");
            Check(WaveDefinitionArray(5), "A 5-wave configuration validates");

            report = "===== PHASE 2 VALIDATION =====\n" + string.Join("\n", lines) +
                     (ok ? "\nRESULT: PASS" : "\nRESULT: FAIL");
            return ok;
        }

        private static bool WaveDefinitionArray(int count)
        {
            WaveDefinition[] definitions = new WaveDefinition[count];
            for (int i = 0; i < count; i++)
            {
                definitions[i] = new WaveDefinition(1 + i, 1f, 1 + i, 1f);
                if (!definitions[i].Validate(out _)) return false;
            }
            return true;
        }

        private static Object Ref(Object target, string propertyName)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(propertyName);
            return property != null ? property.objectReferenceValue : null;
        }

        private static int RefArrayLength(Object target, string propertyName)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(propertyName);
            return property != null ? property.arraySize : 0;
        }
    }
}
