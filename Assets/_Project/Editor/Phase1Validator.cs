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
    /// Static Phase 1 acceptance checks. Runs from the menu or in batch mode and
    /// verifies scene presence, required components, references, layers, build
    /// settings and NavMesh coverage at the spawn anchors.
    /// It cannot verify live gameplay (movement, shooting) - that must be tested
    /// in the Editor play mode.
    /// </summary>
    public static class Phase1Validator
    {
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
        private const string NavMeshAssetPath = "Assets/_Project/Data/ArenaNavMesh.asset";
        private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab";

        [MenuItem("Adaptive Arena/Validate Phase 1 Scene", priority = 20)]
        public static void ValidateMenu()
        {
            bool ok = Validate(out string report);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Adaptive Arena - Validation", report, "OK");
        }

        public static void ValidateBatch()
        {
            bool ok = Validate(out string report);
            Debug.Log(report);
            Debug.Log(ok ? "VALIDATION_PASS" : "VALIDATION_FAIL");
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

            // Layers
            Check(LayerMask.NameToLayer("Player") >= 0, "Layer 'Player' exists");
            Check(LayerMask.NameToLayer("Enemy") >= 0, "Layer 'Enemy' exists");
            Check(LayerMask.NameToLayer("Environment") >= 0, "Layer 'Environment' exists");

            // Open scene
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid(), "Arena scene opens");

            GameObject player = GameObject.Find("Player");
            GameObject cameraGo = GameObject.Find("Main Camera");
            GameObject spawnerGo = GameObject.Find("PrototypeSpawner");
            GameObject hudGo = GameObject.Find("HUD Canvas");
            GameObject managerGo = GameObject.Find("GameManager");
            GameObject playerSpawn = GameObject.Find("PlayerSpawnPoint");
            GameObject bossSpawn = GameObject.Find("BossSpawnPoint");
            GameObject leftSpawn = GameObject.Find("MinionSpawnPoint_Left");
            GameObject rightSpawn = GameObject.Find("MinionSpawnPoint_Right");
            GameObject navGo = GameObject.Find("NavMeshSurface");

            Check(player != null, "Player exists");
            Check(cameraGo != null, "Main Camera exists");
            Check(spawnerGo != null, "PrototypeSpawner exists");
            Check(hudGo != null, "HUD Canvas exists");
            Check(managerGo != null, "GameManager exists");
            Check(playerSpawn != null, "PlayerSpawnPoint exists");
            Check(bossSpawn != null, "BossSpawnPoint exists");
            Check(leftSpawn != null, "MinionSpawnPoint_Left exists");
            Check(rightSpawn != null, "MinionSpawnPoint_Right exists");
            Check(navGo != null, "NavMeshSurface exists");

            if (player != null)
            {
                Check(player.GetComponent<CharacterController>() != null, "Player has CharacterController");
                Check(player.GetComponent<PlayerMotor>() != null, "Player has PlayerMotor");
                Check(player.GetComponent<PlayerHealth>() != null, "Player has PlayerHealth");
                Check(player.GetComponent<PlayerTelemetry>() != null, "Player has PlayerTelemetry");
                Check(player.GetComponent<WeaponSwitcher>() != null, "Player has WeaponSwitcher");
                Check(player.CompareTag("Player"), "Player is tagged 'Player'");
                Check(player.layer == LayerMask.NameToLayer("Player"), "Player is on the Player layer");
            }

            if (cameraGo != null)
            {
                ThirdPersonCamera camera = cameraGo.GetComponent<ThirdPersonCamera>();
                Check(cameraGo.GetComponent<Camera>() != null, "Main Camera has Camera component");
                Check(camera != null, "Main Camera has ThirdPersonCamera");
                if (camera != null && player != null)
                {
                    Check(camera.Target == player.transform, "ThirdPersonCamera targets the player");
                }
            }

            if (spawnerGo != null)
            {
                Check(spawnerGo.GetComponent<PrototypeSideGateSpawner>() != null, "Spawner component present");
            }

            if (hudGo != null)
            {
                Check(hudGo.GetComponent<HUDController>() != null, "HUDController present");
            }

            if (managerGo != null)
            {
                Check(managerGo.GetComponent<GameManager>() != null, "GameManager component present");
            }

            // Positions of anchors
            CheckAnchor(playerSpawn, new Vector3(0f, 0f, -26f), "PlayerSpawnPoint", lines, ref ok);
            CheckAnchor(bossSpawn, new Vector3(0f, 0f, 28f), "BossSpawnPoint", lines, ref ok);
            CheckAnchor(leftSpawn, new Vector3(-33f, 0f, 0f), "MinionSpawnPoint_Left", lines, ref ok);
            CheckAnchor(rightSpawn, new Vector3(33f, 0f, 0f), "MinionSpawnPoint_Right", lines, ref ok);

            // Enemy prefab
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            Check(enemyPrefab != null, "BasicEnemy prefab exists");
            if (enemyPrefab != null)
            {
                Check(enemyPrefab.GetComponent<NavMeshAgent>() != null, "Enemy prefab has NavMeshAgent");
                Check(enemyPrefab.GetComponent<EnemyHealth>() != null, "Enemy prefab has EnemyHealth");
                Check(enemyPrefab.GetComponent<BasicEnemy>() != null, "Enemy prefab has BasicEnemy");
                Check(enemyPrefab.GetComponent<Collider>() != null, "Enemy prefab has a Collider");
                Check(enemyPrefab.layer == LayerMask.NameToLayer("Enemy"), "Enemy prefab is on the Enemy layer");
            }

            // Build settings
            bool inBuild = false;
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.path == ScenePath && s.enabled) inBuild = true;
            }
            Check(inBuild, "Arena scene is enabled in Build Settings");

            // NavMesh coverage at key points
            NavMeshData data = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshAssetPath);
            Check(data != null, "Baked NavMesh asset exists");

            if (data != null)
            {
                bool sampleBefore = NavMesh.SamplePosition(Vector3.zero, out _, 5f, NavMesh.AllAreas);
                NavMeshDataInstance instance = default;
                bool added = false;

                if (!sampleBefore)
                {
                    instance = NavMesh.AddNavMeshData(data);
                    added = true;
                }

                CheckSample(Vector3.zero, "arena centre", lines, ref ok);
                if (playerSpawn != null) CheckSample(playerSpawn.transform.position, "PlayerSpawnPoint", lines, ref ok);
                if (leftSpawn != null) CheckSample(leftSpawn.transform.position, "MinionSpawnPoint_Left", lines, ref ok);
                if (rightSpawn != null) CheckSample(rightSpawn.transform.position, "MinionSpawnPoint_Right", lines, ref ok);
                if (bossSpawn != null) CheckSample(bossSpawn.transform.position, "BossSpawnPoint", lines, ref ok);

                if (added)
                {
                    NavMesh.RemoveNavMeshData(instance);
                }
            }

            report = BuildReport(lines, ok);
            return ok;
        }

        private static void CheckAnchor(GameObject anchor, Vector3 expected, string name, List<string> lines, ref bool ok)
        {
            if (anchor == null)
            {
                lines.Add("[FAIL] " + name + " missing (cannot check position)");
                ok = false;
                return;
            }

            float distance = Vector3.Distance(anchor.transform.position, expected);
            bool good = distance <= 0.01f;
            lines.Add((good ? "[PASS] " : "[FAIL] ") + name + " at " + anchor.transform.position + " (expected " + expected + ")");
            if (!good) ok = false;
        }

        private static void CheckSample(Vector3 position, string label, List<string> lines, ref bool ok)
        {
            bool found = NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas);
            lines.Add((found ? "[PASS] " : "[FAIL] ") + "NavMesh covers " + label + " at " + position);
            if (!found) ok = false;
        }

        private static string BuildReport(List<string> lines, bool ok)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("===== ADAPTIVE ARENA PHASE 1 VALIDATION =====");
            foreach (string line in lines)
            {
                sb.AppendLine(line);
            }
            sb.AppendLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
            sb.AppendLine("NOTE: Live gameplay (movement, shooting, enemy FSM) must be verified in Play mode.");
            return sb.ToString();
        }
    }
}
