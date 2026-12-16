using System;
using UnityEngine;

namespace AdaptiveArena.Data
{
    /// <summary>
    /// Serializable Phase 2 wave configuration. Stored as an array on the
    /// <see cref="AdaptiveArena.Managers.WaveManager"/> so it can be edited in
    /// the Inspector without introducing ScriptableObject wave assets.
    /// </summary>
    [Serializable]
    public class WaveDefinition
    {
        [Header("Wave Content")]
        [SerializeField, Min(1)] private int enemyCount = 3;

        [Header("Spawn Timing")]
        [SerializeField, Min(0.05f)] private float spawnInterval = 1.2f;
        [SerializeField, Min(1)] private int maxActiveEnemies = 2;

        [Header("Intermission")]
        [SerializeField, Min(0f)] private float intermissionDuration = 5f;

        public int EnemyCount => enemyCount;
        public float SpawnInterval => spawnInterval;
        public int MaxActiveEnemies => maxActiveEnemies;
        public float IntermissionDuration => intermissionDuration;

        public WaveDefinition()
        {
        }

        public WaveDefinition(int enemyCount, float spawnInterval, int maxActiveEnemies, float intermissionDuration)
        {
            this.enemyCount = enemyCount;
            this.spawnInterval = spawnInterval;
            this.maxActiveEnemies = maxActiveEnemies;
            this.intermissionDuration = intermissionDuration;
        }

        /// <summary>
        /// Checks that this wave can be run. Returns false and a readable reason
        /// when the configuration is invalid.
        /// </summary>
        public bool Validate(out string error)
        {
            if (enemyCount < 1)
            {
                error = "enemyCount must be at least 1.";
                return false;
            }

            if (spawnInterval <= 0f)
            {
                error = "spawnInterval must be greater than 0.";
                return false;
            }

            if (maxActiveEnemies < 1)
            {
                error = "maxActiveEnemies must be at least 1.";
                return false;
            }

            if (maxActiveEnemies > enemyCount)
            {
                error = "maxActiveEnemies cannot exceed enemyCount.";
                return false;
            }

            if (intermissionDuration < 0f)
            {
                error = "intermissionDuration cannot be negative.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public WaveDefinition Clone()
        {
            return new WaveDefinition(enemyCount, spawnInterval, maxActiveEnemies, intermissionDuration);
        }

        /// <summary>
        /// Default five-wave progression used only when no valid configuration
        /// exists yet. ArenaBuilder captures and restores an existing
        /// Inspector configuration before rebuilding the scene.
        /// </summary>
        public static WaveDefinition[] CreateDefaultProgression()
        {
            return new[]
            {
                new WaveDefinition(3, 1.4f, 2, 5f),
                new WaveDefinition(5, 1.2f, 3, 5f),
                new WaveDefinition(7, 1.0f, 4, 6f),
                new WaveDefinition(9, 0.9f, 5, 6f),
                new WaveDefinition(12, 0.8f, 6, 0f)
            };
        }

        public static WaveDefinition[] CloneAll(WaveDefinition[] source)
        {
            if (source == null || source.Length == 0)
            {
                return new WaveDefinition[0];
            }

            WaveDefinition[] copy = new WaveDefinition[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                copy[i] = source[i] != null ? source[i].Clone() : null;
            }

            return copy;
        }
    }
}
