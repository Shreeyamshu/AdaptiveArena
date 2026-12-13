using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AdaptiveArena.EditorTools
{
    public static class Phase1_5Screenshot
    {
        private const string ScenePath = "Assets/_Project/Scenes/Arena.unity";

        public static void CaptureBatch()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                string dir = Path.Combine(Path.GetTempPath(), "opencode", "arena_shots");
                Directory.CreateDirectory(dir);

                Capture(dir, "overview", new Vector3(0f, 14f, -30f), new Vector3(0f, 3f, 5f), 60f);
                Capture(dir, "centre", new Vector3(0f, 6f, -22f), new Vector3(0f, 3f, 20f), 65f);
                Capture(dir, "gate", new Vector3(0f, 4.5f, 18f), new Vector3(0f, 3f, 32f), 55f);
                Capture(dir, "west", new Vector3(-26f, 8f, -24f), new Vector3(0f, 3f, 0f), 60f);
                Capture(dir, "east", new Vector3(26f, 8f, 24f), new Vector3(0f, 3f, 0f), 60f);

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
