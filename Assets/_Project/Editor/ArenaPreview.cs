using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace AdaptiveArena.EditorTools
{
    // Optional review media. Preview poses are isolated from the running combat scenario.
    internal static class ArenaPreview
    {
        // Export the generated samples at walking cadence for listening outside batch mode.
        internal static void ReviewFootsteps(string directory)
        {
            const int rate = 24000;
            const int gap = 8940;
            AudioClip[] clips = Resources.FindObjectsOfTypeAll<AudioClip>();
            float[] preview = new float[gap * 8];
            for (int i = 0; i < 8; i++)
            {
                string name = (i < 4 ? "Stone " : "Grass ") + (i % 4);
                AudioClip clip = Array.Find(clips, c => c.name == name);
                if (clip == null || clip.frequency != rate || clip.channels != 1 || clip.samples > gap)
                    throw new InvalidOperationException("Unexpected footstep format " + name);
                var samples = new float[clip.samples];
                if (!clip.GetData(samples, 0) || !Array.Exists(samples, s => Mathf.Abs(s) > .01f)
                    || Array.Exists(samples, s => float.IsNaN(s) || Mathf.Abs(s) >= 1))
                    throw new InvalidOperationException("Invalid footstep samples " + name);
                Array.Copy(samples, 0, preview, i*gap, samples.Length);
            }
            using (var wav = new BinaryWriter(File.Create(Path.Combine(directory, "footsteps.wav"))))
            {
                wav.Write("RIFF".ToCharArray());
                wav.Write(36 + preview.Length*2);
                wav.Write("WAVEfmt ".ToCharArray());
                wav.Write(16);
                wav.Write((short)1);
                wav.Write((short)1);
                wav.Write(rate);
                wav.Write(rate*2);
                wav.Write((short)2);
                wav.Write((short)16);
                wav.Write("data".ToCharArray());
                wav.Write(preview.Length*2);
                foreach (float sample in preview) wav.Write((short)(sample * .76f * short.MaxValue));
            }
            Debug.Log("[REVIEW] Eight footstep clips verified and exported.");
        }

        internal static System.Collections.IEnumerator RecordDuel(Camera camera, string directory)
        {
            const int fps = 24;
            var track = new VideoTrackAttributes
            {
                width = 960, height = 540, frameRate = new MediaRational(fps),
                includeAlpha = false, bitRateMode = VideoBitrateMode.High
            };
            var hero = LoadVisual("PlayerVisual");
            var foe = LoadVisual("EnemyVisual");
            var previous = RenderTexture.active;
            int oldRate = Time.captureFramerate;
            Time.captureFramerate = fps;
            var frame = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default, 4);
            var pixels = new Texture2D(960, 540, TextureFormat.RGBA32, false);
            try
            {
                // Let Unity skin meshes and animate the flames on each simulation frame.
                // The review driver advances on Editor ticks, which can share a frame.
                hero.SetFloat("Speed", 4f/6);
                foe.SetFloat("Speed", 2f/4.5f);
                using (var encoder = new MediaEncoder(Path.Combine(directory, "duel.mp4"), track))
                {
                    for (int i = 0; i < 108; i++)
                    {
                        float approach = Mathf.Clamp01(i/30f);
                        float gap = Mathf.Lerp(3.35f, .79f, approach);
                        hero.transform.parent.SetPositionAndRotation(new Vector3(-gap,0,-21), Quaternion.Euler(0,81,0));
                        foe.transform.parent.SetPositionAndRotation(new Vector3(gap,0,-21), Quaternion.Euler(0,-81,0));
                        if (i == 30)
                        {
                            hero.SetFloat("Speed", 0);
                            foe.SetFloat("Speed", 0);
                        }
                        if (i == 34) foe.SetTrigger("Attack");
                        if (i == 44) hero.SetTrigger("Hit");
                        if (i == 68) hero.SetTrigger("SwordAttack");
                        if (i == 75) foe.SetTrigger("Hit");
                        int tick = Time.frameCount;
                        do { yield return null; } while (Time.frameCount == tick);

                        camera.transform.position = new Vector3(.95f - i*.019f, 1.38f, -25.7f + 1.65f * approach);
                        camera.transform.LookAt(new Vector3(0,1.11f,-21));
                        camera.targetTexture = frame;
                        camera.Render();
                        camera.targetTexture = null;
                        RenderTexture.active = frame;
                        pixels.ReadPixels(new Rect(0,0,960,540),0,0);
                        pixels.Apply();
                        RenderTexture.active = previous;
                        if (!encoder.AddFrame(pixels))
                            throw new InvalidOperationException("Duel recording failed at frame " + i);
                        if (i == 14 || i == 44 || i == 75)
                            File.WriteAllBytes(Path.Combine(directory, $"pose-{i}.png"), pixels.EncodeToPNG());
                    }
                }
                Debug.Log("[REVIEW] Staged duel exported at 24 fps.");
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Time.captureFramerate = oldRate;
                RenderTexture.ReleaseTemporary(frame);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(hero.transform.parent.gameObject);
                UnityEngine.Object.DestroyImmediate(foe.transform.parent.gameObject);
            }
        }

        private static Animator LoadVisual(string name)
        {
            string path = "Assets/_Project/Prefabs/Characters/" + name + ".prefab";
            var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            return root.GetComponentInChildren<Animator>();
        }
    }
}
