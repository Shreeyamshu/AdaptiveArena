using System;
using System.IO;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Managers;
using AdaptiveArena.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Style = AdaptiveArena.Data.PlaystyleProfile.Style;

namespace AdaptiveArena.EditorTools
{
    /// <summary>Phase 3A scene contract and deterministic profile calculations.</summary>
    public static class Phase3Validator
    {
        public static void ValidateBatch()
        {
            try
            {
                ValidateScene();
                var defaults = ScriptableObject.CreateInstance<PlaystyleSettings>();
                try { ValidateProfiles(defaults); }
                finally { Object.DestroyImmediate(defaults); }
                Debug.Log("PHASE3_VALIDATION_PASS");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogError("PHASE3_VALIDATION_FAIL " + error);
                EditorApplication.Exit(1);
            }
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
            Debug.Log("[PASS] " + label);
        }

        private static void ValidateScene()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Arena.unity");
            var observers = Object.FindObjectsOfType<PlaystyleProfiler>(true);
            Check(observers.Length == 1 && observers[0].isActiveAndEnabled, "One active profiler");
            var fields = new SerializedObject(observers[0]);
            Object Read(string name) => fields.FindProperty(name).objectReferenceValue;
            var player = Object.FindObjectOfType<PlayerTelemetry>();
            Check(player && Read("telemetrySource") == player && player is IPlayerTelemetryReader,
                "Profiler uses the scene player's telemetry reader");
            Check(Read("waves") is WaveManager manager && manager == Object.FindObjectOfType<WaveManager>(),
                "Profiler observes the existing wave manager");
            Check(Read("gun") is RangedWeapon gun && Read("sword") is MeleeWeapon sword &&
                gun.transform.root == player.transform && sword.transform.root == player.transform &&
                gun.Cooldown > 0 && sword.Cooldown > 0 && !float.IsInfinity(gun.Cooldown) &&
                !float.IsInfinity(sword.Cooldown), "Player weapon references and cooldowns");
            Check(Read("settings") is PlaystyleSettings settings && settings.IsValid &&
                AssetDatabase.Contains(settings), "Persistent profile tuning with valid bounds");
            var hud = new SerializedObject(Object.FindObjectOfType<HUDController>());
            Check(hud.FindProperty("profiler").objectReferenceValue == observers[0], "F3 profile wiring");
            Check(hud.FindProperty("telemetryPanel").objectReferenceValue is GameObject panel &&
                !panel.activeSelf && hud.FindProperty("telemetryText").objectReferenceValue is UnityEngine.UI.Text label &&
                label.transform.IsChildOf(panel.transform), "F3 panel starts hidden and owns its readout");
            var api = typeof(IPlayerTelemetryReader).GetMethods();
            Check(api.Length == 2 && Array.TrueForAll(api, m => m.Name == "get_ResetVersion" ||
                m.Name == "Capture" && m.ReturnType == typeof(TelemetrySnapshot)), "Read-only interface");
            const string scripts = "Assets/_Project/Scripts/";
            foreach (string file in Directory.GetFiles(scripts + "AI", "*.cs", SearchOption.AllDirectories))
                Check(!File.ReadAllText(file).Contains("PlayerTelemetry"), Path.GetFileName(file) + " telemetry isolation");
            Check(!File.ReadAllText(scripts + "Enemies/BasicEnemy.cs").Contains("PlayerTelemetry"),
                "BasicEnemy telemetry isolation");
        }

        private static void ValidateProfiles(PlaystyleSettings tuning)
        {
            PlaystyleProfile Sample(int shots, int swings, PlaystyleProfile prior = default,
                float gun = .25f, float sword = .55f)
            {
                var end = new TelemetrySnapshot(0, shots, 0, swings, 0, 0, 0, 100, 100, 0, 0, 0);
                return new PlaystyleProfile(1, 0, 10, default, end, gun, sword, tuning, prior);
            }

            var empty = Sample(0, 0);
            Check(empty.Classification == Style.InsufficientData && empty.Confidence == 0 &&
                empty.MeleeAccuracy == 0 && empty.RangedAccuracy == 0 && empty.AverageHitDistance == 0,
                "Empty wave and zero denominators");
            Check(Sample(5, 0).Classification == Style.InsufficientData, "Below six attempts");
            var ranged = Sample(6, 0);
            Check(ranged.Classification == Style.Ranged && ranged.Confidence == .5f,
                "Gun-only at minimum evidence");
            Check(Sample(0, 12).Classification == Style.Melee && Sample(0, 90).Confidence == 1,
                "Sword-only and bounded confidence");
            Check(Sample(11, 5).Classification == Style.Balanced &&
                Mathf.Approximately(Sample(11, 5).RangedShare, .5f), "Equal cooldown-weighted use");
            Check(Mathf.Approximately(Sample(8, 4).RangedShare, Sample(80, 40).RangedShare),
                "Preference independent of volume");
            Check(Sample(7, 3, default, 1, 1).Classification == Style.Ranged &&
                Sample(3, 7, default, 1, 1).Classification == Style.Melee, "Inclusive entry thresholds");
            var reversal = Sample(0, 12, ranged);
            Check(reversal.Classification == Style.Ranged &&
                Mathf.Approximately(reversal.SmoothedRangedShare, .6f), "Hysteresis retains prior at 60 percent");
            var mixed = Sample(0, 12, reversal);
            Check(mixed.Classification == Style.Balanced &&
                Sample(0, 12, mixed).Classification == Style.Melee, "Sustained change travels through balanced");
            Check(Sample(1, 0, ranged).Classification == Style.InsufficientData, "Sparse wave has no decision");
            Check(Sample(7, 0, default, 0).Classification == Style.InsufficientData, "Invalid cooldown fallback");

            var start = new TelemetrySnapshot(2, 8, 3, 2, 1, 1, 10, 90, 100, 4, 20, 4);
            var end = new TelemetrySnapshot(2, 12, 5, 5, 3, 5, 30, 70, 100, 9, 38, 10);
            var wave = new PlaystyleProfile(2, 3, 10, start, end, .25f, .55f, tuning, default);
            Check(wave.Wave == 2 && wave.Defeats == 3 && wave.Shots == 4 && wave.Swings == 3 &&
                wave.MeleeHits == 4 && wave.RangedAccuracy == .5f && Mathf.Approximately(wave.MeleeAccuracy, 2f/3),
                "Per-wave deltas and successful swings versus target hits");
            Check(wave.DamageTaken == 20 && wave.HealthFraction == .7f && wave.MovementFraction == .5f &&
                wave.AverageHitDistance == 3, "Health, movement and distance from sums and sample counts");
            Check(wave.Classification == Sample(4, 3).Classification, "Performance separate from weapon preference");
            Check(new PlaystyleProfile(2, 3, 10, default, end, .25f, .55f, tuning, ranged).Wave == 0,
                "Cross-reset deltas rejected");

            var config = new SerializedObject(tuning);
            config.FindProperty("minimumAttacks").intValue = 10;
            config.FindProperty("dominance").floatValue = .8f;
            config.ApplyModifiedPropertiesWithoutUndo();
            Check(Sample(9, 0).Classification == Style.InsufficientData &&
                Sample(7, 3, default, 1, 1).Classification == Style.Balanced, "Configurable minimum and dominance");
        }
    }
}
