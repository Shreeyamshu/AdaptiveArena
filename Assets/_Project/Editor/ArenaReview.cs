using System;
using System.IO;
using System.Collections;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using AdaptiveArena.Managers;

namespace AdaptiveArena.EditorTools
{
    /// <summary>Repeatable Play Mode renders from the game camera, plus route checks.</summary>
    [InitializeOnLoad]
    public static class ArenaReview
    {
        private const string OutputKey = "AdaptiveArena.ReviewDirectory";

        private static IEnumerator checks;

        static ArenaReview()
        {
            EditorApplication.update += CaptureWhenReady;
        }

        public static void CaptureBatch()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-reviewDir");
            if (index < 0 || index + 1 == args.Length)
                throw new ArgumentException("Supply -reviewDir followed by an output directory.");
            Directory.CreateDirectory(args[index + 1]);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Arena.unity");
            SessionState.SetString(OutputKey, args[index + 1]);
            EditorApplication.EnterPlaymode();
        }

        private static void CaptureWhenReady()
        {
            if (!EditorApplication.isPlaying || Time.timeSinceLevelLoad < 2.5f) return;
            string directory = SessionState.GetString(OutputKey, "");
            if (directory.Length == 0) return;
            try
            {
                if (Time.timeSinceLevelLoad > 40) throw new TimeoutException("Arena review timed out.");
                if (checks == null) checks = Review(directory);
                if (checks.MoveNext()) return;
                SessionState.EraseString(OutputKey);
                Debug.Log("ARENA_REVIEW_PASS " + directory);
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                SessionState.EraseString(OutputKey);
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static IEnumerator Review(string directory)
        {
            Camera camera = Camera.main;
            if (camera == null || camera.clearFlags != CameraClearFlags.Skybox)
                throw new InvalidOperationException("Scene sky is missing.");
            foreach (Renderer renderer in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                foreach (Material material in renderer.sharedMaterials)
                    if (material != null && !material.shader.isSupported)
                        throw new InvalidOperationException("Unsupported shader on " + renderer.name);
            }
            CaptureViews(camera, directory);
            WaveManager waves = UnityEngine.Object.FindObjectOfType<WaveManager>();
            if (waves.CurrentWaveNumber != 1 || waves.EnemiesAlive == 0)
                throw new InvalidOperationException("Wave 1 did not spawn enemies.");
            CheckRoutes();
            ThirdPersonCamera orbit = camera.GetComponent<ThirdPersonCamera>();
            PlayerMotor player = orbit.Target.GetComponent<PlayerMotor>();
            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            PlayerTelemetry telemetry = player.GetComponent<PlayerTelemetry>();
            AudioSource[] audio = player.GetComponents<AudioSource>();
            if (audio.Length != 2 || !Array.Exists(audio, source => source.loop && source.clip != null))
                throw new InvalidOperationException("Ambient and one-shot audio wiring missing.");
            Renderer body = player.transform.Find("PlayerBody").GetComponentInChildren<SkinnedMeshRenderer>();
            orbit.SetFirstPerson(true);
            if (body.enabled) throw new InvalidOperationException("First-person occlusion.");
            orbit.SetFirstPerson(false);
            orbit.ResetView();
            if (!body.enabled) throw new InvalidOperationException("Third-person player hidden.");
            Debug.Log("[REVIEW] Camera modes passed");

            // Use the normal manager, spawner and weapons. Only the small in-memory fixture
            // and target positions differ from a normal run.
            waves.StopRun();
            if (!waves.ApplyWaveDefinitions(new[] {
                new WaveDefinition(2, .1f, 2, 0),
                new WaveDefinition(1, .1f, 1, 0),
                new WaveDefinition(1, .1f, 1, 0) }))
                throw new InvalidOperationException("Test configuration rejected.");
            waves.StartRun();
            player.TeleportTo(new Vector3(-33,0,0), Quaternion.identity);
            while (waves.EnemiesAlive < 2) yield return null;
            player.TeleportTo(new Vector3(0,0,-26), Quaternion.identity);
            orbit.ResetView();
            EnemyHealth[] enemies = UnityEngine.Object.FindObjectsOfType<EnemyHealth>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i].transform.position.x < 0)
                    throw new InvalidOperationException("Spawned in occupied alcove.");
                Place(enemies[i], new Vector3(i == 0 ? -.75f : .75f, 0,-24.4f));
            }
            Animator hero = player.GetComponentInChildren<Animator>();
            Animator monster = enemies[0].GetComponentInChildren<Animator>();
            CheckAnimation(hero, 4f / 6f, "SwordAttack");
            CheckAnimation(monster, 2f / 4.5f, "Attack");
            switcher.Select(1);
            Physics.SyncTransforms();
            camera.transform.position = new Vector3(-3.2f, 1.5f, -25.6f);
            camera.transform.LookAt(new Vector3(0, 1f, -24.8f));
            Render(camera, directory, "encounter");
            if (!enemies[0].GetComponent<BasicEnemy>().TryAttackPlayer())
                throw new InvalidOperationException("Demon did not attack at close range.");
            CheckAction(monster, "Attack");
            CheckAction(hero, "Hit");
            int strikeFrame = Time.frameCount;
            while (Time.frameCount == strikeFrame) yield return null;
            camera.transform.position = new Vector3(1.75f, 1.65f, -27.65f);
            camera.transform.LookAt(new Vector3(0, 1.07f, -24.6f));
            Render(camera, directory, "strike");
            orbit.ResetView();
            if (!switcher.CurrentWeapon.TryUse(telemetry) || telemetry.MeleeHits != 2 ||
                telemetry.SuccessfulSwings != 1 || telemetry.MeleeAccuracy != 1)
                throw new InvalidOperationException("Multi-target swing counted incorrectly.");
            CheckAction(hero, "SwordAttack");
            CheckAction(monster, "Hit");
            Debug.Log("[REVIEW] Both attack and reaction pairs passed via live gameplay events.");
            Debug.Log("[REVIEW] Occupied alcove fallback and two-target melee passed");
            while (!switcher.CurrentWeapon.IsReady) yield return null;
            switcher.CurrentWeapon.TryUse(telemetry);
            switcher.Select(0);
            while (waves.State != WaveManager.RunState.RunComplete)
            {
                yield return null;
                if (!switcher.CurrentWeapon.IsReady) continue;
                foreach (EnemyHealth enemy in UnityEngine.Object.FindObjectsOfType<EnemyHealth>())
                {
                    if (!enemy.IsAlive) continue;
                    Place(enemy, new Vector3(0,0,-18));
                    Physics.SyncTransforms();
                    camera.transform.LookAt(enemy.transform.position + Vector3.up);
                    int hits = telemetry.RangedHits;
                    if (!switcher.CurrentWeapon.TryUse(telemetry) || telemetry.RangedHits != hits + 1)
                    {
                        Physics.Raycast(camera.transform.position, camera.transform.forward, out RaycastHit hit,
                            100f, LayerMask.GetMask("Enemy", "Environment"));
                        throw new InvalidOperationException($"Wave {waves.CurrentWaveNumber} shot {hits + 1} missed. " +
                            $"First collider: {hit.collider}, alive: {hit.collider?.GetComponent<EnemyHealth>()?.IsAlive}.");
                    }
                    if (!switcher.CurrentWeapon.GetComponentInChildren<Light>().enabled ||
                        player.GetComponentInChildren<ParticleSystem>().particleCount == 0)
                        throw new InvalidOperationException("Missing flash or impact.");
                    break;
                }
            }
            if (waves.LastRunSummary.RangedHits != 6 || waves.LastRunSummary.EnemiesDefeated != 4)
                throw new InvalidOperationException("Run summary missing killing hit.");
            Debug.Log("[REVIEW] Zero intermissions, six gun hits, feedback and final summary passed");
            waves.RestartRun();
            while (waves.EnemiesAlive == 0) yield return null;
            if (telemetry.SuccessfulSwings != 0 || telemetry.RangedHits != 0)
                throw new InvalidOperationException("Restart retained previous combat data.");
            PlayerHealth health = player.GetComponent<PlayerHealth>();
            health.TakeDamage(health.MaxHealth, player.transform.position, Vector3.up, null);
            float frozen = telemetry.TimeAlive;
            int frame = Time.frameCount;
            while (Time.frameCount < frame + 3) yield return null;
            if (telemetry.TimeAlive != frozen || waves.State != WaveManager.RunState.PlayerDead)
                throw new InvalidOperationException("Survival time advanced after death.");
            Debug.Log("[REVIEW] Restart and survival clock passed");
            ArenaPreview.ReviewFootsteps(directory);
            if (Array.IndexOf(System.Environment.GetCommandLineArgs(), "-duelPreview") >= 0)
            {
                // Keep the last live gun tracer and corpse out of the isolated preview.
                foreach (Renderer part in player.GetComponentsInChildren<Renderer>(true))
                    part.enabled = false;
                var duel = ArenaPreview.RecordDuel(camera, directory);
                while (duel.MoveNext()) yield return null;
            }
        }

        private static void CheckAnimation(Animator animator, float walkSpeed, string attack)
        {
            if (animator.applyRootMotion)
                throw new InvalidOperationException("Locomotion must stay on the gameplay root.");
            Transform foot = Array.Find(animator.GetComponentsInChildren<Transform>(), t => t.name == "Foot.L");
            if (!foot) throw new InvalidOperationException("Rig missing left foot.");
            animator.SetFloat("Speed", walkSpeed);
            animator.Play("Locomotion", 0, .1f);
            animator.Update(0);
            Vector3 start = foot.position;
            animator.Play("Locomotion", 0, .55f);
            animator.Update(0);
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            foreach (var info in clips)
                Debug.Log($"[REVIEW] {info.clip.name}, loop {info.clip.isLooping}, weight {info.weight}, stride {Vector3.Distance(start,foot.position)}");
            if (!Array.Exists(clips, c => c.weight > .99f && c.clip.name.EndsWith("Walk") && c.clip.isLooping)
                || Vector3.Distance(start, foot.position) < .025f)
                throw new InvalidOperationException("Walk cycle failed on " + animator.name);
            animator.SetFloat("Speed", 1);
            animator.Update(.05f);
            if (!Array.Exists(animator.GetCurrentAnimatorClipInfo(0), c => c.weight > .99f &&
                c.clip.name.EndsWith("Run") && c.clip.isLooping))
                throw new InvalidOperationException("Run cycle failed on " + animator.name);
            animator.SetFloat("Speed", 0);
            foreach (string action in new[] { attack, "Hit" })
            {
                animator.SetTrigger(action);
                bool entered = false;
                for (int i = 0; i < 90; i++)
                {
                    animator.Update(1f/30);
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    if (state.IsName(action)) entered = true;
                    if (entered && state.IsName("Locomotion")) break;
                }
                if (!entered || !animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"))
                    throw new InvalidOperationException(animator.name + " failed " + action + " or recovery.");
            }
            Debug.Log("[REVIEW] " + animator.name + " walk motion, run, " + attack + ", Hit and recovery passed.");
        }

        private static void CheckAction(Animator animator, string action)
        {
            for (int i = 0; i < 6; i++) animator.Update(1f/30);
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName(action))
                throw new InvalidOperationException(animator.name + " missed gameplay event " + action);
        }

        private static void Place(EnemyHealth enemy, Vector3 position)
        {
            enemy.GetComponent<BasicEnemy>().enabled = false;
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            agent.isStopped = true;
            if (!agent.Warp(position)) throw new InvalidOperationException("Target placement failed.");
            enemy.transform.rotation = Quaternion.LookRotation(new Vector3(-position.x, 0, -26 - position.z));
        }

        private static void CaptureViews(Camera camera, string directory)
        {
            Canvas canvas = GameObject.Find("HUD Canvas").GetComponent<Canvas>();
            canvas.worldCamera = camera;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.planeDistance = 0.2f;
            Render(camera, directory, "gameplay");
            canvas.enabled = false;
            camera.transform.SetPositionAndRotation(new Vector3(0, 3.2f, -21), Quaternion.Euler(5, 0, 0));
            Render(camera, directory, "court");
            camera.transform.position = new Vector3(-22, 7, -20);
            camera.transform.LookAt(new Vector3(3, 2, 6));
            Render(camera, directory, "west");
            camera.transform.position = new Vector3(0, 14, -30);
            camera.transform.LookAt(new Vector3(0, 3, 5));
            Render(camera, directory, "overview");
            camera.transform.position = new Vector3(2, 2, 16);
            camera.transform.LookAt(new Vector3(0, 4, 32));
            Render(camera, directory, "gate");
            camera.transform.position = new Vector3(25.9f, 1.6f, 10.8f);
            camera.transform.LookAt(new Vector3(26.6f, 2.9f, 23));
            Render(camera, directory, "abbey");
        }

        private static void CheckRoutes()
        {
            Vector3 spawn = GameObject.Find("PlayerSpawnPoint").transform.position;
            var path = new NavMeshPath();
            foreach (Transform point in GameObject.Find("PatrolPoints").transform)
                CheckRoute(point, spawn, path);
            CheckRoute(GameObject.Find("MinionSpawnPoint_Left").transform, spawn, path);
            CheckRoute(GameObject.Find("MinionSpawnPoint_Right").transform, spawn, path);
        }

        private static void CheckRoute(Transform point, Vector3 spawn, NavMeshPath path)
        {
            if (!NavMesh.SamplePosition(point.position, out NavMeshHit hit, 1f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(hit.position, spawn, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete)
                throw new InvalidOperationException("Unreachable route from " + point.name);
            Debug.Log("[ROUTE] " + point.name + " to player spawn");
        }

        internal static void Render(Camera camera, string directory, string name)
        {
            RenderTexture target = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default, 4);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(pixels);
            }
        }
    }
}
