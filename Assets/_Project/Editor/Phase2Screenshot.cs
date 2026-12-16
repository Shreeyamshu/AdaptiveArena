using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AdaptiveArena.EditorTools
{
    /// <summary>Review screenshots for the imported Phase 2 character visuals.</summary>
    public static class Phase2Screenshot
    {
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
        private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab";

        public static void CaptureBatch()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                string dir = Path.Combine(Path.GetTempPath(), "opencode", "phase2_shots");
                Directory.CreateDirectory(dir);

                Capture(dir, "player_front", new Vector3(2.4f, 1.6f, -22.2f), new Vector3(0f, 1.1f, -26f), 45f);
                Capture(dir, "player_side", new Vector3(3.2f, 1.5f, -24.6f), new Vector3(0f, 1.1f, -26f), 45f);

                GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
                GameObject enemy = null;
                if (enemyPrefab != null)
                {
                    enemy = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                    enemy.transform.position = new Vector3(0f, 0f, -18f);
                    enemy.transform.rotation = Quaternion.identity;
                }

                Capture(dir, "enemy_front", new Vector3(2.6f, 1.7f, -13.5f), new Vector3(0f, 1.1f, -18f), 45f);

                if (enemy != null) UnityEngine.Object.DestroyImmediate(enemy);

                Debug.Log("SCREENSHOT_SUCCESS " + dir);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("SCREENSHOT_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Capture(string dir, string name, Vector3 position, Vector3 lookAt, float fov)
        {
            GameObject go = new GameObject("ScreenshotCamera");
            Camera camera = go.AddComponent<Camera>();
            camera.transform.position = position;
            camera.transform.LookAt(lookAt);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 250f;
            camera.clearFlags = CameraClearFlags.Skybox;

            const int width = 1280;
            const int height = 720;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = rt;
            camera.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());

            RenderTexture.active = null;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
