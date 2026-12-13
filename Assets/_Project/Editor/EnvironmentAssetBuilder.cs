using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdaptiveArena.Data;
using UnityEditor;
using UnityEngine;

namespace AdaptiveArena.EditorTools
{
    /// <summary>
    /// Stage 2 asset import helper. Creates curated wrapper prefabs from the
    /// CC0 environment FBX packs and regenerates the EnvironmentKit asset.
    /// </summary>
    public static class EnvironmentAssetBuilder
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs/Environment";
        private const string KitPath = "Assets/_Project/Data/EnvironmentKit.asset";
        private const int EnvironmentLayer = 10;

        private static readonly string[] PackFolders =
        {
            "Assets/ThirdParty/Quaternius/UltimateModularRuins/FBX",
            "Assets/ThirdParty/Quaternius/UltimateNature/FBX",
            "Assets/ThirdParty/Kenney/CastleKit/Models/FBX format",
            "Assets/ThirdParty/Kenney/NatureKit/Models/FBX format",
            "Assets/ThirdParty/Kenney/GraveyardKit/Models/FBX format"
        };

        [MenuItem("Adaptive Arena/Rebuild Environment Wrappers")]
        public static void BuildMenu()
        {
            Build();
            EditorUtility.DisplayDialog("Adaptive Arena",
                "Environment wrappers and EnvironmentKit rebuilt.\n\nSee Console for counts.",
                "OK");
        }

        public static void BuildBatch()
        {
            try
            {
                Build();
                Debug.Log("ENV_BUILD_SUCCESS");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("ENV_BUILD_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static void AuditBatch()
        {
            try
            {
                Audit();
                Debug.Log("ENV_AUDIT_SUCCESS");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("ENV_AUDIT_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Audit()
        {
            EnvironmentKit kit = AssetDatabase.LoadAssetAtPath<EnvironmentKit>(KitPath);
            if (kit == null)
            {
                throw new InvalidOperationException("EnvironmentKit missing at " + KitPath);
            }

            List<string> lines = new List<string>();
            lines.Add("category\tasset\twidth\theight\tdepth\tcenterY\tshaders");
            AuditList("ruinWalls", kit.ruinWalls, lines);
            AuditList("brokenTowers", kit.brokenTowers, lines);
            AuditList("arches", kit.arches, lines);
            AuditList("pillars", kit.pillars, lines);
            AuditList("rubble", kit.rubble, lines);
            AuditList("rocks", kit.rocks, lines);
            AuditList("trees", kit.trees, lines);
            AuditList("bushes", kit.bushes, lines);
            AuditList("grass", kit.grass, lines);
            AuditList("props", kit.props, lines);

            string output = Path.Combine(Path.GetTempPath(), "opencode", "env_audit.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllLines(output, lines);
            Debug.Log("[EnvironmentAssetBuilder] Audit written to " + output);
        }

        private static void AuditList(string category, List<GameObject> prefabs, List<string> lines)
        {
            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null)
                {
                    continue;
                }

                GameObject instance = UnityEngine.Object.Instantiate(prefab);
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                string path = AssetDatabase.GetAssetPath(prefab);

                if (renderers.Length == 0)
                {
                    lines.Add(category + "\t" + path + "\tNO_RENDERER");
                    UnityEngine.Object.DestroyImmediate(instance);
                    continue;
                }

                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                string shaders = string.Join(",", renderers
                    .SelectMany(r => r.sharedMaterials)
                    .Where(m => m != null)
                    .Select(m => m.shader != null ? m.shader.name : "NULL_SHADER")
                    .Distinct()
                    .OrderBy(s => s));

                lines.Add(category + "\t" + path + "\t" +
                          bounds.size.x.ToString("F3") + "\t" +
                          bounds.size.y.ToString("F3") + "\t" +
                          bounds.size.z.ToString("F3") + "\t" +
                          bounds.center.y.ToString("F3") + "\t" +
                          shaders);

                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void Build()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (AssetDatabase.IsValidFolder(PrefabRoot))
            {
                AssetDatabase.DeleteAsset(PrefabRoot);
            }
            if (AssetDatabase.LoadAssetAtPath<EnvironmentKit>(KitPath) != null)
            {
                AssetDatabase.DeleteAsset(KitPath);
            }

            EnsureFolder(PrefabRoot);
            EnsureFolder("Assets/_Project/Data");

            ConfigureImporters();

            EnvironmentKit kit = ScriptableObject.CreateInstance<EnvironmentKit>();
            AssetDatabase.CreateAsset(kit, KitPath);

            Dictionary<string, int> counts = new Dictionary<string, int>();
            int total = 0;

            foreach (string folder in PackFolders)
            {
                string assetFolder = folder.Replace('\\', '/');
                string packLabel = GetPackLabel(assetFolder);
                string packPrefabFolder = PrefabRoot + "/" + packLabel;
                EnsureFolder(packPrefabFolder);

                string[] files = Directory.GetFiles(ToAbsolutePath(assetFolder), "*.fbx", SearchOption.TopDirectoryOnly)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                foreach (string file in files)
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    string category = Categorize(packLabel, name);
                    if (category == "ignore")
                    {
                        continue;
                    }

                    string sourcePath = ToAssetPath(file);
                    GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                    if (source == null)
                    {
                        Debug.LogWarning("[EnvironmentAssetBuilder] Could not load " + sourcePath);
                        continue;
                    }

                    GameObject instance = new GameObject(name);
                    GameObject model = UnityEngine.Object.Instantiate(source, instance.transform, false);
                    model.name = name + "_Model";
                    PrepareInstance(instance, category);

                    string prefabPath = packPrefabFolder + "/" + name + ".prefab";
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                    UnityEngine.Object.DestroyImmediate(instance);

                    if (prefab == null)
                    {
                        Debug.LogWarning("[EnvironmentAssetBuilder] Failed to save " + prefabPath);
                        continue;
                    }

                    AddToKit(kit, category, prefab);
                    counts[category] = counts.TryGetValue(category, out int current) ? current + 1 : 1;
                    total++;
                }
            }

            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = string.Join(", ", counts.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
            Debug.Log("[EnvironmentAssetBuilder] Created " + total + " wrappers (" + summary + ").");
        }

        private static void ConfigureImporters()
        {
            foreach (string folder in PackFolders)
            {
                string absolute = ToAbsolutePath(folder);
                if (!Directory.Exists(absolute))
                {
                    Debug.LogWarning("[EnvironmentAssetBuilder] Missing source folder: " + folder);
                    continue;
                }

                foreach (string file in Directory.GetFiles(absolute, "*.fbx", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = ToAssetPath(file);
                    ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                    if (importer == null)
                    {
                        continue;
                    }

                    importer.globalScale = 1f;
                    importer.useFileScale = true;
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    importer.importAnimation = false;
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.importBlendShapes = false;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.addCollider = false;
                    importer.isReadable = false;
                    importer.meshCompression = ModelImporterMeshCompression.Off;
                    importer.SaveAndReimport();
                }
            }
        }

        private static void PrepareInstance(GameObject instance, string category)
        {
            RemoveComponent<Animator>(instance);
            RemoveComponent<Animation>(instance);
            RemoveComponent<Rigidbody>(instance);

            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = EnvironmentLayer;
            }

            if (category == "trees")
            {
                RemoveAllColliders(instance);
                AddTreeCollider(instance);
                SetStaticFlags(instance, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                return;
            }

            if (category == "bushes" || category == "grass")
            {
                RemoveAllColliders(instance);
                SetStaticFlags(instance, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                return;
            }

            AddMeshColliders(instance);
            SetStaticFlags(instance, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void AddMeshColliders(GameObject instance)
        {
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                MeshCollider collider = filter.gameObject.GetComponent<MeshCollider>();
                if (collider == null)
                {
                    collider = filter.gameObject.AddComponent<MeshCollider>();
                }
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false;
            }
        }

        private static void AddTreeCollider(GameObject instance)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            CapsuleCollider capsule = instance.AddComponent<CapsuleCollider>();
            capsule.center = bounds.center;
            capsule.height = Mathf.Max(1f, bounds.size.y);
            capsule.radius = Mathf.Max(0.25f, Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.35f);
        }

        private static void RemoveAllColliders(GameObject instance)
        {
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
        }

        private static void RemoveComponent<T>(GameObject instance) where T : Component
        {
            foreach (T component in instance.GetComponentsInChildren<T>(true))
            {
                UnityEngine.Object.DestroyImmediate(component);
            }
        }

        private static void SetStaticFlags(GameObject instance, StaticEditorFlags flags)
        {
            GameObjectUtility.SetStaticEditorFlags(instance, flags);
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                if (child.gameObject != instance)
                {
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, flags);
                }
            }
        }

        private static void AddToKit(EnvironmentKit kit, string category, GameObject prefab)
        {
            switch (category)
            {
                case "ruinWalls": kit.ruinWalls.Add(prefab); break;
                case "brokenTowers": kit.brokenTowers.Add(prefab); break;
                case "arches": kit.arches.Add(prefab); break;
                case "pillars": kit.pillars.Add(prefab); break;
                case "rubble": kit.rubble.Add(prefab); break;
                case "rocks": kit.rocks.Add(prefab); break;
                case "trees": kit.trees.Add(prefab); break;
                case "bushes": kit.bushes.Add(prefab); break;
                case "grass": kit.grass.Add(prefab); break;
                default: kit.props.Add(prefab); break;
            }
        }

        private static string Categorize(string packLabel, string name)
        {
            string n = name.ToLowerInvariant();

            if (packLabel == "Quaternius_UltimateModularRuins")
            {
                if (n.StartsWith("arch_") || n.StartsWith("wall_arch"))
                {
                    return "arches";
                }
                if (n.StartsWith("wall") || n.StartsWith("curve") || n.StartsWith("support") ||
                    n.StartsWith("stairs") || n.StartsWith("bridgesection") ||
                    n.StartsWith("doors") || n.StartsWith("window"))
                {
                    return "ruinWalls";
                }
                if (n.StartsWith("column") || n.StartsWith("statue"))
                {
                    return "pillars";
                }
                if (n.StartsWith("deadtree") || n.StartsWith("tree_"))
                {
                    return "trees";
                }
                if (n.StartsWith("bush") || n == "grass")
                {
                    return "bushes";
                }
                if (n.StartsWith("brick") || n.StartsWith("pot") || n == "skull")
                {
                    return "rubble";
                }
                if (n.StartsWith("barrel") || n.StartsWith("crate") || n == "cart" || n == "chest" ||
                    n.StartsWith("torch") || n.StartsWith("flag"))
                {
                    return "props";
                }
                return "props";
            }

            if (packLabel == "Quaternius_UltimateNature")
            {
                if (n.Contains("snow") || n.StartsWith("cactus") || n.StartsWith("palm") ||
                    n.StartsWith("lily") || n.StartsWith("corn") || n.StartsWith("wheat"))
                {
                    return "ignore";
                }
                if (n.StartsWith("rock") || n.StartsWith("treestump") || n.StartsWith("woodlog"))
                {
                    return "rocks";
                }
                if (n.Contains("tree") || n.Contains("willow") || n.Contains("birch") ||
                    n.Contains("common") || n.Contains("pine") || n.Contains("dead"))
                {
                    return "trees";
                }
                if (n.StartsWith("bush") || n.StartsWith("plant") || n == "flowers")
                {
                    return "bushes";
                }
                if (n.StartsWith("grass"))
                {
                    return "grass";
                }
                return "ignore";
            }

            if (packLabel == "Kenney_CastleKit")
            {
                if (n.StartsWith("ground"))
                {
                    return "ignore";
                }
                if (n.Contains("tower"))
                {
                    return "brokenTowers";
                }
                if (n.StartsWith("wall") || n == "gate" || n == "door" || n == "metal-gate" ||
                    n.StartsWith("bridge") || n.StartsWith("stairs"))
                {
                    return "ruinWalls";
                }
                if (n.StartsWith("rocks"))
                {
                    return "rocks";
                }
                if (n.StartsWith("tree"))
                {
                    return "trees";
                }
                if (n.Contains("demolished"))
                {
                    return "rubble";
                }
                return "props";
            }

            if (packLabel == "Kenney_GraveyardKit")
            {
                if (n.StartsWith("character"))
                {
                    return "ignore";
                }
                if (n.StartsWith("crypt") || n.StartsWith("brick-wall") || n.StartsWith("stone-wall") ||
                    n.StartsWith("iron-fence") || n.StartsWith("fence"))
                {
                    return "ruinWalls";
                }
                if (n.StartsWith("column") || n.StartsWith("pillar") || n == "border-pillar" ||
                    n == "cross-column")
                {
                    return "pillars";
                }
                if (n.StartsWith("debris") || n.StartsWith("gravestone") || n.StartsWith("coffin") ||
                    n.StartsWith("urn") || n == "grave" || n == "grave-border")
                {
                    return "rubble";
                }
                if (n.StartsWith("pine") || n.StartsWith("trunk"))
                {
                    return "trees";
                }
                if (n.StartsWith("rock"))
                {
                    return "rocks";
                }
                return "props";
            }

            if (packLabel == "Kenney_NatureKit")
            {
                if (n.StartsWith("ground") || n.StartsWith("path") || n.StartsWith("bridge") ||
                    n.StartsWith("campfire") || n.StartsWith("crop") || n.StartsWith("tent") ||
                    n.StartsWith("bed") || n.StartsWith("canoe") || n.StartsWith("sign") ||
                    n.StartsWith("platform") || n.StartsWith("pot") || n.StartsWith("hanging") ||
                    n.StartsWith("lily"))
                {
                    return "ignore";
                }
                if (n.StartsWith("rock_") || n.StartsWith("cliff_") || n.StartsWith("stone_") ||
                    n.StartsWith("stump_") || n.StartsWith("log"))
                {
                    return "rocks";
                }
                if (n.StartsWith("tree_"))
                {
                    return "trees";
                }
                if (n.StartsWith("plant_") || n.StartsWith("mushroom_") || n.StartsWith("flower_"))
                {
                    return "bushes";
                }
                if (n.StartsWith("grass"))
                {
                    return "grass";
                }
                if (n.StartsWith("statue_"))
                {
                    return "pillars";
                }
                return "ignore";
            }

            return "ignore";
        }

        private static string GetPackLabel(string assetFolder)
        {
            if (assetFolder.Contains("UltimateModularRuins")) return "Quaternius_UltimateModularRuins";
            if (assetFolder.Contains("UltimateNature")) return "Quaternius_UltimateNature";
            if (assetFolder.Contains("CastleKit")) return "Kenney_CastleKit";
            if (assetFolder.Contains("NatureKit")) return "Kenney_NatureKit";
            if (assetFolder.Contains("GraveyardKit")) return "Kenney_GraveyardKit";
            return "Unknown";
        }

        private static void EnsureFolder(string path)
        {
            string normalized = path.Replace('\\', '/').TrimEnd('/');
            string[] parts = normalized.Split('/');
            string current = parts[0];

            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string ToAbsolutePath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ToAssetPath(string absolutePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string relative = absolutePath.Substring(projectRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return relative.Replace('\\', '/');
        }
    }
}
