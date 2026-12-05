using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.AI.Navigation;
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
    /// Phase 1 arena generator. It builds the whole prototype scene from
    /// primitives so the project is reproducible without external art assets:
    /// arena geometry, lighting, spawn anchors, NavMesh, player rig, enemy
    /// prefab, prototype spawner and HUD.
    ///
    /// Run from the menu "Adaptive Arena > Build Phase 1 Arena Scene", or in
    /// batch mode via the method <see cref="BuildArenaBatch"/>.
    /// </summary>
    public static class ArenaBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
        private const string MaterialFolder = "Assets/_Project/Materials";
        private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        private static int _layerPlayer;
        private static int _layerEnemy;
        private static int _layerEnvironment;
        private static int _playerMask;
        private static int _enemyMask;
        private static int _environmentMask;
        private static int _rangedMask;

        // Cached materials
        private static Material _groundMat;
        private static Material _stoneMat;
        private static Material _mossMat;
        private static Material _wallMat;
        private static Material _gateMat;
        private static Material _glowWarm;
        private static Material _glowCool;
        private static Material _playerMat;
        private static Material _enemyMat;
        private static Material _swordMat;
        private static Material _gunMat;
        private static Material _barkMat;
        private static Material _leafMat;
        private static Material _rockMat;

        // ------------------------------------------------------------------
        // Entry points
        // ------------------------------------------------------------------

        [MenuItem("Adaptive Arena/Build Phase 1 Arena Scene", priority = 0)]
        public static void BuildArenaMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildArena();
            EditorUtility.DisplayDialog("Adaptive Arena",
                "Phase 1 arena scene generated and NavMesh baked.\n\nOpen: " + ScenePath,
                "OK");
        }

        /// <summary>Batch-mode entry point used by the build tooling.</summary>
        public static void BuildArenaBatch()
        {
            try
            {
                BuildArena();
                AssetDatabase.SaveAssets();
                Debug.Log("ARENA_BUILD_SUCCESS");
                EditorApplication.Exit(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("ARENA_BUILD_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        // ------------------------------------------------------------------
        // Main build
        // ------------------------------------------------------------------

        private static void BuildArena()
        {
            ResolveLayers();
            EnsureMaterials();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureLighting();

            GameObject arena = BuildEnvironment();
            BuildNavMesh(arena.transform);

            // --- Spawn anchors (named exactly as required) ---
            Transform spawnRoot = CreateEmpty("SpawnPoints", null).transform;
            GameObject playerSpawn = CreateEmpty("PlayerSpawnPoint", spawnRoot, new Vector3(0f, 0f, -26f));
            CreateEmpty("BossSpawnPoint", spawnRoot, new Vector3(0f, 0f, 28f));
            GameObject leftSpawn = CreateEmpty("MinionSpawnPoint_Left", spawnRoot, new Vector3(-33f, 0f, 0f));
            GameObject rightSpawn = CreateEmpty("MinionSpawnPoint_Right", spawnRoot, new Vector3(33f, 0f, 0f));

            Transform patrolRoot = CreateEmpty("PatrolPoints", null).transform;
            Transform[] waypoints = BuildPatrolPoints(patrolRoot);

            // --- Camera + player ---
            Camera camera = BuildCamera();
            GameObject player = BuildPlayer(camera.transform, playerSpawn.transform.position);

            ThirdPersonCamera thirdPerson = camera.GetComponent<ThirdPersonCamera>();
            SetRef(thirdPerson, "target", player.transform);
            SetInt(thirdPerson, "collisionMask", _environmentMask);

            // --- Enemy prefab + prototype spawner ---
            GameObject enemyPrefab = BuildEnemyPrefab();
            BuildSpawner(leftSpawn.transform, rightSpawn.transform, enemyPrefab, waypoints);

            // --- HUD + manager ---
            BuildHud(player, camera);
            BuildGameManager(player);

            // --- Player prefab copy (optional, for organisation only) ---
            TrySavePlayerPrefab(player);

            // --- Save scene + build settings ---
            Scene scene = EditorSceneManager.GetActiveScene();
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                Debug.LogError("[ArenaBuilder] Failed to save scene to " + ScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ArenaBuilder] Arena scene built at " + ScenePath);
        }

        // ------------------------------------------------------------------
        // Environment
        // ------------------------------------------------------------------

        private static GameObject BuildEnvironment()
        {
            GameObject arena = CreateEmpty("Arena", null);
            Transform t = arena.transform;

            // Ground slab: 64 x 64 arena, top surface at y = 0.
            BuildBox("Ground", t, new Vector3(0f, -0.5f, 0f), new Vector3(64f, 1f, 64f), Quaternion.identity, _groundMat);

            BuildPerimeterWalls(t);
            BuildSideSpawnAlcoves(t);
            BuildNorthGate(t);
            BuildCentralCover(t);
            BuildPillars(t);
            BuildRocksAndTrees(t);
            BuildGateLights();

            return arena;
        }

        private static void BuildPerimeterWalls(Transform parent)
        {
            // South wall (behind the player spawn).
            BuildBox("Wall_South", parent, new Vector3(0f, 2f, -32.5f), new Vector3(65f, 4f, 1f), Quaternion.identity, _wallMat);

            // North wall with a central opening for the future boss gate.
            BuildBox("Wall_North_Left", parent, new Vector3(-18f, 2f, 32.5f), new Vector3(28f, 4f, 1f), Quaternion.identity, _wallMat);
            BuildBox("Wall_North_Right", parent, new Vector3(18f, 2f, 32.5f), new Vector3(28f, 4f, 1f), Quaternion.identity, _wallMat);

            // West wall with a recessed spawn alcove opening at the midpoint.
            BuildBox("Wall_West_North", parent, new Vector3(-32.5f, 2f, 17.5f), new Vector3(1f, 4f, 29f), Quaternion.identity, _wallMat);
            BuildBox("Wall_West_South", parent, new Vector3(-32.5f, 2f, -17.5f), new Vector3(1f, 4f, 29f), Quaternion.identity, _wallMat);

            // East wall with a recessed spawn alcove opening at the midpoint.
            BuildBox("Wall_East_North", parent, new Vector3(32.5f, 2f, 17.5f), new Vector3(1f, 4f, 29f), Quaternion.identity, _wallMat);
            BuildBox("Wall_East_South", parent, new Vector3(32.5f, 2f, -17.5f), new Vector3(1f, 4f, 29f), Quaternion.identity, _wallMat);
        }

        private static void BuildNorthGate(Transform parent)
        {
            // North gate (future boss entrance) — the only formal "entrance" gate.
            BuildBox("Gate_North_PillarL", parent, new Vector3(-4f, 2.5f, 32.5f), new Vector3(1.2f, 5f, 1.2f), Quaternion.identity, _gateMat);
            BuildBox("Gate_North_PillarR", parent, new Vector3(4f, 2.5f, 32.5f), new Vector3(1.2f, 5f, 1.2f), Quaternion.identity, _gateMat);
            BuildBox("Gate_North_Lintel", parent, new Vector3(0f, 5f, 32.5f), new Vector3(9.2f, 1f, 1.2f), Quaternion.identity, _gateMat);
            BuildBox("Gate_North_Glow", parent, new Vector3(0f, 5.6f, 32.5f), new Vector3(7f, 0.25f, 0.25f), Quaternion.identity, _glowWarm);
        }

        /// <summary>
        /// Side spawns are recessed alcoves cut into the side walls, not formal
        /// entrance gates: a dark recess with a floor glow strip and no pillars,
        /// lintel or large gate glow.
        /// </summary>
        private static void BuildSideSpawnAlcoves(Transform parent)
        {
            BuildSideSpawnAlcove(parent, -1f, "Left");
            BuildSideSpawnAlcove(parent, 1f, "Right");
        }

        private static void BuildSideSpawnAlcove(Transform parent, float side, string label)
        {
            // Floor extension outside the main slab (spans x 32..34.5).
            BuildBox("SpawnAlcove_" + label + "_Floor", parent,
                new Vector3(side * 33.25f, -0.5f, 0f), new Vector3(2.5f, 1f, 6f),
                Quaternion.identity, _stoneMat);

            // Back and side walls form the recess.
            BuildBox("SpawnAlcove_" + label + "_Back", parent,
                new Vector3(side * 34.5f, 2f, 0f), new Vector3(1f, 4f, 6f),
                Quaternion.identity, _wallMat);
            BuildBox("SpawnAlcove_" + label + "_SideS", parent,
                new Vector3(side * 33.25f, 2f, -3f), new Vector3(2.5f, 4f, 1f),
                Quaternion.identity, _wallMat);
            BuildBox("SpawnAlcove_" + label + "_SideN", parent,
                new Vector3(side * 33.25f, 2f, 3f), new Vector3(2.5f, 4f, 1f),
                Quaternion.identity, _wallMat);

            // Spawn marker on the floor (portal-like, deliberately not a gate).
            GameObject glow = BuildBox("SpawnAlcove_" + label + "_Glow", parent,
                new Vector3(side * 33.25f, 0.03f, 0f), new Vector3(1.2f, 0.06f, 3.5f),
                Quaternion.identity, _glowCool);
            RemoveCollider(glow);
        }

        private static void BuildCentralCover(Transform parent)
        {
            BuildBox("Cover_NE", parent, new Vector3(8f, 1f, 8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
            BuildBox("Cover_NW", parent, new Vector3(-8f, 1f, 8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
            BuildBox("Cover_SE", parent, new Vector3(8f, 1f, -8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
            BuildBox("Cover_SW", parent, new Vector3(-8f, 1f, -8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);

            // Low ruined walls allow cover without closing the main lanes.
            BuildBox("Cover_RuinWall_L", parent, new Vector3(-11f, 0.75f, 0f), new Vector3(2f, 1.5f, 6f), Quaternion.identity, _wallMat);
            BuildBox("Cover_RuinWall_R", parent, new Vector3(11f, 0.75f, 0f), new Vector3(2f, 1.5f, 6f), Quaternion.identity, _wallMat);

            // Outer cover so the larger arena still has protected lanes.
            BuildBox("Cover_Mid_NE", parent, new Vector3(20f, 1f, 20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
            BuildBox("Cover_Mid_NW", parent, new Vector3(-20f, 1f, 20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
            BuildBox("Cover_Mid_SE", parent, new Vector3(20f, 1f, -20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
            BuildBox("Cover_Mid_SW", parent, new Vector3(-20f, 1f, -20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
        }

        private static void BuildPillars(Transform parent)
        {
            BuildCylinder("Pillar_1", parent, new Vector3(-20f, 1.5f, 12f), new Vector3(1.6f, 1.5f, 1.6f), Quaternion.Euler(0f, 20f, 0f), _mossMat);
            BuildCylinder("Pillar_2", parent, new Vector3(20f, 2f, -12f), new Vector3(1.8f, 2f, 1.8f), Quaternion.Euler(0f, 0f, 4f), _mossMat);
            BuildCylinder("Pillar_3", parent, new Vector3(-14f, 1.1f, 20f), new Vector3(1.4f, 1.1f, 1.4f), Quaternion.Euler(6f, 0f, 8f), _stoneMat);
            BuildCylinder("Pillar_4", parent, new Vector3(14f, 2.5f, -20f), new Vector3(1.8f, 2.5f, 1.8f), Quaternion.Euler(0f, 0f, -5f), _mossMat);
            BuildCylinder("Pillar_5", parent, new Vector3(-24f, 0.8f, -18f), new Vector3(1.4f, 0.8f, 1.4f), Quaternion.Euler(10f, 0f, 0f), _stoneMat);
            BuildCylinder("Pillar_6", parent, new Vector3(24f, 1.3f, 6f), new Vector3(1.5f, 1.3f, 1.5f), Quaternion.Euler(0f, 30f, 5f), _mossMat);

            // Fallen/broken pillar.
            BuildCylinder("Pillar_Fallen", parent, new Vector3(18f, 0.5f, 18f), new Vector3(1.2f, 2f, 1.2f), Quaternion.Euler(0f, 0f, 90f), _stoneMat);
        }

        private static void BuildRocksAndTrees(Transform parent)
        {
            BuildSphere("Rock_1", parent, new Vector3(-26f, 0.7f, 24f), new Vector3(2.4f, 1.4f, 1.9f), Quaternion.Euler(0f, 25f, 0f), _rockMat);
            BuildSphere("Rock_2", parent, new Vector3(26f, 0.6f, 23f), new Vector3(2f, 1.2f, 2.2f), Quaternion.Euler(0f, -15f, 0f), _rockMat);
            BuildSphere("Rock_3", parent, new Vector3(-24f, 0.6f, -26f), new Vector3(2.1f, 1.1f, 1.7f), Quaternion.Euler(0f, 40f, 0f), _rockMat);
            BuildSphere("Rock_4", parent, new Vector3(24f, 0.5f, -24f), new Vector3(1.8f, 1f, 1.9f), Quaternion.Euler(0f, -30f, 0f), _rockMat);
            BuildSphere("Rock_5", parent, new Vector3(0f, 0.4f, 22f), new Vector3(1.4f, 0.8f, 1.3f), Quaternion.identity, _rockMat);
            BuildSphere("Rock_6", parent, new Vector3(-28f, 0.5f, 6f), new Vector3(1.6f, 0.9f, 1.5f), Quaternion.Euler(0f, 20f, 0f), _rockMat);
            BuildSphere("Rock_7", parent, new Vector3(28f, 0.5f, -6f), new Vector3(1.7f, 0.9f, 1.6f), Quaternion.Euler(0f, -20f, 0f), _rockMat);

            // Trees near the edges so the lanes stay clear.
            BuildTree("Tree_1", parent, new Vector3(-24f, 0f, 10f), 1f);
            BuildTree("Tree_2", parent, new Vector3(24f, 0f, 10f), 1.1f);
            BuildTree("Tree_3", parent, new Vector3(-24f, 0f, -10f), 0.9f);
            BuildTree("Tree_4", parent, new Vector3(24f, 0f, -10f), 1f);
            BuildTree("Tree_5", parent, new Vector3(-18f, 0f, 26f), 0.85f);
            BuildTree("Tree_6", parent, new Vector3(18f, 0f, 26f), 0.95f);

            BuildRoot("Root_1", parent, new Vector3(-22f, 0f, 11f), 20f);
            BuildRoot("Root_2", parent, new Vector3(22f, 0f, -11f), -35f);
        }

        private static void BuildTree(string name, Transform parent, Vector3 position, float scale)
        {
            BuildCylinder(name + "_Trunk", parent,
                position + new Vector3(0f, 2f * scale, 0f),
                new Vector3(0.5f * scale, 2f * scale, 0.5f * scale),
                Quaternion.identity, _barkMat);

            GameObject leaves1 = BuildSphere(name + "_Leaves1", parent,
                position + new Vector3(0f, 5f * scale, 0f),
                new Vector3(3f * scale, 3f * scale, 3f * scale),
                Quaternion.identity, _leafMat);
            RemoveCollider(leaves1);

            GameObject leaves2 = BuildSphere(name + "_Leaves2", parent,
                position + new Vector3(0.5f * scale, 6.2f * scale, 0.3f * scale),
                new Vector3(2f * scale, 2f * scale, 2f * scale),
                Quaternion.identity, _leafMat);
            RemoveCollider(leaves2);
        }

        private static void BuildRoot(string name, Transform parent, Vector3 position, float yRotation)
        {
            GameObject root = BuildCylinder(name, parent,
                position + new Vector3(0f, 0.15f, 0f),
                new Vector3(0.2f, 1.5f, 0.2f),
                Quaternion.Euler(90f, yRotation, 0f), _barkMat);
            RemoveCollider(root);
        }

        private static void BuildGateLights()
        {
            CreatePointLight("GateLight_North", new Vector3(0f, 4f, 30f), new Color(1f, 0.55f, 0.2f), 10f, 2.2f);
            CreatePointLight("GateLight_Left", new Vector3(-31.5f, 3.5f, 0f), new Color(0.35f, 0.8f, 1f), 8f, 1.6f);
            CreatePointLight("GateLight_Right", new Vector3(31.5f, 3.5f, 0f), new Color(0.35f, 0.8f, 1f), 8f, 1.6f);
        }

        private static Transform[] BuildPatrolPoints(Transform parent)
        {
            Vector3[] positions =
            {
                new Vector3(-18f, 0f, -18f),
                new Vector3(18f, 0f, -18f),
                new Vector3(18f, 0f, 18f),
                new Vector3(-18f, 0f, 18f),
                new Vector3(0f, 0f, 24f),
                new Vector3(0f, 0f, -24f),
                new Vector3(-24f, 0f, 0f),
                new Vector3(24f, 0f, 0f)
            };

            Transform[] result = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                result[i] = CreateEmpty("Patrol_" + (i + 1), parent, positions[i]).transform;
            }

            return result;
        }

        // ------------------------------------------------------------------
        // Navigation
        // ------------------------------------------------------------------

        private static void BuildNavMesh(Transform arena)
        {
            GameObject navGo = CreateEmpty("NavMeshSurface", arena);
            NavMeshSurface surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            // Store the baked data as a separate asset. Embedding NavMeshData in
            // the scene forces binary scene serialization; keeping it external
            // lets the scene stay in readable text (YAML) form.
            if (surface.navMeshData != null)
            {
                const string navMeshAssetPath = "Assets/_Project/Data/ArenaNavMesh.asset";

                if (AssetDatabase.LoadAssetAtPath<NavMeshData>(navMeshAssetPath) != null)
                {
                    AssetDatabase.DeleteAsset(navMeshAssetPath);
                }

                AssetDatabase.CreateAsset(surface.navMeshData, navMeshAssetPath);
                AssetDatabase.SaveAssets();
            }

            Debug.Log("[ArenaBuilder] NavMesh baked via NavMeshSurface.");
        }

        // ------------------------------------------------------------------
        // Camera
        // ------------------------------------------------------------------

        private static Camera BuildCamera()
        {
            GameObject camGo = CreateEmpty("Main Camera", null, new Vector3(0f, 2f, -31f));
            camGo.tag = "MainCamera";

            Camera camera = camGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.04f, 0.06f, 1f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 250f;
            camera.fieldOfView = 60f;

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<ThirdPersonCamera>();

            return camera;
        }

        // ------------------------------------------------------------------
        // Player
        // ------------------------------------------------------------------

        private static GameObject BuildPlayer(Transform cameraTransform, Vector3 spawnPosition)
        {
            GameObject player = CreateEmpty("Player", null, spawnPosition);
            player.tag = "Player";
            player.layer = _layerPlayer;

            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.5f;
            controller.center = new Vector3(0f, 1f, 0f);
            controller.skinWidth = 0.02f;
            controller.stepOffset = 0.3f;

            GameObject body = BuildCapsule("PlayerBody", player.transform, new Vector3(0f, 1f, 0f), Vector3.one, Quaternion.identity, _playerMat);
            body.layer = _layerPlayer;
            RemoveCollider(body);

            GameObject facing = BuildBox("PlayerFacing", player.transform, new Vector3(0f, 1.2f, 0.5f), new Vector3(0.2f, 0.2f, 0.3f), Quaternion.identity, _playerMat);
            facing.layer = _layerPlayer;
            RemoveCollider(facing);

            PlayerTelemetry telemetry = player.AddComponent<PlayerTelemetry>();
            PlayerMotor motor = player.AddComponent<PlayerMotor>();
            PlayerHealth health = player.AddComponent<PlayerHealth>();

            GameObject meleeOrigin = CreateEmpty("MeleeOrigin", player.transform, new Vector3(0f, 1f, 1f));

            // Gun
            GameObject gunPivot = CreateEmpty("Gun", player.transform, new Vector3(0.35f, 1.2f, 0.4f));
            RangedWeapon gun = gunPivot.AddComponent<RangedWeapon>();
            GameObject gunMesh = BuildBox("GunMesh", gunPivot.transform, new Vector3(0f, 0f, 0.25f), new Vector3(0.12f, 0.12f, 0.55f), Quaternion.identity, _gunMat);
            gunMesh.layer = 0;
            RemoveCollider(gunMesh);

            // Sword
            GameObject swordPivot = CreateEmpty("Sword", player.transform, new Vector3(0.32f, 1.15f, 0.35f));
            MeleeWeapon sword = swordPivot.AddComponent<MeleeWeapon>();
            GameObject blade = BuildBox("SwordBlade", swordPivot.transform, new Vector3(0f, 0f, 0.55f), new Vector3(0.06f, 0.12f, 0.9f), Quaternion.identity, _swordMat);
            blade.layer = 0;
            RemoveCollider(blade);
            GameObject guard = BuildBox("SwordGuard", swordPivot.transform, new Vector3(0f, 0f, 0.1f), new Vector3(0.26f, 0.06f, 0.06f), Quaternion.identity, _swordMat);
            guard.layer = 0;
            RemoveCollider(guard);

            WeaponSwitcher switcher = player.AddComponent<WeaponSwitcher>();

            // --- Wire player components ---
            SetRef(motor, "controller", controller);
            SetRef(motor, "cameraTransform", cameraTransform);
            SetRef(motor, "telemetry", telemetry);

            SetRef(health, "telemetry", telemetry);
            SetRef(health, "motor", motor);
            SetRef(health, "weaponSwitcher", switcher);
            SetFloat(health, "maxHealth", 100f);

            SetRef(gun, "aimCamera", cameraTransform);
            SetRef(gun, "muzzle", gunPivot.transform);
            SetInt(gun, "hitMask", _rangedMask);
            SetString(gun, "displayName", "Gun");
            SetFloat(gun, "damage", 25f);
            SetFloat(gun, "cooldown", 0.25f);
            SetFloat(gun, "range", 100f);

            SetRef(sword, "attackOrigin", meleeOrigin.transform);
            SetRef(sword, "swordModel", swordPivot.transform);
            SetInt(sword, "hitMask", _enemyMask);
            SetString(sword, "displayName", "Sword");
            SetFloat(sword, "damage", 30f);
            SetFloat(sword, "cooldown", 0.55f);
            SetFloat(sword, "attackRange", 2.2f);

            SetRefArray(switcher, "weapons", new Object[] { gun, sword });
            SetRef(switcher, "telemetry", telemetry);
            SetInt(switcher, "startingWeaponIndex", 0);

            // Only the gun should start active; the switcher re-equips at runtime too.
            swordPivot.SetActive(false);

            return player;
        }

        private static void TrySavePlayerPrefab(GameObject player)
        {
            try
            {
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[ArenaBuilder] Player prefab copy not saved: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------
        // Enemy prefab + spawner
        // ------------------------------------------------------------------

        private static GameObject BuildEnemyPrefab()
        {
            GameObject temp = CreateEmpty("BasicEnemy", null);
            temp.layer = _layerEnemy;

            NavMeshAgent agent = temp.AddComponent<NavMeshAgent>();
            agent.speed = 4.5f;
            agent.angularSpeed = 720f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 1.5f;
            agent.radius = 0.5f;
            agent.height = 2f;
            agent.baseOffset = 0f;
            agent.autoBraking = true;

            CapsuleCollider collider = temp.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 1f, 0f);
            collider.height = 2f;
            collider.radius = 0.5f;

            EnemyHealth enemyHealth = temp.AddComponent<EnemyHealth>();
            BasicEnemy enemy = temp.AddComponent<BasicEnemy>();

            GameObject body = BuildCapsule("EnemyBody", temp.transform, new Vector3(0f, 1f, 0f), Vector3.one, Quaternion.identity, _enemyMat);
            body.layer = _layerEnemy;
            RemoveCollider(body);

            GameObject head = BuildSphere("EnemyHead", temp.transform, new Vector3(0f, 1.9f, 0f), new Vector3(0.55f, 0.55f, 0.55f), Quaternion.identity, _enemyMat);
            head.layer = _layerEnemy;
            RemoveCollider(head);

            GameObject eye = BuildBox("EnemyEye", temp.transform, new Vector3(0f, 1.7f, 0.28f), new Vector3(0.28f, 0.12f, 0.08f), Quaternion.identity, _glowWarm);
            eye.layer = _layerEnemy;
            RemoveCollider(eye);

            GameObject eyePoint = CreateEmpty("EyePoint", temp.transform, new Vector3(0f, 1.6f, 0.2f));

            SetRef(enemy, "agent", agent);
            SetRef(enemy, "health", enemyHealth);
            SetRef(enemy, "eyePoint", eyePoint.transform);
            SetInt(enemy, "lineOfSightMask", _environmentMask);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, EnemyPrefabPath);
            Object.DestroyImmediate(temp);

            if (prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            }

            return prefab;
        }

        private static void BuildSpawner(Transform leftSpawn, Transform rightSpawn, GameObject enemyPrefab, Transform[] waypoints)
        {
            GameObject go = CreateEmpty("PrototypeSpawner", null);
            PrototypeSideGateSpawner spawner = go.AddComponent<PrototypeSideGateSpawner>();

            SetRef(spawner, "enemyPrefab", enemyPrefab);
            SetRef(spawner, "leftSpawn", leftSpawn);
            SetRef(spawner, "rightSpawn", rightSpawn);

            Object[] waypointObjects = new Object[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++)
            {
                waypointObjects[i] = waypoints[i];
            }
            SetRefArray(spawner, "patrolWaypoints", waypointObjects);
        }

        // ------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------

        private static void BuildHud(GameObject player, Camera camera)
        {
            PlayerHealth health = player.GetComponent<PlayerHealth>();
            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            PlayerTelemetry telemetry = player.GetComponent<PlayerTelemetry>();

            GameObject canvasGo = new GameObject("HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            Font font = GetFont();

            // Health bar (bottom-left).
            RectTransform healthBgRt = NewUi("Health Bar BG", canvasRt);
            SetRect(healthBgRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 30f), new Vector2(340f, 28f));
            Image healthBg = AddImage(healthBgRt, new Color(0.05f, 0.05f, 0.05f, 0.8f));

            RectTransform healthFillRt = NewUi("Health Fill", healthBgRt);
            SetStretch(healthFillRt, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            Image healthFill = AddImage(healthFillRt, new Color(0.30f, 0.80f, 0.35f, 1f));
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            healthFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            healthFill.fillAmount = 1f;

            RectTransform healthTextRt = NewUi("Health Text", healthBgRt);
            SetStretch(healthTextRt, Vector2.zero, Vector2.zero);
            Text healthText = AddText(healthTextRt, "100 / 100", 18, TextAnchor.MiddleCenter, Color.white, font);

            // Weapon label (above health bar).
            RectTransform weaponRt = NewUi("Weapon Text", canvasRt);
            SetRect(weaponRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 64f), new Vector2(340f, 28f));
            Text weaponText = AddText(weaponRt, "Weapon: Gun", 20, TextAnchor.LowerLeft, Color.white, font);

            // Control hints (bottom-right).
            RectTransform hintsRt = NewUi("Hints Text", canvasRt);
            SetRect(hintsRt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 30f), new Vector2(560f, 70f));
            Text hintsText = AddText(hintsRt, "", 16, TextAnchor.LowerRight, new Color(1f, 1f, 1f, 0.85f), font);

            // Telemetry readout (top-left).
            RectTransform telemetryRt = NewUi("Telemetry Text", canvasRt);
            SetRect(telemetryRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(460f, 220f));
            Text telemetryText = AddText(telemetryRt, "", 18, TextAnchor.UpperLeft, new Color(0.8f, 0.95f, 1f, 0.95f), font);

            // Crosshair (centre).
            RectTransform crossRt = NewUi("Crosshair", canvasRt);
            SetRect(crossRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
            AddImage(crossRt, new Color(1f, 1f, 1f, 0.85f));

            // Enemy health (top-centre).
            RectTransform enemyGroupRt = NewUi("Enemy Health Group", canvasRt);
            SetRect(enemyGroupRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(380f, 24f));
            AddImage(enemyGroupRt, new Color(0.05f, 0.05f, 0.05f, 0.8f));

            RectTransform enemyFillRt = NewUi("Enemy Health Fill", enemyGroupRt);
            SetStretch(enemyFillRt, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            Image enemyFill = AddImage(enemyFillRt, new Color(0.9f, 0.25f, 0.25f, 1f));
            enemyFill.type = Image.Type.Filled;
            enemyFill.fillMethod = Image.FillMethod.Horizontal;
            enemyFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            enemyFill.fillAmount = 1f;

            RectTransform enemyTextRt = NewUi("Enemy Health Text", enemyGroupRt);
            SetStretch(enemyTextRt, Vector2.zero, Vector2.zero);
            Text enemyText = AddText(enemyTextRt, "Enemy", 16, TextAnchor.MiddleCenter, Color.white, font);
            enemyGroupRt.gameObject.SetActive(false);

            // Death message (centre).
            RectTransform deathRt = NewUi("Death Text", canvasRt);
            SetRect(deathRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 160f));
            Text deathText = AddText(deathRt, "YOU DIED", 72, TextAnchor.MiddleCenter, new Color(0.9f, 0.1f, 0.1f, 1f), font);
            deathRt.gameObject.SetActive(false);

            HUDController hud = canvasGo.AddComponent<HUDController>();
            SetRef(hud, "playerHealth", health);
            SetRef(hud, "weaponSwitcher", switcher);
            SetRef(hud, "telemetry", telemetry);
            SetRef(hud, "targetCamera", camera);
            SetRef(hud, "healthFill", healthFill);
            SetRef(hud, "healthText", healthText);
            SetRef(hud, "weaponText", weaponText);
            SetRef(hud, "crosshair", crossRt.gameObject);
            SetRef(hud, "enemyHealthGroup", enemyGroupRt.gameObject);
            SetRef(hud, "enemyHealthFill", enemyFill);
            SetRef(hud, "enemyHealthText", enemyText);
            SetRef(hud, "hintsText", hintsText);
            SetRef(hud, "telemetryText", telemetryText);
            SetRef(hud, "deathText", deathText);
        }

        private static void BuildGameManager(GameObject player)
        {
            GameObject go = CreateEmpty("GameManager", null);
            GameManager manager = go.AddComponent<GameManager>();
            SetRef(manager, "telemetry", player.GetComponent<PlayerTelemetry>());
        }

        // ------------------------------------------------------------------
        // Lighting / render settings
        // ------------------------------------------------------------------

        private static void ConfigureLighting()
        {
            GameObject lightGo = CreateEmpty("Moonlight", null, new Vector3(0f, 12f, 0f));
            lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.55f, 0.65f, 0.9f);
            light.intensity = 0.85f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.7f;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.22f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.12f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.04f, 0.035f);
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.010f;
            RenderSettings.fogColor = new Color(0.07f, 0.09f, 0.12f);

            RenderSettings.skybox = null;
        }

        private static void CreatePointLight(string name, Vector3 position, Color color, float range, float intensity)
        {
            GameObject go = CreateEmpty(name, null, position);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------
        // Primitive / material helpers
        // ------------------------------------------------------------------

        private static void ResolveLayers()
        {
            _layerPlayer = LayerMask.NameToLayer("Player");
            _layerEnemy = LayerMask.NameToLayer("Enemy");
            _layerEnvironment = LayerMask.NameToLayer("Environment");

            if (_layerPlayer < 0) { Debug.LogWarning("[ArenaBuilder] 'Player' layer missing; using Default."); _layerPlayer = 0; }
            if (_layerEnemy < 0) { Debug.LogWarning("[ArenaBuilder] 'Enemy' layer missing; using Default."); _layerEnemy = 0; }
            if (_layerEnvironment < 0) { Debug.LogWarning("[ArenaBuilder] 'Environment' layer missing; using Default."); _layerEnvironment = 0; }

            _playerMask = 1 << _layerPlayer;
            _enemyMask = 1 << _layerEnemy;
            _environmentMask = 1 << _layerEnvironment;
            _rangedMask = _environmentMask | _enemyMask;
        }

        private static void EnsureMaterials()
        {
            _groundMat = MakeMaterial("M_Arena_Ground", new Color(0.20f, 0.24f, 0.16f), 0.08f, 0f);
            _stoneMat = MakeMaterial("M_Arena_Stone", new Color(0.42f, 0.42f, 0.40f), 0.12f, 0f);
            _mossMat = MakeMaterial("M_Arena_MossStone", new Color(0.30f, 0.36f, 0.24f), 0.10f, 0f);
            _wallMat = MakeMaterial("M_Arena_Wall", new Color(0.22f, 0.22f, 0.24f), 0.10f, 0f);
            _gateMat = MakeMaterial("M_Arena_Gate", new Color(0.35f, 0.33f, 0.40f), 0.15f, 0f);
            _glowWarm = MakeMaterial("M_Arena_GlowWarm", new Color(1f, 0.55f, 0.2f), 0.3f, 0f, new Color(1f, 0.45f, 0.1f));
            _glowCool = MakeMaterial("M_Arena_GlowCool", new Color(0.3f, 0.8f, 1f), 0.3f, 0f, new Color(0.1f, 0.6f, 1f));
            _playerMat = MakeMaterial("M_Player", new Color(0.25f, 0.45f, 0.85f), 0.3f, 0.1f);
            _enemyMat = MakeMaterial("M_Enemy", new Color(0.75f, 0.2f, 0.2f), 0.2f, 0f);
            _swordMat = MakeMaterial("M_Sword", new Color(0.80f, 0.82f, 0.86f), 0.75f, 0.85f);
            _gunMat = MakeMaterial("M_Gun", new Color(0.15f, 0.15f, 0.17f), 0.5f, 0.6f);
            _barkMat = MakeMaterial("M_TreeBark", new Color(0.25f, 0.18f, 0.12f), 0.05f, 0f);
            _leafMat = MakeMaterial("M_TreeLeaves", new Color(0.16f, 0.32f, 0.18f), 0.05f, 0f);
            _rockMat = MakeMaterial("M_Rock", new Color(0.30f, 0.30f, 0.30f), 0.08f, 0f);
        }

        private static Material MakeMaterial(string fileName, Color color, float smoothness, float metallic, Color? emission = null)
        {
            string path = MaterialFolder + "/" + fileName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                Shader standard = Shader.Find("Standard");
                material = new Material(standard);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_Color", color);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject BuildBox(string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            return BuildPrimitive(PrimitiveType.Cube, name, parent, position, size, rotation, material);
        }

        private static GameObject BuildCylinder(string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            return BuildPrimitive(PrimitiveType.Cylinder, name, parent, position, size, rotation, material);
        }

        private static GameObject BuildSphere(string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            return BuildPrimitive(PrimitiveType.Sphere, name, parent, position, size, rotation, material);
        }

        private static GameObject BuildCapsule(string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            return BuildPrimitive(PrimitiveType.Capsule, name, parent, position, size, rotation, material);
        }

        private static GameObject BuildPrimitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.layer = _layerEnvironment;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return go;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }
        }

        private static GameObject CreateEmpty(string name, Transform parent, Vector3? localPosition = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (localPosition.HasValue)
            {
                go.transform.localPosition = localPosition.Value;
            }
            return go;
        }

        // ------------------------------------------------------------------
        // UI helpers
        // ------------------------------------------------------------------

        private static Font GetFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return font;
        }

        private static RectTransform NewUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static Image AddImage(RectTransform rt, Color color)
        {
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text AddText(RectTransform rt, string text, int fontSize, TextAnchor anchor, Color color, Font font)
        {
            Text label = rt.gameObject.AddComponent<Text>();
            label.text = text;
            label.font = font;
            label.fontSize = fontSize;
            label.alignment = anchor;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }

        private static void SetStretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        // ------------------------------------------------------------------
        // Serialized property helpers (keeps runtime scripts encapsulated)
        // ------------------------------------------------------------------

        private static void SetProp(Object target, string propertyName, System.Action<SerializedProperty> apply)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(propertyName);

            if (property == null)
            {
                Debug.LogError("[ArenaBuilder] Serialized field '" + propertyName + "' not found on " + target.GetType().Name);
                return;
            }

            apply(property);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRef(Object target, string propertyName, Object value)
        {
            SetProp(target, propertyName, p => p.objectReferenceValue = value);
        }

        private static void SetInt(Object target, string propertyName, int value)
        {
            SetProp(target, propertyName, p => p.intValue = value);
        }

        private static void SetFloat(Object target, string propertyName, float value)
        {
            SetProp(target, propertyName, p => p.floatValue = value);
        }

        private static void SetString(Object target, string propertyName, string value)
        {
            SetProp(target, propertyName, p => p.stringValue = value);
        }

        private static void SetRefArray(Object target, string propertyName, Object[] values)
        {
            SetProp(target, propertyName, p =>
            {
                p.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                {
                    p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                }
            });
        }
    }
}
