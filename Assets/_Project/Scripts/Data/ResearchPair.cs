using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>Two runs of the same waves, in either order. Only finished trials are exported.</summary>
    public sealed class ResearchPair
    {
        private readonly IPlayerTelemetryReader reader;
        private readonly bool adaptiveFirst;
        private readonly string id = Guid.NewGuid().ToString("N");
        private readonly List<string> runs = new List<string> {
            "pair_id,trial,mode,outcome,deaths,waves_cleared,defeats,run_seconds,health,max_health,damage_received,shots,gun_hits,swings,successful_swings,melee_hits"
        };
        private readonly List<string> waves = new List<string> {
            "pair_id,trial,mode,wave,outcome,wave_seconds,health,max_health,damage_received,defeats,shots,gun_hits,swings,successful_swings,melee_hits,moving_seconds,mean_hit_distance,observed_style,confidence,decision_style,reason,pressure,baseline_total,active_cap,break_seconds,baseline_interval,planned_interval,planned_basic,planned_rushers,planned_casters,spawned_basic,spawned_rushers,spawned_casters"
        };
        private TelemetrySnapshot start;
        private float waveStart;
        private int epoch;
        private bool invalid;
        private string firstResult;

        public string DirectoryPath { get; }
        public int Trial { get; private set; } = 1;
        public bool Adaptive => Trial == 1 ? adaptiveFirst : !adaptiveFirst;
        public string Mode => Adaptive ? "Adaptive" : "Standard";
        public bool Finished { get; private set; }
        public string Display { get; private set; }

        public ResearchPair(IPlayerTelemetryReader reader, bool adaptiveFirst, string root)
        {
            this.reader = reader;
            this.adaptiveFirst = adaptiveFirst;
            DirectoryPath = Path.Combine(root, id);
        }

        public void BeginRun()
        {
            if (Finished) Trial++;
            Finished = false;
            epoch = reader.ResetVersion;
            Display = $"RESEARCH    {Trial} / 2     •     {Mode.ToUpperInvariant()}";
        }

        public void BeginWave()
        {
            start = reader.Capture();
            waveStart = Time.time;
        }

        public void EndWave(AdaptiveWavePlan plan, WaveDefinition baseline, int spawned,
            int defeats, PlaystyleProfile observed, bool died)
        {
            var end = reader.Capture();
            if (end.ResetVersion != epoch) { invalid = true; return; }
            int rush = 0, cast = 0;
            for (int i = 0; i < spawned; i++)
            {
                var role = plan.RoleAt(i);
                if (role == EnemyRole.Rusher) rush++;
                if (role == EnemyRole.Caster) cast++;
            }
            int samples = end.DistanceSamples - start.DistanceSamples;
            waves.Add(Row(id, Trial, Mode, plan.Wave, died ? "Death" : "Cleared", Time.time - waveStart,
                end.Health, end.MaxHealth, end.DamageTaken - start.DamageTaken, defeats,
                end.Shots - start.Shots, end.RangedHits - start.RangedHits, end.Swings - start.Swings,
                end.SuccessfulSwings - start.SuccessfulSwings, end.MeleeHits - start.MeleeHits,
                end.MovingSeconds - start.MovingSeconds,
                samples > 0 ? (object)((end.DistanceSum - start.DistanceSum) / samples) : null,
                died ? "Incomplete" : observed.Classification.ToString(), died ? (object)null : observed.Confidence,
                plan.Evidence.Classification, plan.Reason, plan.Pressure, baseline.EnemyCount,
                baseline.MaxActiveEnemies, baseline.IntermissionDuration, baseline.SpawnInterval,
                plan.Interval, plan.Basics, plan.Rushers, plan.Casters, spawned - rush - cast, rush, cast));
        }

        public void Finish(bool died, int cleared, int defeats, float seconds)
        {
            if (Finished) return;
            Finished = true;
            var end = reader.Capture();
            invalid |= end.ResetVersion != epoch;
            string outcome = died ? "Death" : "Victory";
            runs.Add(Row(id, Trial, Mode, outcome, died ? 1 : 0, cleared, defeats, seconds,
                end.Health, end.MaxHealth, end.DamageTaken, end.Shots, end.RangedHits, end.Swings,
                end.SuccessfulSwings, end.MeleeHits));
            string result = $"{Mode}   {outcome}    {cleared} cleared    {defeats} kills    {seconds:0.0}s    {end.Health:0} HP";
            if (Trial == 1) firstResult = result;
            string hint = Trial == 1 ? "R to play " + (Adaptive ? "Standard" : "Adaptive") : "R for normal play";
            Display = firstResult + (Trial == 2 ? "\n" + result : "") + "\n" + hint + "   •   " + Save();
        }

        private string Save()
        {
            if (invalid) return "Stats reset, trial excluded";
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                // Publish the run summary last. A single trial is not a complete pair.
                File.WriteAllLines(Path.Combine(DirectoryPath, "waves.csv"), waves);
                File.WriteAllLines(Path.Combine(DirectoryPath, "runs.csv"), runs);
                Debug.Log("[Research] CSV saved in " + DirectoryPath);
                return "CSV saved";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.Security.SecurityException || ex is NotSupportedException)
            {
                Debug.LogWarning("[Research] CSV export failed: " + ex.Message);
                return "CSV save failed";
            }
        }

        private static string Row(params object[] fields)
        {
            return string.Join(",", Array.ConvertAll(fields, field => {
                var value = Convert.ToString(field, CultureInfo.InvariantCulture);
                return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0
                    ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
            }));
        }
    }
}
