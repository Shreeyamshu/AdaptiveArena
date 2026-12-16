using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AdaptiveArena.EditorTools
{
    /// <summary>
    /// Imports the approved CC0 Quaternius subsets and builds the Phase 2
    /// character visuals (Animator Controllers + visual prefabs). Only the
    /// selected Warrior and Orc files are used; the rest of each pack is not
    /// imported.
    /// </summary>
    public static class CharacterAssetBuilder
    {
        private const string RpgFolder = "Assets/ThirdParty/Quaternius/RPGCharacters";
        private const string MonsterFolder = "Assets/ThirdParty/Quaternius/UltimateMonsters";
        private const string PlayerControllerPath = "Assets/_Project/Animations/Player/Player.controller";
        private const string EnemyControllerPath = "Assets/_Project/Animations/Enemy/Enemy.controller";
        private const string PlayerVisualPath = "Assets/_Project/Prefabs/Characters/PlayerVisual.prefab";
        private const string EnemyVisualPath = "Assets/_Project/Prefabs/Characters/EnemyVisual.prefab";

        private static readonly string WarriorPath = RpgFolder + "/Warrior.fbx";
        private static readonly string SwordPath = RpgFolder + "/Warrior_Sword.fbx";
        private static readonly string OrcPath = MonsterFolder + "/Orc.fbx";

        [MenuItem("Adaptive Arena/Build Phase 2 Character Assets", priority = 1)]
        public static void BuildMenu()
        {
            Build();
            EditorUtility.DisplayDialog("Adaptive Arena",
                "Phase 2 character assets generated.", "OK");
        }

        public static void BuildBatch()
        {
            try
            {
                Build();
                AssetDatabase.SaveAssets();
                Debug.Log("CHARACTER_BUILD_SUCCESS");
                EditorApplication.Exit(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("CHARACTER_BUILD_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static void DiagnoseBatch()
        {
            try
            {
                ConfigureImports();
                LogContents(WarriorPath);
                LogContents(OrcPath);
                LogContents(SwordPath);
                LogPrefab(PlayerVisualPath);
                LogPrefab(EnemyVisualPath);
                LogBones(PlayerVisualPath);
                Debug.Log("CHARACTER_DIAGNOSE_SUCCESS");
                EditorApplication.Exit(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("CHARACTER_DIAGNOSE_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void LogBones(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("BONES " + path);
            Transform[] transforms = prefab.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in transforms)
            {
                string n = t.name;
                if (n.IndexOf("Hand", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Weapon", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Arm", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Sword", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                sb.Append("  ").Append(n)
                  .Append(" local=").Append(t.localPosition.ToString("F3"))
                  .Append(" world=").Append(t.position.ToString("F3"))
                  .AppendLine();
            }
            Debug.Log(sb.ToString());
        }

        private static void LogPrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.Log("PREFAB MISSING " + path);
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("PREFAB " + path);
            Transform[] transforms = prefab.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in transforms)
            {
                sb.Append("  ").Append(t.name);
                MeshFilter filter = t.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                {
                    sb.Append(" mesh=").Append(filter.sharedMesh.name);
                }
                MeshRenderer renderer = t.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    sb.Append(" mats=");
                    foreach (Material m in renderer.sharedMaterials)
                    {
                        sb.Append(m != null ? m.name + "(" + m.shader.name + ")" : "null").Append(',');
                    }
                }
                sb.AppendLine();
            }
            Debug.Log(sb.ToString());
        }

        private static void LogContents(string path)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("CONTENTS " + path);
            foreach (Object asset in assets)
            {
                sb.AppendLine("  " + asset.GetType().Name + " : " + asset.name);
                if (asset is AnimationClip clip)
                {
                    sb.AppendLine("      length=" + clip.length.ToString("0.00") + " legacy=" + clip.legacy);
                }
            }
            Debug.Log(sb.ToString());
        }

        private static void ConfigureImports()
        {
            ConfigureModel(WarriorPath);
            ConfigureModel(SwordPath);
            ConfigureModel(OrcPath);
            AssetDatabase.Refresh();
        }

        private static void ConfigureModel(string path)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[CharacterAssetBuilder] Missing model: " + path);
                return;
            }

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }
            if (importer.importCameras)
            {
                importer.importCameras = false;
                changed = true;
            }
            if (importer.importLights)
            {
                importer.importLights = false;
                changed = true;
            }
            if (importer.importBlendShapes)
            {
                importer.importBlendShapes = false;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static void Build()
        {
            ConfigureImports();

            AnimationClip warriorIdle = FindClip(WarriorPath, "Idle");
            AnimationClip warriorWalk = FindClip(WarriorPath, "Walk");
            AnimationClip warriorRun = FindClip(WarriorPath, "Run");
            AnimationClip warriorSword = FindClip(WarriorPath, "Sword_Attack");
            AnimationClip warriorGun = FindClip(WarriorPath, "Punch");
            AnimationClip warriorDeath = FindClip(WarriorPath, "Death");

            AnimationClip orcIdle = FindClip(OrcPath, "Idle");
            AnimationClip orcWalk = FindClip(OrcPath, "Walk");
            AnimationClip orcRun = FindClip(OrcPath, "Run");
            AnimationClip orcAttack = FindClip(OrcPath, "Punch");
            AnimationClip orcDeath = FindClip(OrcPath, "Death");

            Require(warriorIdle, "Warrior Idle");
            Require(warriorWalk, "Warrior Walk");
            Require(warriorRun, "Warrior Run");
            Require(warriorSword, "Warrior Sword_Attack");
            Require(warriorGun, "Warrior Punch");
            Require(warriorDeath, "Warrior Death");
            Require(orcIdle, "Orc Idle");
            Require(orcWalk, "Orc Walk");
            Require(orcRun, "Orc Run");
            Require(orcAttack, "Orc Punch");
            Require(orcDeath, "Orc Death");

            EnsureFolder("Assets/_Project/Animations/Player");
            EnsureFolder("Assets/_Project/Animations/Enemy");
            EnsureFolder("Assets/_Project/Prefabs/Characters");

            BuildPlayerController(warriorIdle, warriorWalk, warriorRun, warriorGun, warriorSword, warriorDeath);
            BuildEnemyController(orcIdle, orcWalk, orcRun, orcAttack, orcDeath);
            BuildVisualPrefabs();
        }

        private static void BuildPlayerController(
            AnimationClip idle, AnimationClip walk, AnimationClip run,
            AnimationClip gunAttack, AnimationClip swordAttack, AnimationClip death)
        {
            AssetDatabase.DeleteAsset(PlayerControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(PlayerControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("GunAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("SwordAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            BlendTree locomotion = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locomotion, controller);
            locomotion.AddChild(idle, 0f);
            locomotion.AddChild(walk, 0.4f);
            locomotion.AddChild(run, 0.8f);

            AnimatorState moveState = machine.AddState("Locomotion");
            moveState.motion = locomotion;
            moveState.writeDefaultValues = true;
            machine.defaultState = moveState;

            AnimatorState gunState = machine.AddState("GunAttack");
            gunState.motion = gunAttack;

            AnimatorState swordState = machine.AddState("SwordAttack");
            swordState.motion = swordAttack;

            AnimatorState deathState = machine.AddState("Death");
            deathState.motion = death;

            AddTriggerTransition(machine, gunState, "GunAttack");
            AddTriggerTransition(machine, swordState, "SwordAttack");

            AnimatorStateTransition toDeath = machine.AddAnyStateTransition(deathState);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.hasExitTime = false;
            toDeath.duration = 0.15f;
            toDeath.canTransitionToSelf = false;

            EditorUtility.SetDirty(controller);
        }

        private static void BuildEnemyController(
            AnimationClip idle, AnimationClip walk, AnimationClip run,
            AnimationClip attack, AnimationClip death)
        {
            AssetDatabase.DeleteAsset(EnemyControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(EnemyControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            BlendTree locomotion = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locomotion, controller);
            locomotion.AddChild(idle, 0f);
            locomotion.AddChild(walk, 0.35f);
            locomotion.AddChild(run, 0.8f);

            AnimatorState moveState = machine.AddState("Locomotion");
            moveState.motion = locomotion;
            machine.defaultState = moveState;

            AnimatorState attackState = machine.AddState("Attack");
            attackState.motion = attack;

            AnimatorState deathState = machine.AddState("Death");
            deathState.motion = death;

            AddTriggerTransition(machine, attackState, "Attack");

            AnimatorStateTransition toDeath = machine.AddAnyStateTransition(deathState);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.hasExitTime = false;
            toDeath.duration = 0.15f;
            toDeath.canTransitionToSelf = false;

            EditorUtility.SetDirty(controller);
        }

        private static void AddTriggerTransition(AnimatorStateMachine machine, AnimatorState target, string trigger)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(target);
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            transition.hasExitTime = false;
            transition.duration = 0.08f;
            transition.canTransitionToSelf = false;
        }

        private static void BuildVisualPrefabs()
        {
            AnimationClip warriorDeath = FindClip(WarriorPath, "Death");
            AnimationClip orcDeath = FindClip(OrcPath, "Death");

            BuildPrefab(WarriorPath, PlayerVisualPath, PlayerControllerPath, "PlayerBody", 1.9f, warriorDeath);
            BuildPrefab(OrcPath, EnemyVisualPath, EnemyControllerPath, "EnemyBody", 2.0f, orcDeath);
        }

        private static void BuildPrefab(string modelPath, string prefabPath, string controllerPath,
            string rootName, float targetHeight, AnimationClip deathClip)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogError("[CharacterAssetBuilder] Could not load model " + modelPath);
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = rootName;
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;

            RemoveColliders(instance);
            NormaliseTransform(instance, targetHeight);
            AssignMaterials(instance, modelPath);

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Keep the imported hierarchy under an explicit visual root so the
            // first-person camera can hide all renderers by name.
            GameObject wrapper = new GameObject(rootName);
            instance.name = rootName + "_Model";
            instance.transform.SetParent(wrapper.transform, false);

            PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            Object.DestroyImmediate(wrapper);

            Debug.Log("[CharacterAssetBuilder] Built " + prefabPath + " (death clip "
                + (deathClip != null ? deathClip.length.ToString("0.00") : "?") + "s)");
        }

        private static void NormaliseTransform(GameObject instance, float targetHeight)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            float height = bounds.size.y;
            if (height <= 0.001f) return;

            float scale = targetHeight / height;
            instance.transform.localScale *= scale;

            // Recompute to place feet on y = 0.
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            instance.transform.position -= new Vector3(0f, bounds.min.y, 0f);
        }

        private static void AssignMaterials(GameObject instance, string modelPath)
        {
            bool isRpg = modelPath.StartsWith(RpgFolder);
            Material body = EnsureCharacterMaterial(
                isRpg ? "M_Warrior" : "M_Orc",
                isRpg ? RpgFolder + "/Warrior_Texture.png" : MonsterFolder + "/Atlas_Monsters.png");
            Material sword = EnsureCharacterMaterial("M_WarriorSword", RpgFolder + "/Warrior_Sword_Texture.png");

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    bool isSword = materials[m] != null &&
                        materials[m].name.IndexOf("Sword", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    materials[m] = isSword ? sword : body;
                }
                renderers[i].sharedMaterials = materials;
            }
        }

        private static Material EnsureCharacterMaterial(string name, string texturePath)
        {
            const string materialFolder = "Assets/_Project/Materials";
            EnsureFolder(materialFolder);

            string path = materialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            material.shader = Shader.Find("Standard");
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Glossiness", 0.08f);
            material.SetFloat("_Metallic", 0f);
            if (texture != null)
            {
                material.SetTexture("_MainTex", texture);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void RemoveColliders(GameObject instance)
        {
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Object.DestroyImmediate(colliders[i]);
            }
        }

        private static AnimationClip FindClip(string path, string name)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (Object asset in assets)
            {
                if (!(asset is AnimationClip clip)) continue;
                if (clip.name.StartsWith("__preview__")) continue;
                if (clip.name == name || clip.name.EndsWith("|" + name))
                {
                    return clip;
                }
            }

            return null;
        }

        private static void Require(AnimationClip clip, string label)
        {
            if (clip == null)
            {
                Debug.LogError("[CharacterAssetBuilder] Missing animation clip: " + label);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
