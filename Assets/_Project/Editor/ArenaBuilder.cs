using System.Collections.Generic;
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
    /// Generates the fortress, surrounding landscape, NavMesh, player, enemies and HUD.
    /// Run from the menu "Adaptive Arena > Build Phase 1 Arena Scene", or in
    /// batch mode via the method <see cref="BuildArenaBatch"/>.
    /// </summary>
    public static class ArenaBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
        private const string MaterialFolder = "Assets/_Project/Materials";
        private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string PlayerVisualPath = "Assets/_Project/Prefabs/Characters/PlayerVisual.prefab";
        private const string EnemyVisualPath = "Assets/_Project/Prefabs/Characters/EnemyVisual.prefab";
        private const string EnvironmentKitPath = "Assets/_Project/Data/EnvironmentKit.asset";

        private static int _layerPlayer;
        private static int _layerEnemy;
        private static int _layerEnvironment;
        private static int _playerMask;
        private static int _enemyMask;
        private static int _environmentMask;
        private static int _rangedMask;

        // Cached materials
        private static Material _brassMat;
        private static Material _crimsonMat;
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
        private static Material _ruinTowerMat;

        private static EnvironmentKit _environmentKit;
        private static bool _environmentKitLoaded;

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

            // Inspector-edited wave configuration survives a scene rebuild.
            WaveDefinition[] preservedWaves = CaptureWaveConfiguration();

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

            // --- Enemy prefab + Phase 2 wave systems ---
            GameObject enemyPrefab = BuildEnemyPrefab();
            EnemySpawner spawner = BuildEnemySpawner(leftSpawn.transform, rightSpawn.transform, enemyPrefab, waypoints, player.transform);

            // --- HUD + managers ---
            HUDController hud = BuildHud(player, camera);
            WaveManager waveManager = BuildWaveManager(
                player, spawner, playerSpawn.transform, camera, hud, preservedWaves);
            BuildGameManager(player, waveManager);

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
            BuildRuinWallFacades(t);
            BuildCornerTowers(t);
            BuildCentralCover(t);
            BuildPillars(t);
            BuildRocksAndTrees(t);
            BuildEnvironmentDetails(t);
            BuildHighlands(t);
            BuildGateLights();

            return arena;
        }

        private static void BuildHighlands(Transform arena)
        {
            Transform backdrop = CreateEmpty("Highlands", arena).transform;
            backdrop.gameObject.layer = _layerEnvironment;
            new HighlandLandscape().Build(backdrop, ScenicMaterial("M_Highland", "Highland Facets"));

            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null) return;
            var random = new System.Random(520);
            for (int i = 0; i < 132; i++)
            {
                float angle = 2 * Mathf.PI * i / 132;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float wallRadius = 36 / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.z));
                Vector3 position = direction * (wallRadius + random.Next(0, 14));
                GameObject pine = FindPrefab(kit.trees, "PineTree_" + random.Next(1, 6));
                float size = random.Next(23, 51) / 10f;
                BuildEnvironmentPrefab("Forest_" + i, backdrop, position, Quaternion.Euler(0, i * 71, 0),
                    new Vector3(size * .78f, size, size * .78f), pine, false);
            }

            // Four stretches of broken battlements with raised walks behind the existing walls.
            for (int side = 0; side < 4; side++)
            {
                Transform wall = CreateEmpty("Rampart_" + side, backdrop).transform;
                wall.localRotation = Quaternion.Euler(0, 90 * side, 0);
                for (int bay = -7; bay <= 7; bay++)
                {
                    if (Mathf.Abs(bay) <= 1 && side != 2) continue;
                    float x = bay * 4;
                    float height = random.Next(8, 19) * .1f;
                    GameObject crest = FindPrefab(kit.ruinWalls, random.Next(3) == 0 ? "Wall_Broken" : "Wall_Half");
                    GameObject segment = BuildEnvironmentPrefab("Parapet_" + bay, wall,
                        new Vector3(x, 3.85f, 32.3f), Quaternion.identity,
                        new Vector3(2f, height, 2.4f), crest, false);
                    ApplyMaterial(segment, _stoneMat);
                    if (bay % 2 != 0) continue;
                    BuildEnvironmentPrefab("Buttress_" + bay, wall, new Vector3(x, 0, 31.55f),
                        Quaternion.Euler(0,180,0), new Vector3(1.6f,1.25f,1.5f),
                        FindPrefab(kit.ruinWalls, "Support_Tall"), false);
                    if (Mathf.Abs(bay) == 4)
                    {
                        BuildEnvironmentPrefab("Banner_" + bay, wall, new Vector3(x, 4.8f, 30.88f),
                            Quaternion.Euler(0,180,0), new Vector3(1.5f,1.6f,1.5f),
                            FindPrefab(kit.props, "Flag_Wall2"), false);
                    }
                }
            }

            Transform gate = CreateEmpty("Citadel", arena).transform;
            BuildEnvironmentPrefab("OakDoors", gate, new Vector3(0,0,32.28f), Quaternion.Euler(0,180,0),
                new Vector3(2.82f,2.45f,2), FindPrefab(kit.ruinWalls, "Doors_GothicArch_Covered"), true);
            foreach (int sign in new[] { -1, 1 })
            {
                BuildStoneTower(kit, gate, "GateTower_" + sign, new Vector3(5.7f * sign, 0, 32.8f),
                    Quaternion.identity, 4.45f);
                GameObject roof = BuildEnvironmentPrefab("Spire_" + sign, gate,
                    new Vector3(5.7f * sign, 12.28f, 32.8f), Quaternion.identity,
                    Vector3.one * 4.6f, FindPrefab(kit.brokenTowers,"tower-square-top-roof-high"), false);
                ApplyMaterial(roof, _gateMat);
                GameObject standard = BuildEnvironmentPrefab("Standard_" + sign, gate, new Vector3(5.7f * sign, 9.35f, 30.48f),
                    Quaternion.Euler(0,180,0), new Vector3(2.45f,2.12f,2.4f),
                    FindPrefab(kit.props,"Flag_Wall2"), false);
                ApplyMaterial(standard, _crimsonMat);
                BuildEnvironmentPrefab("Guardian_" + sign, gate, new Vector3(8.9f * sign, 0, 27.7f),
                    Quaternion.Euler(0,180 + 19 * sign,0), Vector3.one * 1.17f,
                    FindPrefab(kit.pillars,"Statue_Stag"), true);
            }
            BuildEnvironmentPrefab("Crown", gate, new Vector3(0,7.5f,32), Quaternion.Euler(0,180,0),
                new Vector3(2f,1.02f,1.85f), FindPrefab(kit.arches,"Wall_ArchRound_Broken"), false);
            BuildOrchard(arena, kit, random);
            BuildFirePits(arena, kit);
            BuildGraveyard(arena, kit);
            BuildArcades(arena, kit);
        }

        private static void BuildArcades(Transform arena, EnvironmentKit kit)
        {
            Transform cloister = CreateEmpty("Cloister", arena).transform;
            for (int i = 0; i < 4; i++)
            {
                int side = i < 2 ? -1 : 1;
                int end = i % 2 == 0 ? -1 : 1;
                Vector3 centre = new Vector3(22 * side, 0, 15 * end);
                Quaternion facing = Quaternion.Euler(0, -side * 78, 0);
                BuildEnvironmentPrefab("Arcade_" + i, cloister, centre, facing,
                    new Vector3(1.65f,1.43f,2.6f), FindPrefab(kit.arches,
                        i % 3 == 0 ? "Wall_ArchRound_Broken" : "Wall_ArchRound"), true);
                BuildEnvironmentPrefab("ArcadePier_" + i, cloister,
                    centre + facing * Vector3.right * 3.26f, facing, new Vector3(2,1.65f,2),
                    FindPrefab(kit.pillars,"Column_Square"), true);
            }
        }

        private static void BuildFirePits(Transform parent, EnvironmentKit kit)
        {
            Material fire = ScenicMaterial("M_Embers", "Embers");
            Material glow = ScenicMaterial("M_FireGlow", "Fire Glow");
            Transform lamps = CreateEmpty("Watchfires", parent).transform;

            void Brazier(float x, float z, float scale)
            {
                Vector3 centre = new Vector3(x, 0, z);
                Transform stand = CreateEmpty("Mashal", lamps, centre).transform;
                stand.localScale = Vector3.one * scale;
                BuildEnvironmentPrefab("Pedestal", stand, Vector3.zero, Quaternion.identity,
                    new Vector3(1.65f,.72f,1.65f), FindPrefab(kit.pillars,"Column_Round_Short"), true);
                BuildEnvironmentPrefab("Basket", stand, Vector3.up * 1.25f, Quaternion.identity,
                    Vector3.one * 2.5f, FindPrefab(kit.props,"fire-basket"), false);
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 position = new Vector3(.23f*i, i == 0 ? 2.04f : 1.9f, .10f*i);
                    GameObject flame = BuildSphere("Flame", stand, position,
                        new Vector3(.65f, i == 0 ? 1.37f : .92f,.62f),Quaternion.identity,fire);
                    RemoveCollider(flame);
                    flame.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                GameObject halo = BuildPrimitive(PrimitiveType.Quad, "Glow", stand, Vector3.up * 2.05f,
                    Vector3.one * 3.4f, Quaternion.identity, glow);
                RemoveCollider(halo);
                halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Light point = CreateEmpty("Firelight", stand, Vector3.up * 2.24f).AddComponent<Light>();
                point.type = LightType.Point;
                point.color = new Color(1f,.52f,.19f);
                point.range = 6.7f * scale;
                point.intensity = 3f;
                point.shadows = LightShadows.None;
            }

            foreach (int side in new[] { -1, 1 })
            {
                foreach (int end in new[] { -1, 1 })
                {
                    Brazier(side * 3.85f, end * 23, .92f);
                    Brazier(side * 5.25f, end * 10.8f, .8f);
                    Brazier(side * 17, end * 3.9f, .86f);
                    Brazier(side * 28.6f, end * 5.7f, 1f);
                    Brazier(side * 23.5f, end * 17, .85f);
                }
                Brazier(side * 4.78f, 28.95f, 1.12f);
                Vector3 crest = new Vector3(side * 5.7f, 7.11f, 30.11f);
                GameObject emblem = BuildBox("SunCrest",parent,crest, new Vector3(.97f,.97f,.055f),
                    Quaternion.Euler(0,0,45), _brassMat);
                RemoveCollider(emblem);
                GameObject inset = BuildBox("CrestInset",parent,crest - Vector3.forward * .05f,
                    new Vector3(.61f,.61f,.05f), Quaternion.Euler(0,0,45), _crimsonMat);
                RemoveCollider(inset);
            }
        }

        private static void BuildGraveyard(Transform arena, EnvironmentKit kit)
        {
            Transform ruins = CreateEmpty("Ruined Abbey", arena).transform;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 centre = new Vector3(26.6f * side,0,23);
                Quaternion facing = Quaternion.Euler(0, 27 * side, 0);
                BuildEnvironmentPrefab("Broken Transept", ruins, centre, facing,
                    new Vector3(1.72f,2.34f,2.2f), FindPrefab(kit.arches,"Wall_ArchRound_Broken"),true);
                BuildEnvironmentPrefab("Yew", ruins, centre + new Vector3(-1.9f*side,0,2.1f),
                    Quaternion.Euler(0,49*side,0),Vector3.one*3.7f,FindPrefab(kit.trees,"DeadTree_3"), false);
                for (int i=0; i<6; i++)
                {
                    Vector3 offset = new Vector3(side * (i%3-1)*1.68f, -.04f, -2.2f - (i/3)*1.6f);
                    BuildEnvironmentPrefab("Tombstone", ruins, centre + facing * offset,
                        Quaternion.Euler(0,180+side*(17+i*7),i%2==0?7:-5),Vector3.one*(1.4f+.11f*i),
                        FindPrefab(kit.rubble,i%3==1?"gravestone-broken":"gravestone-cross-large"),true);
                }
                CreatePointLight("Crypt Light", centre + Vector3.up * 1.3f, new Color(.13f,.84f,1f), 7, 2.3f);
            }
        }

        private static void BuildOrchard(Transform arena, EnvironmentKit kit, System.Random random)
        {
            Transform root = CreateEmpty("Orchard", arena).transform;
            Vector3[] groves =
            {
                new Vector3(-10,0,-20), new Vector3(11,0,-16), new Vector3(-15,0,7),
                new Vector3(15,0,16), new Vector3(-23,0,-26), new Vector3(22,0,24),
                new Vector3(-17,0,26), new Vector3(24,0,-7)
            };
            for (int i = 0; i < groves.Length; i++)
            {
                GameObject tree = FindPrefab(kit.trees, i % 3 == 0 ? "DeadTree_3" : "CommonTree_Autumn_" + (i % 5 + 1));
                GameObject instance = BuildEnvironmentPrefab("Grove_" + i, root, groves[i],
                    Quaternion.Euler(0, i * 118, 0), Vector3.one * (i % 3 == 0 ? 3.35f : 2.8f), tree, false);
                CapsuleCollider trunk = instance.AddComponent<CapsuleCollider>();
                trunk.center = new Vector3(0,.72f,0);
                trunk.radius = .16f;
                trunk.height = 1.5f;
                for (int j = 0; j < 8; j++)
                {
                    Vector3 offset = Quaternion.Euler(0,j*137,0) * Vector3.forward * random.Next(6,26) * .1f;
                    GameObject shrub = FindPrefab(kit.bushes, j % 3 == 0 ? "Flowers" : "Bush_" + random.Next(1,3));
                    BuildEnvironmentPrefab("Understory_" + j, root, groves[i] + offset,
                        Quaternion.Euler(0,j*79,0), Vector3.one * random.Next(4,11) * .1f, shrub, false);
                }
            }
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
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                return;
            }

            GameObject arch = FindPrefab(kit.arches, "Wall_ArchGothic");
            if (arch == null)
            {
                arch = FindPrefab(kit.arches, "Wall_ArchRound");
            }
            BuildEnvironmentPrefab("Gate_North_RuinArch", parent,
                new Vector3(0f, 0f, 31.78f), Quaternion.Euler(0f, 180f, 0f),
                new Vector3(2.0f, 1.9f, 2.0f), arch, true);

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

            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                return;
            }

            GameObject arch = FindPrefab(kit.arches, "Arch_Gothic");
            if (arch == null)
            {
                arch = FindPrefab(kit.arches, "Arch_Round");
            }
            if (arch != null)
            {
                Quaternion rotation = Quaternion.Euler(0f, side < 0f ? 90f : -90f, 0f);
                BuildEnvironmentPrefab("SpawnAlcove_" + label + "_RuinArch", parent,
                    new Vector3(side * 32.12f, 0f, 0f), rotation,
                    new Vector3(1.8f, 1.05f, 1.0f), arch, false);
            }
        }

        private static void BuildCentralCover(Transform parent)
        {
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                BuildBox("Cover_NE", parent, new Vector3(8f, 1f, 8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
                BuildBox("Cover_NW", parent, new Vector3(-8f, 1f, 8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
                BuildBox("Cover_SE", parent, new Vector3(8f, 1f, -8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
                BuildBox("Cover_SW", parent, new Vector3(-8f, 1f, -8f), new Vector3(3f, 2f, 3f), Quaternion.identity, _mossMat);
                BuildBox("Cover_RuinWall_L", parent, new Vector3(-11f, 0.75f, 0f), new Vector3(2f, 1.5f, 6f), Quaternion.identity, _wallMat);
                BuildBox("Cover_RuinWall_R", parent, new Vector3(11f, 0.75f, 0f), new Vector3(2f, 1.5f, 6f), Quaternion.identity, _wallMat);
                BuildBox("Cover_Mid_NE", parent, new Vector3(20f, 1f, 20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
                BuildBox("Cover_Mid_NW", parent, new Vector3(-20f, 1f, 20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
                BuildBox("Cover_Mid_SE", parent, new Vector3(20f, 1f, -20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
                BuildBox("Cover_Mid_SW", parent, new Vector3(-20f, 1f, -20f), new Vector3(3f, 2f, 3f), Quaternion.identity, _stoneMat);
                return;
            }

            Transform root = CreateEmpty("RuinCover", parent).transform;
            BuildCoverCluster(root, kit, "Cover_NE", new Vector3(8f, 0f, 8f), 0f);
            BuildCoverCluster(root, kit, "Cover_NW", new Vector3(-8f, 0f, 8f), 90f);
            BuildCoverCluster(root, kit, "Cover_SE", new Vector3(8f, 0f, -8f), -90f);
            BuildCoverCluster(root, kit, "Cover_SW", new Vector3(-8f, 0f, -8f), 180f);

            BuildRuinWallCover(root, kit, "Cover_RuinWall_L", new Vector3(-11f, 0f, 0f), 0f);
            BuildRuinWallCover(root, kit, "Cover_RuinWall_R", new Vector3(11f, 0f, 0f), 0f);

            BuildMidCover(root, kit, "Cover_Mid_NE", new Vector3(20f, 0f, 20f), 45f);
            BuildMidCover(root, kit, "Cover_Mid_NW", new Vector3(-20f, 0f, 20f), -45f);
            BuildMidCover(root, kit, "Cover_Mid_SE", new Vector3(20f, 0f, -20f), 135f);
            BuildMidCover(root, kit, "Cover_Mid_SW", new Vector3(-20f, 0f, -20f), -135f);
        }

        private static void BuildCoverCluster(Transform parent, EnvironmentKit kit, string name, Vector3 position, float yRotation)
        {
            GameObject cluster = CreateEmpty(name, parent, position);
            cluster.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);

            GameObject wallA = FindPrefab(kit.ruinWalls, "Wall_Broken");
            if (wallA == null) wallA = FindPrefab(kit.ruinWalls, "Wall");
            GameObject wallB = FindPrefab(kit.ruinWalls, "Wall_Overgrown");
            if (wallB == null) wallB = wallA;

            BuildEnvironmentPrefab(name + "_WallA", cluster.transform, new Vector3(-0.9f, 0f, 0f),
                Quaternion.identity, new Vector3(1.2f, 1.0f, 1.2f), wallA, true);
            BuildEnvironmentPrefab(name + "_WallB", cluster.transform, new Vector3(0f, 0f, 0.9f),
                Quaternion.Euler(0f, 90f, 0f), new Vector3(1.2f, 1.0f, 1.2f), wallB, true);

            GameObject rock = FindPrefab(kit.rocks, "Rock_7");
            BuildEnvironmentPrefab(name + "_Rock", cluster.transform, new Vector3(0.9f, 0f, -0.8f),
                Quaternion.Euler(0f, 35f, 0f), new Vector3(1.1f, 0.9f, 1.1f), rock, true);

            GameObject rubble = FindPrefab(kit.rubble, "Bricks");
            BuildEnvironmentPrefab(name + "_Rubble", cluster.transform, new Vector3(0.8f, 0f, 1.3f),
                Quaternion.Euler(0f, 15f, 0f), new Vector3(0.7f, 0.7f, 0.7f), rubble, false);
        }

        private static void BuildRuinWallCover(Transform parent, EnvironmentKit kit, string name, Vector3 position, float yRotation)
        {
            GameObject cluster = CreateEmpty(name, parent, position);
            cluster.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);

            string[] pieces = { "Wall_Broken", "Wall", "Wall_Overgrown" };
            for (int i = 0; i < pieces.Length; i++)
            {
                GameObject prefab = FindPrefab(kit.ruinWalls, pieces[i]);
                if (prefab == null) prefab = FindPrefab(kit.ruinWalls, "Wall");
                BuildEnvironmentPrefab(name + "_Seg" + (i + 1), cluster.transform,
                    new Vector3(0f, 0f, -2f + i * 2f), Quaternion.Euler(0f, 90f, 0f),
                    new Vector3(1f, 0.75f, 1.1f), prefab, true);
            }

            GameObject rubble = FindPrefab(kit.rubble, "Bricks");
            BuildEnvironmentPrefab(name + "_Rubble", cluster.transform, new Vector3(1.2f, 0f, 2.2f),
                Quaternion.Euler(0f, 40f, 0f), new Vector3(1.1f, 0.9f, 1.1f), rubble, false);
        }

        private static void BuildMidCover(Transform parent, EnvironmentKit kit, string name, Vector3 position, float yRotation)
        {
            GameObject cluster = CreateEmpty(name, parent, position);
            cluster.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);

            GameObject wall = FindPrefab(kit.ruinWalls, "Wall_Broken");
            if (wall == null) wall = FindPrefab(kit.ruinWalls, "Wall");
            BuildEnvironmentPrefab(name + "_Wall", cluster.transform, Vector3.zero,
                Quaternion.identity, new Vector3(1.2f, 1.0f, 1.0f), wall, true);

            GameObject rock = FindPrefab(kit.rocks, "Rock_7");
            BuildEnvironmentPrefab(name + "_Rock", cluster.transform, new Vector3(1.1f, 0f, -1.0f),
                Quaternion.Euler(0f, 30f, 0f), new Vector3(1.35f, 1.0f, 1.3f), rock, true);

            GameObject rubble = FindPrefab(kit.rubble, "Bricks");
            BuildEnvironmentPrefab(name + "_Rubble", cluster.transform, new Vector3(-1.2f, 0f, 1.0f),
                Quaternion.Euler(0f, 15f, 0f), new Vector3(0.8f, 0.7f, 0.8f), rubble, false);
        }

        private static void BuildPillars(Transform parent)
        {
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                BuildCylinder("Pillar_1", parent, new Vector3(-20f, 1.5f, 12f), new Vector3(1.6f, 1.5f, 1.6f), Quaternion.Euler(0f, 20f, 0f), _mossMat);
                BuildCylinder("Pillar_2", parent, new Vector3(20f, 2f, -12f), new Vector3(1.8f, 2f, 1.8f), Quaternion.Euler(0f, 0f, 4f), _mossMat);
                BuildCylinder("Pillar_3", parent, new Vector3(-14f, 1.1f, 20f), new Vector3(1.4f, 1.1f, 1.4f), Quaternion.Euler(6f, 0f, 8f), _stoneMat);
                BuildCylinder("Pillar_4", parent, new Vector3(14f, 2.5f, -20f), new Vector3(1.8f, 2.5f, 1.8f), Quaternion.Euler(0f, 0f, -5f), _mossMat);
                BuildCylinder("Pillar_5", parent, new Vector3(-24f, 0.8f, -18f), new Vector3(1.4f, 0.8f, 1.4f), Quaternion.Euler(10f, 0f, 0f), _stoneMat);
                BuildCylinder("Pillar_6", parent, new Vector3(24f, 1.3f, 6f), new Vector3(1.5f, 1.3f, 1.5f), Quaternion.Euler(0f, 30f, 5f), _mossMat);
                BuildCylinder("Pillar_Fallen", parent, new Vector3(18f, 0.5f, 18f), new Vector3(1.2f, 2f, 1.2f), Quaternion.Euler(0f, 0f, 90f), _stoneMat);
                return;
            }

            GameObject round = FindPrefab(kit.pillars, "Column_Round");
            GameObject square = FindPrefab(kit.pillars, "Column_Square");
            if (round == null) round = square;
            if (square == null) square = round;
            if (round == null)
            {
                return;
            }

            Transform root = CreateEmpty("RuinPillars", parent).transform;
            BuildEnvironmentPrefab("Pillar_1", root, new Vector3(-20f, 0f, 12f), Quaternion.Euler(0f, 20f, 0f), new Vector3(1.8f, 0.75f, 1.8f), round, true);
            BuildEnvironmentPrefab("Pillar_2", root, new Vector3(20f, 0f, -12f), Quaternion.Euler(0f, 0f, 4f), new Vector3(1.8f, 1.0f, 1.8f), round, true);
            BuildEnvironmentPrefab("Pillar_3", root, new Vector3(-14f, 0f, 20f), Quaternion.Euler(6f, 0f, 8f), new Vector3(1.5f, 0.55f, 1.5f), square, true);
            BuildEnvironmentPrefab("Pillar_4", root, new Vector3(14f, 0f, -20f), Quaternion.Euler(0f, 0f, -5f), new Vector3(1.9f, 1.25f, 1.9f), round, true);
            BuildEnvironmentPrefab("Pillar_5", root, new Vector3(-24f, 0f, -18f), Quaternion.Euler(10f, 0f, 0f), new Vector3(1.6f, 0.65f, 1.6f), square, true);
            BuildEnvironmentPrefab("Pillar_6", root, new Vector3(24f, 0f, 6f), Quaternion.Euler(0f, 30f, 5f), new Vector3(1.6f, 0.65f, 1.6f), round, true);
            BuildEnvironmentPrefab("Pillar_Fallen", root, new Vector3(18f, 0.59f, 18f), Quaternion.Euler(0f, 20f, 90f), new Vector3(1.8f, 1.0f, 1.8f), round, true);

            GameObject shortColumn = FindPrefab(kit.pillars, "Column_Round_Short");
            if (shortColumn != null)
            {
                BuildEnvironmentPrefab("Pillar_Stump_1", root, new Vector3(-9f, 0f, -12f), Quaternion.Euler(0f, 15f, 8f), new Vector3(1.4f, 1.0f, 1.4f), shortColumn, true);
                BuildEnvironmentPrefab("Pillar_Stump_2", root, new Vector3(9f, 0f, 12f), Quaternion.Euler(0f, -12f, -6f), new Vector3(1.4f, 1.0f, 1.4f), shortColumn, true);
            }
        }

        private static void BuildRocksAndTrees(Transform parent)
        {
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                BuildSphere("Rock_1", parent, new Vector3(-26f, 0.7f, 24f), new Vector3(2.4f, 1.4f, 1.9f), Quaternion.Euler(0f, 25f, 0f), _rockMat);
                BuildSphere("Rock_2", parent, new Vector3(26f, 0.6f, 23f), new Vector3(2f, 1.2f, 2.2f), Quaternion.Euler(0f, -15f, 0f), _rockMat);
                BuildSphere("Rock_3", parent, new Vector3(-24f, 0.6f, -26f), new Vector3(2.1f, 1.1f, 1.7f), Quaternion.Euler(0f, 40f, 0f), _rockMat);
                BuildSphere("Rock_4", parent, new Vector3(24f, 0.5f, -24f), new Vector3(1.8f, 1f, 1.9f), Quaternion.Euler(0f, -30f, 0f), _rockMat);
                BuildSphere("Rock_5", parent, new Vector3(0f, 0.4f, 22f), new Vector3(1.4f, 0.8f, 1.3f), Quaternion.identity, _rockMat);
                BuildSphere("Rock_6", parent, new Vector3(-28f, 0.5f, 6f), new Vector3(1.6f, 0.9f, 1.5f), Quaternion.Euler(0f, 20f, 0f), _rockMat);
                BuildSphere("Rock_7", parent, new Vector3(28f, 0.5f, -6f), new Vector3(1.7f, 0.9f, 1.6f), Quaternion.Euler(0f, -20f, 0f), _rockMat);
                BuildTree("Tree_1", parent, new Vector3(-24f, 0f, 10f), 1f);
                BuildTree("Tree_2", parent, new Vector3(24f, 0f, 10f), 1.1f);
                BuildTree("Tree_3", parent, new Vector3(-24f, 0f, -10f), 0.9f);
                BuildTree("Tree_4", parent, new Vector3(24f, 0f, -10f), 1f);
                BuildTree("Tree_5", parent, new Vector3(-18f, 0f, 26f), 0.85f);
                BuildTree("Tree_6", parent, new Vector3(18f, 0f, 26f), 0.95f);
                BuildRoot("Root_1", parent, new Vector3(-22f, 0f, 11f), 20f);
                BuildRoot("Root_2", parent, new Vector3(22f, 0f, -11f), -35f);
                return;
            }

            Transform root = CreateEmpty("Nature", parent).transform;

            GameObject rock7 = FindPrefab(kit.rocks, "Rock_7");
            GameObject moss4 = FindPrefab(kit.rocks, "Rock_Moss_4");
            GameObject rock6 = FindPrefab(kit.rocks, "Rock_6");
            GameObject moss2 = FindPrefab(kit.rocks, "Rock_Moss_2");
            GameObject rock1 = FindPrefab(kit.rocks, "Rock_1");
            GameObject moss6 = FindPrefab(kit.rocks, "Rock_Moss_6");

            BuildEnvironmentPrefab("Rock_1", root, new Vector3(-26f, 0f, 24f), Quaternion.Euler(0f, 25f, 0f), new Vector3(2.8f, 1.7f, 1.8f), rock7, true);
            BuildEnvironmentPrefab("Rock_2", root, new Vector3(26f, 0f, 23f), Quaternion.Euler(0f, -15f, 0f), new Vector3(2.8f, 1.5f, 2.0f), moss4, true);
            BuildEnvironmentPrefab("Rock_3", root, new Vector3(-24f, 0f, -26f), Quaternion.Euler(0f, 40f, 0f), new Vector3(2.4f, 1.4f, 1.6f), rock6, true);
            BuildEnvironmentPrefab("Rock_4", root, new Vector3(24f, 0f, -24f), Quaternion.Euler(0f, -30f, 0f), new Vector3(2.2f, 1.3f, 1.7f), rock7, true);
            BuildEnvironmentPrefab("Rock_5", root, new Vector3(6.1f, 0f, 22f), Quaternion.identity, new Vector3(2.3f, 1.2f, 2.0f), moss2, true);
            BuildEnvironmentPrefab("Rock_6", root, new Vector3(-28f, 0f, 6f), Quaternion.Euler(0f, 20f, 0f), new Vector3(3.0f, 1.1f, 2.8f), rock1, true);
            BuildEnvironmentPrefab("Rock_7", root, new Vector3(28f, 0f, -6f), Quaternion.Euler(0f, -20f, 0f), new Vector3(2.0f, 1.2f, 1.6f), moss6, true);

            BuildEnvironmentPrefab("Rock_8", root, new Vector3(-30f, 0f, -4f), Quaternion.Euler(0f, 55f, 0f), new Vector3(1.6f, 1.0f, 1.5f), moss4, true);
            BuildEnvironmentPrefab("Rock_9", root, new Vector3(30f, 0f, 4f), Quaternion.Euler(0f, -55f, 0f), new Vector3(1.6f, 1.0f, 1.5f), rock6, true);
            BuildEnvironmentPrefab("Rock_10", root, new Vector3(-20f, 0f, 29f), Quaternion.Euler(0f, 10f, 0f), new Vector3(1.4f, 0.9f, 1.3f), moss2, true);
            BuildEnvironmentPrefab("Rock_11", root, new Vector3(20f, 0f, -29f), Quaternion.Euler(0f, -10f, 0f), new Vector3(1.4f, 0.9f, 1.3f), rock1, true);

            GameObject birch5 = FindPrefab(kit.trees, "BirchTree_5");
            GameObject birch3 = FindPrefab(kit.trees, "BirchTree_3");
            GameObject pine2 = FindPrefab(kit.trees, "PineTree_2");
            GameObject dead5 = FindPrefab(kit.trees, "BirchTree_Dead_5");

            BuildEnvironmentPrefab("Tree_1", root, new Vector3(-24f, 0f, 10f), Quaternion.Euler(0f, 15f, 0f), new Vector3(1.35f, 1.35f, 1.35f), birch5, true);
            BuildEnvironmentPrefab("Tree_2", root, new Vector3(24f, 0f, 10f), Quaternion.Euler(0f, -25f, 0f), new Vector3(1.55f, 1.55f, 1.55f), birch3, true);
            BuildEnvironmentPrefab("Tree_3", root, new Vector3(-24f, 0f, -10f), Quaternion.Euler(0f, 40f, 0f), new Vector3(1.8f, 1.8f, 1.8f), pine2, true);
            BuildEnvironmentPrefab("Tree_4", root, new Vector3(24f, 0f, -10f), Quaternion.Euler(0f, -10f, 0f), new Vector3(1.45f, 1.45f, 1.45f), birch5, true);
            BuildEnvironmentPrefab("Tree_5", root, new Vector3(-18f, 0f, 26f), Quaternion.Euler(0f, 20f, 0f), new Vector3(1.5f, 1.5f, 1.5f), dead5, true);
            BuildEnvironmentPrefab("Tree_6", root, new Vector3(18f, 0f, 26f), Quaternion.Euler(0f, -30f, 0f), new Vector3(1.3f, 1.3f, 1.3f), birch3, true);
            BuildEnvironmentPrefab("Tree_Dead_1", root, new Vector3(-30f, 0f, 26f), Quaternion.Euler(0f, 65f, 0f), new Vector3(1.6f, 1.6f, 1.6f), dead5, true);
            BuildEnvironmentPrefab("Tree_Dead_2", root, new Vector3(30f, 0f, -26f), Quaternion.Euler(0f, -65f, 0f), new Vector3(1.6f, 1.6f, 1.6f), dead5, true);

            AddUnderbrush(root, kit);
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

        private static void BuildRuinWallFacades(Transform parent)
        {
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                return;
            }

            Transform root = CreateEmpty("RuinWallFacades", parent).transform;
            string[] pieces = { "Wall", "Wall_Overgrown", "Wall", "Window_Bars", "Wall_Overgrown", "Wall" };

            for (int i = 0; i < 16; i++)
            {
                float x = -30f + i * 4f;
                BuildWallFacade(kit, root, "Facade_South_" + (i + 1),
                    new Vector3(x, 0f, -31.86f), Quaternion.identity,
                    pieces[i % pieces.Length], i);
            }

            for (int i = 0; i < 7; i++)
            {
                float x = -30f + i * 4f;
                BuildWallFacade(kit, root, "Facade_North_L_" + (i + 1),
                    new Vector3(x, 0f, 31.86f), Quaternion.Euler(0f, 180f, 0f),
                    pieces[(i + 2) % pieces.Length], i);

                float xr = 6f + i * 4f;
                BuildWallFacade(kit, root, "Facade_North_R_" + (i + 1),
                    new Vector3(xr, 0f, 31.86f), Quaternion.Euler(0f, 180f, 0f),
                    pieces[(i + 4) % pieces.Length], i + 1);
            }

            for (int i = 0; i < 7; i++)
            {
                float z = -30f + i * 4f;
                BuildWallFacade(kit, root, "Facade_West_S_" + (i + 1),
                    new Vector3(-31.86f, 0f, z), Quaternion.Euler(0f, 90f, 0f),
                    pieces[(i + 1) % pieces.Length], i);

                float zn = 6f + i * 4f;
                BuildWallFacade(kit, root, "Facade_West_N_" + (i + 1),
                    new Vector3(-31.86f, 0f, zn), Quaternion.Euler(0f, 90f, 0f),
                    pieces[(i + 3) % pieces.Length], i + 1);

                BuildWallFacade(kit, root, "Facade_East_S_" + (i + 1),
                    new Vector3(31.86f, 0f, z), Quaternion.Euler(0f, -90f, 0f),
                    pieces[(i + 5) % pieces.Length], i);

                BuildWallFacade(kit, root, "Facade_East_N_" + (i + 1),
                    new Vector3(31.86f, 0f, zn), Quaternion.Euler(0f, -90f, 0f),
                    pieces[(i + 2) % pieces.Length], i + 1);
            }
        }

        private static void BuildWallFacade(EnvironmentKit kit, Transform parent, string name,
            Vector3 position, Quaternion rotation, string pieceName, int index)
        {
            GameObject prefab = FindPrefab(kit.ruinWalls, pieceName);
            if (prefab == null)
            {
                prefab = FindPrefab(kit.ruinWalls, "Wall");
            }
            if (prefab == null)
            {
                return;
            }

            float heightScale = (index % 5 == 0) ? 2.08f : 2.0f;
            BuildEnvironmentPrefab(name, parent, position, rotation,
                new Vector3(2f, heightScale, 1f), prefab, false);
        }

        private static void BuildCornerTowers(Transform parent)
        {
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                return;
            }

            Transform root = CreateEmpty("CornerTowers", parent).transform;
            Vector3[] positions =
            {
                new Vector3(-31.4f, 0f, -31.4f),
                new Vector3(31.4f, 0f, -31.4f),
                new Vector3(-31.4f, 0f, 31.4f),
                new Vector3(31.4f, 0f, 31.4f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                BuildStoneTower(kit, root, "CornerTower_" + (i + 1), positions[i],
                    Quaternion.Euler(0f, i * 90f, 0f), 4.2f);
            }
        }

        private static void BuildStoneTower(EnvironmentKit kit, Transform parent, string name,
            Vector3 position, Quaternion rotation, float scale)
        {
            string[] parts =
            {
                "tower-square-base",
                "tower-square-base-border",
                "tower-square-mid-windows",
                "tower-square-top"
            };

            float y = position.y;
            for (int i = 0; i < parts.Length; i++)
            {
                GameObject prefab = FindPrefab(kit.brokenTowers, parts[i]);
                if (prefab == null)
                {
                    continue;
                }

                GameObject piece = BuildEnvironmentPrefab(name + "_" + parts[i], parent,
                    new Vector3(position.x, y, position.z), rotation,
                    new Vector3(scale, scale, scale), prefab, true);
                if (piece == null)
                {
                    continue;
                }

                ApplyMaterial(piece, _ruinTowerMat);
                y += GetRendererBounds(piece).size.y;
            }
        }

        private static Bounds GetRendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(go.transform.position, Vector3.zero);
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
        }

        private static void ApplyMaterial(GameObject go, Material material)
        {
            if (material == null)
            {
                return;
            }

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                for (int j = 0; j < materials.Length; j++)
                {
                    materials[j] = material;
                }
                renderers[i].sharedMaterials = materials;
            }
        }

        private static void AddUnderbrush(Transform parent, EnvironmentKit kit)
        {
            GameObject bush = FindPrefab(kit.bushes, "Bush_1");
            if (bush == null) bush = FindPrefab(kit.bushes, "Bush_2");
            GameObject plant = FindPrefab(kit.bushes, "Plant_1");
            GameObject grass = FindPrefab(kit.grass, "Grass");

            Vector3[] bushPositions =
            {
                new Vector3(-27f, 0f, 9f),
                new Vector3(27f, 0f, 9f),
                new Vector3(-27f, 0f, -9f),
                new Vector3(27f, 0f, -9f),
                new Vector3(-21f, 0f, 24f),
                new Vector3(21f, 0f, 24f),
                new Vector3(-30f, 0f, 15f),
                new Vector3(30f, 0f, -15f),
                new Vector3(-15f, 0f, -28f),
                new Vector3(15f, 0f, -28f)
            };

            for (int i = 0; i < bushPositions.Length; i++)
            {
                float scale = 1.2f + (i % 3) * 0.25f;
                BuildEnvironmentPrefab("Bush_" + (i + 1), parent, bushPositions[i],
                    Quaternion.Euler(0f, i * 37f, 0f), new Vector3(scale, scale, scale), bush, false);
            }

            Vector3[] plantPositions =
            {
                new Vector3(-12f, 0f, 10f),
                new Vector3(12f, 0f, 10f),
                new Vector3(-12f, 0f, -10f),
                new Vector3(12f, 0f, -10f),
                new Vector3(-25f, 0f, 20f),
                new Vector3(25f, 0f, -20f)
            };

            for (int i = 0; i < plantPositions.Length; i++)
            {
                BuildEnvironmentPrefab("Plant_" + (i + 1), parent, plantPositions[i],
                    Quaternion.Euler(0f, i * 53f, 0f), new Vector3(1.1f, 1.1f, 1.1f), plant, false);
            }

            Vector3[] grassPositions =
            {
                new Vector3(-29f, 0f, 2f),
                new Vector3(29f, 0f, 2f),
                new Vector3(-29f, 0f, -6f),
                new Vector3(29f, 0f, -6f),
                new Vector3(-18f, 0f, 17f),
                new Vector3(18f, 0f, -17f),
                new Vector3(-28f, 0f, 28f),
                new Vector3(28f, 0f, -28f),
                new Vector3(-8f, 0f, 27f),
                new Vector3(8f, 0f, 27f)
            };

            for (int i = 0; i < grassPositions.Length; i++)
            {
                float scale = 1.3f + (i % 4) * 0.2f;
                BuildEnvironmentPrefab("Grass_" + (i + 1), parent, grassPositions[i],
                    Quaternion.Euler(0f, i * 29f, 0f), new Vector3(scale, scale, scale), grass, false);
            }
        }

        private static void BuildEnvironmentDetails(Transform parent)
        {
            EnvironmentKit kit = LoadEnvironmentKit();
            if (kit == null)
            {
                return;
            }

            Transform root = CreateEmpty("RuinDetails", parent).transform;

            GameObject gravestone = FindPrefab(kit.rubble, "gravestone-cross");
            if (gravestone == null) gravestone = FindPrefab(kit.rubble, "gravestone-round");
            if (gravestone != null)
            {
                BuildEnvironmentPrefab("Grave_1", root, new Vector3(-28f, 0f, -29.5f), Quaternion.Euler(0f, 8f, 0f), Vector3.one, gravestone, false);
                BuildEnvironmentPrefab("Grave_2", root, new Vector3(-25f, 0f, -29.5f), Quaternion.Euler(0f, 22f, 0f), new Vector3(1.2f, 1.2f, 1.2f), gravestone, false);
                BuildEnvironmentPrefab("Grave_3", root, new Vector3(25f, 0f, -29.5f), Quaternion.Euler(0f, -18f, 0f), new Vector3(1.1f, 1.1f, 1.1f), gravestone, false);
                BuildEnvironmentPrefab("Grave_4", root, new Vector3(28f, 0f, -29.5f), Quaternion.Euler(0f, -6f, 0f), new Vector3(1.35f, 1.35f, 1.35f), gravestone, false);
            }

            GameObject urn = FindPrefab(kit.rubble, "urn-round");
            BuildEnvironmentPrefab("Urn_1", root, new Vector3(-27f, 0f, -28.6f), Quaternion.identity, new Vector3(1.2f, 1.2f, 1.2f), urn, false);
            BuildEnvironmentPrefab("Urn_2", root, new Vector3(27f, 0f, -28.6f), Quaternion.identity, new Vector3(1.2f, 1.2f, 1.2f), urn, false);

            GameObject bricks = FindPrefab(kit.rubble, "Bricks");
            if (bricks != null)
            {
                Vector3[] brickPositions =
                {
                    new Vector3(-30.5f, 0f, -20f),
                    new Vector3(30.5f, 0f, 18f),
                    new Vector3(-30.5f, 0f, 20f),
                    new Vector3(30.5f, 0f, -18f),
                    new Vector3(-10f, 0f, 29.5f),
                    new Vector3(10f, 0f, 29.5f)
                };

                for (int i = 0; i < brickPositions.Length; i++)
                {
                    BuildEnvironmentPrefab("Bricks_" + (i + 1), root, brickPositions[i],
                        Quaternion.Euler(0f, i * 41f, 0f), new Vector3(0.9f, 0.8f, 0.9f), bricks, false);
                }
            }

            GameObject barrel = FindPrefab(kit.props, "Barrel");
            if (barrel != null)
            {
                BuildEnvironmentPrefab("Barrel_1", root, new Vector3(-29.4f, 0f, 5.6f), Quaternion.identity, new Vector3(1.1f, 1.1f, 1.1f), barrel, false);
                BuildEnvironmentPrefab("Barrel_2", root, new Vector3(29.4f, 0f, -5.6f), Quaternion.identity, new Vector3(1.1f, 1.1f, 1.1f), barrel, false);
                BuildEnvironmentPrefab("Barrel_3", root, new Vector3(-28f, 0f, 27f), Quaternion.Euler(0f, 30f, 0f), new Vector3(1.2f, 1.2f, 1.2f), barrel, false);
                BuildEnvironmentPrefab("Barrel_4", root, new Vector3(28f, 0f, -27f), Quaternion.Euler(0f, -30f, 0f), new Vector3(1.2f, 1.2f, 1.2f), barrel, false);
            }

            GameObject crate = FindPrefab(kit.props, "Crate");
            if (crate != null)
            {
                BuildEnvironmentPrefab("Crate_1", root, new Vector3(-29.1f, 0f, 6.8f), Quaternion.Euler(0f, 15f, 0f), new Vector3(1.1f, 1.1f, 1.1f), crate, false);
                BuildEnvironmentPrefab("Crate_2", root, new Vector3(29.1f, 0f, -6.8f), Quaternion.Euler(0f, -15f, 0f), new Vector3(1.1f, 1.1f, 1.1f), crate, false);
            }

            GameObject pot = FindPrefab(kit.rubble, "Pot1_Broken");
            if (pot != null)
            {
                BuildEnvironmentPrefab("Pot_1", root, new Vector3(-6f, 0f, 12f), Quaternion.Euler(0f, 20f, 0f), Vector3.one, pot, false);
                BuildEnvironmentPrefab("Pot_2", root, new Vector3(6f, 0f, -12f), Quaternion.Euler(0f, -20f, 0f), Vector3.one, pot, false);
            }
        }

        private static EnvironmentKit LoadEnvironmentKit()
        {
            if (!_environmentKitLoaded)
            {
                _environmentKit = AssetDatabase.LoadAssetAtPath<EnvironmentKit>(EnvironmentKitPath);
                _environmentKitLoaded = true;
                if (_environmentKit == null)
                {
                    Debug.LogWarning("[ArenaBuilder] EnvironmentKit missing at " + EnvironmentKitPath + "; using primitive fallback.");
                }
            }
            return _environmentKit;
        }

        private static GameObject FindPrefab(List<GameObject> prefabs, string name)
        {
            if (prefabs == null)
            {
                return null;
            }

            for (int i = 0; i < prefabs.Count; i++)
            {
                if (prefabs[i] != null && prefabs[i].name == name)
                {
                    return prefabs[i];
                }
            }
            return null;
        }

        private static GameObject BuildEnvironmentPrefab(string name, Transform parent, Vector3 position,
            Quaternion rotation, Vector3 scale, GameObject prefab, bool keepColliders)
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject instance = Object.Instantiate(prefab);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = scale;

            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = _layerEnvironment;
                GameObjectUtility.SetStaticEditorFlags(child.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            if (!keepColliders)
            {
                RemoveColliders(instance);
            }
            if (prefab.name.StartsWith("Wall") || prefab.name.StartsWith("Window") ||
                prefab.name.StartsWith("Support_") || prefab.name.StartsWith("Column_"))
            {
                ApplyMaterial(instance, prefab.name.Contains("Overgrown") ? _mossMat : _stoneMat);
            }
            return instance;
        }

        private static void RemoveColliders(GameObject go)
        {
            Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Object.DestroyImmediate(colliders[i]);
            }
        }

        private static void BuildGateLights()
        {
            CreatePointLight("GateLight_North", new Vector3(0f, 4f, 30f), new Color(1f, 0.55f, 0.2f), 10f, 1.2f);
            CreatePointLight("GateLight_Left", new Vector3(-31.5f, 3.5f, 0f), new Color(0.35f, 0.8f, 1f), 10f, 2.2f);
            CreatePointLight("GateLight_Right", new Vector3(31.5f, 3.5f, 0f), new Color(0.35f, 0.8f, 1f), 10f, 2.2f);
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
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.07f, 0.10f, 0.16f, 1f);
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

            GameObject body = InstantiateCharacterVisual(PlayerVisualPath, "PlayerBody", player.transform, _playerMat, 2f);
            body.layer = _layerPlayer;
            RemoveColliders(body);
            AddContactShade(body.transform, 1.25f);

            PlayerTelemetry telemetry = player.AddComponent<PlayerTelemetry>();
            PlayerMotor motor = player.AddComponent<PlayerMotor>();
            PlayerHealth health = player.AddComponent<PlayerHealth>();

            GameObject meleeOrigin = CreateEmpty("MeleeOrigin", player.transform, new Vector3(0f, 1f, 1f));

            // Gun
            GameObject gunPivot = CreateEmpty("Gun", player.transform, new Vector3(0.35f, 1.2f, 0.4f));
            RangedWeapon gun = gunPivot.AddComponent<RangedWeapon>();
            Transform muzzle = BuildHandCannon(gunPivot.transform);

            // Sword
            GameObject swordPivot = CreateEmpty("Sword", player.transform, new Vector3(0.32f, 1.15f, 0.35f));
            MeleeWeapon sword = swordPivot.AddComponent<MeleeWeapon>();
            Transform modelSword = FindBone(body.transform, "Rogue_Dagger");
            if (modelSword == null)
            {
                RemoveCollider(BuildBox("SwordBlade", swordPivot.transform, new Vector3(0,0,.55f),
                    new Vector3(.06f,.12f,.9f), Quaternion.identity, _swordMat));
                RemoveCollider(BuildBox("SwordGuard", swordPivot.transform, new Vector3(0,0,.1f),
                    new Vector3(.26f,.06f,.06f), Quaternion.identity, _swordMat));
            }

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
            SetRef(gun, "muzzle", muzzle);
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

            // --- Character animation + hand attachments ---
            PlayerAnimationAdapter animation = player.AddComponent<PlayerAnimationAdapter>();
            SetRef(animation, "animator", body.GetComponentInChildren<Animator>(true));
            SetRef(animation, "motor", motor);
            SetRef(animation, "health", health);
            SetRefArray(animation, "weapons", new Object[] { gun, sword });
            SetRef(animation, "weaponSwitcher", switcher);
            SetBool(sword, "proceduralSwing", false);

            if (modelSword != null)
            {
                SetRef(animation, "modelSword", modelSword.gameObject);
                // The gun is the starting weapon, so hide the model's built-in
                // sword until the sword is actually equipped.
                modelSword.gameObject.SetActive(false);
            }

            Transform hand = modelSword != null && modelSword.parent != null
                ? modelSword.parent
                : FindBone(body.transform, "Weapon.R");
            if (hand != null)
            {
                Vector3 grip = modelSword != null ? modelSword.position : hand.position;
                AttachToBone(gunPivot.transform, hand, grip, player.transform.forward);
                AttachToBone(swordPivot.transform, hand, grip, player.transform.forward);
            }
            else
            {
                Debug.LogWarning("[ArenaBuilder] Player hand bone not found; weapons stay on the player root.");
            }

            BuildCombatFeedback(player, motor, health, gun, sword, muzzle);

            // Only the gun should start active; the switcher re-equips at runtime too.
            swordPivot.SetActive(false);

            return player;
        }

        private static void AddContactShade(Transform parent, float diameter)
        {
            GameObject shade = BuildPrimitive(PrimitiveType.Quad, "Contact Shade", parent, Vector3.zero,
                new Vector3(diameter, diameter * .8f, 1f), Quaternion.Euler(90, 0, 0),
                ScenicMaterial("M_ContactShade", "Contact Shade"));
            RemoveCollider(shade);
            shade.layer = parent.gameObject.layer;
            shade.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void BuildCombatFeedback(GameObject player, PlayerMotor motor, PlayerHealth health,
            RangedWeapon gun, MeleeWeapon sword, Transform muzzle)
        {
            CombatFeedback feedback = player.AddComponent<CombatFeedback>();
            AudioSource effects = player.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            AudioSource wind = player.AddComponent<AudioSource>();
            wind.playOnAwake = false;
            wind.loop = true;
            Light flash = muzzle.gameObject.AddComponent<Light>();
            flash.color = new Color(1,.64f,.22f);
            flash.range = 3.5f;
            flash.intensity = 4f;
            flash.enabled = false;
            // World-space sparks keep travelling when the player moves or swaps weapons.
            ParticleSystem sparks = CreateEmpty("Hit Sparks", player.transform).AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.6f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(.09f, .27f);
            main.startSize = new ParticleSystem.MinMaxCurve(.028f, .085f);
            main.gravityModifier = .65f;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .06f;
            sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = _glowWarm;
            SetRef(feedback, "gun", gun);
            SetRef(feedback, "sword", sword);
            SetRef(feedback, "motor", motor);
            SetRef(feedback, "health", health);
            SetRef(feedback, "flash", flash);
            SetRef(feedback, "sparks", sparks);
            SetRef(feedback, "effects", effects);
            SetRef(feedback, "wind", wind);
        }

        private static Transform BuildHandCannon(Transform grip)
        {
            Quaternion barrel = Quaternion.Euler(90,0,0);
            RemoveCollider(BuildBox("Stock", grip, new Vector3(0, .04f, .06f),
                new Vector3(.115f, .14f, .35f), Quaternion.identity, _barkMat));
            RemoveCollider(BuildBox("Grip", grip, new Vector3(0, -.055f, -.02f),
                new Vector3(.09f,.24f,.10f), Quaternion.Euler(-18,0,0), _barkMat));
            RemoveCollider(BuildCylinder("Barrel", grip, new Vector3(0,.127f,.255f),
                new Vector3(.127f,.31f,.127f), barrel, _gunMat));
            foreach (float z in new[] { .025f, .19f, .52f })
                RemoveCollider(BuildCylinder("Band", grip, new Vector3(0,.127f,z),
                    new Vector3(.164f,.026f,.164f), barrel, _brassMat));
            RemoveCollider(BuildBox("Sight", grip, new Vector3(0,.225f,.52f),
                new Vector3(.025f,.055f,.05f), Quaternion.identity, _brassMat));
            foreach (Transform part in grip) part.gameObject.layer = grip.gameObject.layer;
            return CreateEmpty("Muzzle", grip, new Vector3(0,.127f,.575f)).transform;
        }

        private static GameObject InstantiateCharacterVisual(
            string prefabPath, string name, Transform parent, Material fallbackMaterial, float fallbackHeight)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab != null)
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                instance.name = name;
                instance.transform.SetParent(parent, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                return instance;
            }

            Debug.LogWarning("[ArenaBuilder] Character visual missing at " + prefabPath + "; using a primitive fallback.");
            GameObject fallback = BuildCapsule(name, parent, new Vector3(0f, fallbackHeight * 0.5f, 0f),
                new Vector3(1f, fallbackHeight * 0.5f, 1f), Quaternion.identity, fallbackMaterial);
            return fallback;
        }

        private static Transform FindBone(Transform root, string boneName)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == boneName) return all[i];
            }
            return null;
        }

        private static void AttachToBone(Transform pivot, Transform bone, Vector3 gripPosition, Vector3 worldForward)
        {
            pivot.SetParent(bone, false);

            // Rig bones are frequently scaled (e.g. 100x with a 0.01 armature
            // root). Compensate so the gameplay weapon keeps its authored size.
            Vector3 boneScale = bone.lossyScale;
            pivot.localScale = new Vector3(
                Mathf.Approximately(boneScale.x, 0f) ? 1f : 1f / boneScale.x,
                Mathf.Approximately(boneScale.y, 0f) ? 1f : 1f / boneScale.y,
                Mathf.Approximately(boneScale.z, 0f) ? 1f : 1f / boneScale.z);

            pivot.position = gripPosition;

            if (worldForward.sqrMagnitude > 0.0001f)
            {
                pivot.rotation = Quaternion.LookRotation(worldForward.normalized, Vector3.up);
            }
            else
            {
                pivot.localRotation = Quaternion.identity;
            }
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

            GameObject visual = InstantiateCharacterVisual(EnemyVisualPath, "EnemyBody", temp.transform, _enemyMat, 2f);
            visual.layer = _layerEnemy;
            RemoveColliders(visual);
            AddContactShade(visual.transform, 1.7f);

            GameObject eyePoint = CreateEmpty("EyePoint", temp.transform, new Vector3(0f, 1.6f, 0.2f));

            SetRef(enemy, "agent", agent);
            SetRef(enemy, "health", enemyHealth);
            SetRef(enemy, "eyePoint", eyePoint.transform);
            SetInt(enemy, "lineOfSightMask", _environmentMask);
            var orb = BuildSphere("Frost Bolt", temp.transform, Vector3.zero,
                Vector3.one * .32f, Quaternion.identity, _glowCool);
            RemoveCollider(orb);
            orb.layer = _layerEnemy;
            var bolt = orb.AddComponent<DemonBolt>();
            SetInt(bolt, "hitMask", _environmentMask | _playerMask);
            SetRef(enemy, "bolt", bolt);
            orb.SetActive(false);

            EnemyAnimationAdapter animation = temp.AddComponent<EnemyAnimationAdapter>();
            SetRef(animation, "animator", visual.GetComponentInChildren<Animator>(true));
            SetRef(animation, "enemy", enemy);
            SetRef(animation, "health", enemyHealth);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, EnemyPrefabPath);
            Object.DestroyImmediate(temp);

            if (prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            }

            return prefab;
        }

        private static EnemySpawner BuildEnemySpawner(Transform leftSpawn, Transform rightSpawn, GameObject enemyPrefab, Transform[] waypoints, Transform player)
        {
            GameObject go = CreateEmpty("EnemySpawner", null);
            EnemySpawner spawner = go.AddComponent<EnemySpawner>();

            SetRef(spawner, "enemyPrefab", enemyPrefab);
            SetRef(spawner, "leftSpawn", leftSpawn);
            SetRef(spawner, "rightSpawn", rightSpawn);
            SetRef(spawner, "player", player);

            Object[] waypointObjects = new Object[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++)
            {
                waypointObjects[i] = waypoints[i];
            }
            SetRefArray(spawner, "patrolWaypoints", waypointObjects);

            return spawner;
        }

        private static WaveManager BuildWaveManager(
            GameObject player,
            EnemySpawner spawner,
            Transform playerSpawn,
            Camera camera,
            HUDController hud,
            WaveDefinition[] preservedWaves)
        {
            GameObject go = CreateEmpty("WaveManager", null);
            WaveManager manager = go.AddComponent<WaveManager>();

            SetRef(manager, "spawner", spawner);
            SetRef(manager, "playerHealth", player.GetComponent<PlayerHealth>());
            SetRef(manager, "playerMotor", player.GetComponent<PlayerMotor>());
            SetRef(manager, "telemetry", player.GetComponent<PlayerTelemetry>());
            SetRef(manager, "weaponSwitcher", player.GetComponent<WeaponSwitcher>());
            SetRef(manager, "cameraController", camera.GetComponent<ThirdPersonCamera>());
            SetRef(manager, "playerSpawnPoint", playerSpawn);

            WaveDefinition[] config = preservedWaves != null && preservedWaves.Length > 0
                ? preservedWaves
                : WaveDefinition.CreateDefaultProgression();
            SetWaveDefinitions(manager, config);

            // Keep tuning outside the generated scene so rebuilds preserve Inspector edits.
            const string tuningPath = "Assets/_Project/Data/PlaystyleSettings.asset";
            var tuning = AssetDatabase.LoadAssetAtPath<PlaystyleSettings>(tuningPath);
            if (!tuning)
            {
                tuning = ScriptableObject.CreateInstance<PlaystyleSettings>();
                AssetDatabase.CreateAsset(tuning, tuningPath);
            }

            var profiler = go.AddComponent<PlaystyleProfiler>();
            SetRef(profiler, "waves", manager);
            SetRef(profiler, "telemetrySource", player.GetComponent<PlayerTelemetry>());
            SetRef(profiler, "gun", player.GetComponentInChildren<RangedWeapon>(true));
            SetRef(profiler, "sword", player.GetComponentInChildren<MeleeWeapon>(true));
            SetRef(profiler, "settings", tuning);
            const string strategyPath = "Assets/_Project/Data/AdaptiveStrategy.asset";
            var strategy = AssetDatabase.LoadAssetAtPath<AdaptiveStrategy>(strategyPath);
            if (!strategy)
            {
                strategy = ScriptableObject.CreateInstance<AdaptiveStrategy>();
                AssetDatabase.CreateAsset(strategy, strategyPath);
            }
            SetRef(manager, "strategy", strategy);
            SetRef(manager, "profiler", profiler);

            if (hud != null)
            {
                SetRef(hud, "waveManager", manager);
                SetRef(hud, "profiler", profiler);
            }

            return manager;
        }

        /// <summary>
        /// Preserve an open scene's Inspector values, or read the saved scene in batch mode.
        /// </summary>
        private static WaveDefinition[] CaptureWaveConfiguration()
        {
            Scene arena = SceneManager.GetSceneByPath(ScenePath);
            bool temporary = !arena.isLoaded;
            if (temporary)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) return null;
                arena = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            }
            try
            {
                foreach (GameObject root in arena.GetRootGameObjects())
                {
                    WaveManager manager = root.GetComponentInChildren<WaveManager>(true);
                    if (manager != null) return manager.GetWaveDefinitionsCopy();
                }
                return null;
            }
            finally
            {
                if (temporary) EditorSceneManager.CloseScene(arena, true);
            }
        }

        private static void SetWaveDefinitions(WaveManager manager, WaveDefinition[] definitions)
        {
            SerializedObject so = new SerializedObject(manager);
            SerializedProperty array = so.FindProperty("waves");

            if (array == null)
            {
                Debug.LogError("[ArenaBuilder] WaveManager.waves not found.");
                return;
            }

            array.arraySize = definitions.Length;
            for (int i = 0; i < definitions.Length; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("enemyCount").intValue = definitions[i].EnemyCount;
                element.FindPropertyRelative("spawnInterval").floatValue = definitions[i].SpawnInterval;
                element.FindPropertyRelative("maxActiveEnemies").intValue = definitions[i].MaxActiveEnemies;
                element.FindPropertyRelative("intermissionDuration").floatValue = definitions[i].IntermissionDuration;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------

        private static void HudPlate(RectTransform parent, string name, Vector2 anchor, Vector2 offset,
            Vector2 size, Color colour)
        {
            RectTransform rect = NewUi(name, parent);
            SetRect(rect, anchor, anchor, anchor, offset, size);
            AddImage(rect, colour).raycastTarget = false;
        }

        private static HUDController BuildHud(GameObject player, Camera camera)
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

            Color backing = new Color(.045f, .055f, .082f, .84f);
            Color trim = new Color(.95f, .69f, .31f);
            HudPlate(canvasRt, "Wave Panel", Vector2.one, new Vector2(-24,-24), new Vector2(242,100), backing);
            HudPlate(canvasRt, "Wave Trim", Vector2.one, new Vector2(-24,-24), new Vector2(4,100), trim);
            HudPlate(canvasRt, "Vitals", Vector2.zero, new Vector2(24,24), new Vector2(346,91), backing);
            HudPlate(canvasRt, "Vitals Trim", Vector2.zero, new Vector2(24,24), new Vector2(4,91), trim);

            // Health bar (bottom-left).
            RectTransform healthBgRt = NewUi("Health Bar BG", canvasRt);
            SetRect(healthBgRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(45f, 41f), new Vector2(306f, 24f));
            Image healthBg = AddImage(healthBgRt, new Color(0.05f, 0.05f, 0.05f, 0.8f));

            RectTransform healthFillRt = NewUi("Health Fill", healthBgRt);
            SetStretch(healthFillRt, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            Image healthFill = AddImage(healthFillRt, new Color(.74f,.18f,.13f,1f));
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            healthFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            healthFill.fillAmount = 1f;

            RectTransform healthTextRt = NewUi("Health Text", healthBgRt);
            SetStretch(healthTextRt, Vector2.zero, Vector2.zero);
            Text healthText = AddText(healthTextRt, "100 / 100", 18, TextAnchor.MiddleCenter, Color.white, font);

            // Weapon label (above health bar).
            RectTransform weaponRt = NewUi("Weapon Text", canvasRt);
            SetRect(weaponRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(45f, 75f), new Vector2(340f, 28f));
            Text weaponText = AddText(weaponRt, "Gun", 23, TextAnchor.LowerLeft, trim, font);

            // Control hints (bottom-right).
            RectTransform hintsRt = NewUi("Hints Text", canvasRt);
            SetRect(hintsRt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 30f), new Vector2(560f, 70f));
            Text hintsText = AddText(hintsRt, "", 16, TextAnchor.LowerRight, new Color(1f, 1f, 1f, 0.85f), font);

            // Telemetry readout (top-left).
            Vector2 topLeft = new Vector2(0, 1);
            RectTransform telemetryPanel = NewUi("Telemetry Panel", canvasRt);
            SetRect(telemetryPanel, topLeft, topLeft, topLeft, new Vector2(24, -24), new Vector2(388, 360));
            AddImage(telemetryPanel, backing);
            HudPlate(telemetryPanel, "Telemetry Trim", topLeft, Vector2.zero, new Vector2(4, 360), trim);
            RectTransform telemetryRt = NewUi("Telemetry Text", telemetryPanel);
            SetRect(telemetryRt, topLeft, topLeft, topLeft, new Vector2(20, -14), new Vector2(356, 334));
            Text telemetryText = AddText(telemetryRt, "", 18, TextAnchor.UpperLeft, new Color(.89f, .94f, 1f), font);
            telemetryPanel.gameObject.SetActive(false);

            // Crosshair (centre).
            RectTransform crossRt = NewUi("Crosshair", canvasRt);
            SetRect(crossRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
            AddImage(crossRt, Color.white);
            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0, 0, 90 * i);
                RectTransform stroke = NewUi("Reticle", crossRt);
                Vector2 middle = Vector2.one * .5f;
                SetRect(stroke, middle, middle, middle, turn * Vector3.up * 13, new Vector2(2, 8));
                stroke.localRotation = turn;
                AddImage(stroke, Color.white);
                stroke.gameObject.AddComponent<Outline>().effectColor = new Color(0,0,0,.75f);
            }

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

            // Wave progress (top-right).
            RectTransform waveRt = NewUi("Wave Text", canvasRt);
            SetRect(waveRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-46f, -36f), new Vector2(320f, 40f));
            Text waveText = AddText(waveRt, "WAVE -", 30, TextAnchor.UpperRight, new Color(1f, 0.86f, 0.55f, 1f), font);

            RectTransform enemiesRt = NewUi("Enemies Text", canvasRt);
            SetRect(enemiesRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-46f, -78f), new Vector2(320f, 30f));
            Text enemiesText = AddText(enemiesRt, "Enemies: 0", 22, TextAnchor.UpperRight, Color.white, font);

            // Wave announcements (centre).
            RectTransform announcementRt = NewUi("Announcement Text", canvasRt);
            SetRect(announcementRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 320f), new Vector2(900f, 90f));
            Text announcementText = AddText(announcementRt, "", 48, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.4f, 1f), font);

            // Death panel (centre).
            RectTransform deathPanelRt = NewUi("Death Panel", canvasRt);
            SetRect(deathPanelRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 320f));
            AddImage(deathPanelRt, new Color(0.04f, 0.04f, 0.06f, 0.92f));

            RectTransform deathTitleRt = NewUi("Death Text", deathPanelRt);
            SetRect(deathTitleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(680f, 90f));
            Text deathText = AddText(deathTitleRt, "YOU DIED", 64, TextAnchor.MiddleCenter, new Color(0.92f, 0.16f, 0.16f, 1f), font);

            RectTransform deathHintRt = NewUi("Death Hint", deathPanelRt);
            SetRect(deathHintRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(680f, 40f));
            Text deathHintText = AddText(deathHintRt, "Press R or click Restart", 22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), font);

            Button deathRestartButton = AddButton(deathPanelRt, "Restart", font,
                new Vector2(0f, -190f), new Vector2(260f, 58f));
            deathPanelRt.gameObject.SetActive(false);

            // Run complete panel (centre).
            RectTransform runPanelRt = NewUi("Run Complete Panel", canvasRt);
            SetRect(runPanelRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 560f));
            AddImage(runPanelRt, new Color(0.04f, 0.06f, 0.09f, 0.94f));

            RectTransform runTitleRt = NewUi("Run Complete Title", runPanelRt);
            SetRect(runTitleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(720f, 60f));
            Text runTitleText = AddText(runTitleRt, "RUN COMPLETE", 48, TextAnchor.MiddleCenter, new Color(0.4f, 0.9f, 1f, 1f), font);

            RectTransform runStatsRt = NewUi("Run Complete Stats", runPanelRt);
            SetRect(runStatsRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(700f, 320f));
            Text runStatsText = AddText(runStatsRt, "", 22, TextAnchor.UpperCenter, Color.white, font);

            Button runRestartButton = AddButton(runPanelRt, "Restart", font,
                new Vector2(0f, -440f), new Vector2(260f, 58f));
            runPanelRt.gameObject.SetActive(false);

            HUDController hud = canvasGo.AddComponent<HUDController>();
            RectTransform researchRt = NewUi("Research Text", canvasRt);
            SetRect(researchRt, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(0, -20), new Vector2(850, 100));
            Text research = AddText(researchRt, "", 24, TextAnchor.UpperCenter, new Color(1f,.85f,.54f), font);
            SetRef(hud, "researchText", research);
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
            SetRef(hud, "telemetryPanel", telemetryPanel.gameObject);
            SetRef(hud, "telemetryText", telemetryText);
            SetRef(hud, "waveText", waveText);
            SetRef(hud, "enemiesText", enemiesText);
            SetRef(hud, "announcementText", announcementText);
            SetRef(hud, "deathPanel", deathPanelRt.gameObject);
            SetRef(hud, "deathText", deathText);
            SetRef(hud, "deathHintText", deathHintText);
            SetRef(hud, "deathRestartButton", deathRestartButton);
            SetRef(hud, "runCompletePanel", runPanelRt.gameObject);
            SetRef(hud, "runCompleteTitleText", runTitleText);
            SetRef(hud, "runCompleteStatsText", runStatsText);
            SetRef(hud, "runCompleteRestartButton", runRestartButton);

            return hud;
        }

        private static Button AddButton(RectTransform parent, string label, Font font, Vector2 anchoredPosition, Vector2 size)
        {
            RectTransform rt = NewUi(label + " Button", parent);
            SetRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPosition, size);

            Image background = rt.gameObject.AddComponent<Image>();
            background.color = new Color(0.16f, 0.38f, 0.52f, 0.95f);
            background.raycastTarget = true;

            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            RectTransform labelRt = NewUi("Label", rt);
            SetStretch(labelRt, Vector2.zero, Vector2.zero);
            Text text = AddText(labelRt, label, 24, TextAnchor.MiddleCenter, Color.white, font);
            text.raycastTarget = false;

            return button;
        }

        private static void BuildGameManager(GameObject player, WaveManager waveManager)
        {
            GameObject go = CreateEmpty("GameManager", null);
            GameManager manager = go.AddComponent<GameManager>();
            SetRef(manager, "telemetry", player.GetComponent<PlayerTelemetry>());
            SetRef(manager, "waveManager", waveManager);
        }

        // ------------------------------------------------------------------
        // Lighting / render settings
        // ------------------------------------------------------------------

        private static void ConfigureLighting()
        {
            GameObject lightGo = CreateEmpty("Moonlight", null, new Vector3(0f, 12f, 0f));
            lightGo.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(.49f, .69f, 1f);
            light.intensity = .98f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .84f;
            light.shadowBias = .025f;
            light.shadowNormalBias = .23f;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.38f, .49f, .73f);
            RenderSettings.ambientEquatorColor = new Color(.29f, .35f, .54f);
            RenderSettings.ambientGroundColor = new Color(.19f, .15f, .24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0092f;
            RenderSettings.fogColor = new Color(.16f, .23f, .41f);
            RenderSettings.skybox = ScenicMaterial("M_Sky_Twilight", "Highland Sky");
        }

        private static Material ScenicMaterial(string name, string shaderName)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Shader shader = Shader.Find("AdaptiveArena/" + shaderName);
            if (shader == null) throw new System.InvalidOperationException("Missing shader " + shaderName);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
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
            _brassMat = MakeMaterial("M_Brass", new Color(.95f,.57f,.19f), .36f, .36f);
            _crimsonMat = MakeMaterial("M_Crimson", new Color(.72f,.09f,.055f), .12f, 0);
            _groundMat = ScenicMaterial("M_Arena_Ground", "Courtyard");
            _stoneMat = MakeMaterial("M_Arena_Stone", new Color(0.58f, 0.55f, 0.53f), 0.12f, 0f);
            _mossMat = MakeMaterial("M_Arena_MossStone", new Color(0.47f, 0.48f, 0.42f), 0.10f, 0f);
            _wallMat = MakeMaterial("M_Arena_Wall", new Color(0.30f, 0.30f, 0.33f), 0.10f, 0f);
            _gateMat = MakeMaterial("M_Arena_Gate", new Color(0.18f, 0.26f, 0.35f), 0.12f, 0f);
            _glowWarm = MakeMaterial("M_Arena_GlowWarm", new Color(1f, 0.58f, 0.22f), 0.3f, 0f, new Color(1f, 0.50f, 0.12f));
            _glowCool = MakeMaterial("M_Arena_GlowCool", new Color(0.32f, 0.82f, 1f), 0.3f, 0f, new Color(0.12f, 0.65f, 1f));
            _playerMat = MakeMaterial("M_Player", new Color(0.28f, 0.48f, 0.88f), 0.3f, 0.1f);
            _enemyMat = MakeMaterial("M_Enemy", new Color(0.78f, 0.24f, 0.22f), 0.2f, 0f);
            _swordMat = MakeMaterial("M_Sword", new Color(0.82f, 0.84f, 0.88f), 0.75f, 0.85f);
            _gunMat = MakeMaterial("M_Gun", new Color(0.18f, 0.18f, 0.20f), 0.5f, 0.6f);
            _barkMat = MakeMaterial("M_TreeBark", new Color(0.30f, 0.22f, 0.15f), 0.05f, 0f);
            _leafMat = MakeMaterial("M_TreeLeaves", new Color(0.22f, 0.40f, 0.24f), 0.05f, 0f);
            _rockMat = MakeMaterial("M_Rock", new Color(0.40f, 0.40f, 0.40f), 0.08f, 0f);
            _ruinTowerMat = MakeMaterial("M_RuinTower", new Color(0.80f, 0.77f, 0.73f), 0.12f, 0f);
            Texture towerTexture = AssetDatabase.LoadAssetAtPath<Texture>(
                "Assets/ThirdParty/Kenney/CastleKit/Models/FBX format/Textures/colormap.png");
            if (towerTexture != null)
            {
                _ruinTowerMat.mainTexture = towerTexture;
                EditorUtility.SetDirty(_ruinTowerMat);
            }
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
            Shadow shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.035f,.025f,.05f,.92f);
            shadow.effectDistance = new Vector2(1.5f,-1.5f);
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

        private static void SetBool(Object target, string propertyName, bool value)
        {
            SetProp(target, propertyName, p => p.boolValue = value);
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
