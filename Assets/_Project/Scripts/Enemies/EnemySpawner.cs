using System;
using AdaptiveArena.Data;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AdaptiveArena.Enemies
{
    /// <summary>
    /// Phase 2 enemy spawner. It owns only the mechanics of spawning: timing,
    /// the active-enemy limit, NavMesh placement and death subscriptions.
    /// <see cref="AdaptiveArena.Managers.WaveManager"/> decides when a wave
    /// starts/stops and when it is complete.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [Header("Prefab")]
        [SerializeField] private GameObject enemyPrefab;

        [Header("Spawn Anchors")]
        [SerializeField] private Transform leftSpawn;
        [SerializeField] private Transform rightSpawn;
        [SerializeField] private Transform player;
        [SerializeField, Min(0)] private float minimumPlayerDistance = 5f;

        [Header("Shared Patrol Waypoints")]
        [SerializeField] private Transform[] patrolWaypoints;

        [Header("Organisation")]
        [SerializeField] private Transform enemyParent;

        private readonly List<SpawnRecord> _active = new List<SpawnRecord>();

        private AdaptiveWavePlan plan;
        private bool _spawning;
        private int _totalToSpawn;
        private int _spawnedThisWave;
        private int _maxActive;
        private float _spawnInterval;
        private float _nextSpawnTime;
        private bool _useLeftNext = true;

        public event Action OnEnemySpawned;
        public event Action OnEnemyDefeated;

        public int ActiveCount => _active.Count;
        public int SpawnedCount => _spawnedThisWave;
        public int PendingCount => Mathf.Max(0, _totalToSpawn - _spawnedThisWave);
        public bool IsSpawning => _spawning;

        private void Update()
        {
            if (!_spawning) return;
            if (_spawnedThisWave >= _totalToSpawn) return;
            if (_active.Count >= _maxActive) return;
            if (Time.time < _nextSpawnTime) return;

            SpawnOne();
        }

        /// <summary>
        /// Starts a spawning sequence. Returns false when another sequence is
        /// already active or the prefab/anchors are missing. WaveManager is the
        /// only intended caller.
        /// </summary>
        public bool BeginWave(int totalToSpawn, float spawnInterval, int maxActive, AdaptiveWavePlan wavePlan = default)
        {
            if (_spawning)
            {
                Debug.LogWarning("[EnemySpawner] BeginWave ignored: a spawning sequence is already active.");
                return false;
            }

            if (enemyPrefab == null || leftSpawn == null || rightSpawn == null)
            {
                Debug.LogError("[EnemySpawner] Cannot spawn: prefab or one of the side anchors is missing.");
                return false;
            }

            if (totalToSpawn <= 0 || spawnInterval <= 0f || maxActive <= 0)
            {
                Debug.LogError("[EnemySpawner] Cannot spawn: invalid wave parameters.");
                return false;
            }

            plan = wavePlan;
            _totalToSpawn = totalToSpawn;
            _maxActive = Mathf.Min(maxActive, totalToSpawn);
            _spawnInterval = spawnInterval;
            _spawnedThisWave = 0;
            _nextSpawnTime = Time.time;
            _useLeftNext = true;
            _spawning = true;
            return true;
        }

        /// <summary>Stops spawning. Optionally destroys every active enemy.</summary>
        public void StopSpawning(bool clearActive)
        {
            _spawning = false;

            if (clearActive)
            {
                ClearActiveEnemies();
            }
        }

        /// <summary>
        /// Unsubscribes and destroys every tracked enemy. Used by restart and by
        /// run teardown. Does not raise OnEnemyDefeated.
        /// </summary>
        public void ClearActiveEnemies()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                SpawnRecord record = _active[i];
                if (record == null) continue;

                if (record.Health != null)
                {
                    record.Health.OnDied -= record.HandleDied;
                }

                if (record.Instance != null)
                {
                    record.Instance.SetActive(false);
                    Destroy(record.Instance);
                }
            }

            _active.Clear();
            _spawnedThisWave = 0;
            _totalToSpawn = 0;
        }

        private bool CanSpawn(Transform anchor, out NavMeshHit hit)
        {
            if (!NavMesh.SamplePosition(anchor.position, out hit, 2f, NavMesh.AllAreas)) return false;
            return player == null || (hit.position - player.position).sqrMagnitude >=
                minimumPlayerDistance * minimumPlayerDistance;
        }

        private void SpawnOne()
        {
            Transform anchor = _useLeftNext ? leftSpawn : rightSpawn;
            if (!CanSpawn(anchor, out NavMeshHit hit))
            {
                anchor = _useLeftNext ? rightSpawn : leftSpawn;
                if (!CanSpawn(anchor, out hit))
                {
                    _nextSpawnTime = Time.time + .25f;
                    return;
                }
            }
            _useLeftNext = anchor == rightSpawn;

            GameObject instance = Instantiate(enemyPrefab, hit.position, anchor.rotation, enemyParent);
            instance.name = "BasicEnemy_" + (_spawnedThisWave + 1);

            BasicEnemy enemy = instance.GetComponent<BasicEnemy>();
            if (enemy != null)
            {
                enemy.AssignRole(plan.RoleAt(_spawnedThisWave));
                enemy.SetPatrolWaypoints(patrolWaypoints);
            }

            EnemyHealth health = instance.GetComponent<EnemyHealth>();
            SpawnRecord record = new SpawnRecord(this, instance, health);
            if (health != null)
            {
                health.OnDied += record.HandleDied;
            }

            _active.Add(record);
            _spawnedThisWave++;
            _nextSpawnTime = Time.time + _spawnInterval;
            OnEnemySpawned?.Invoke();
        }

        private void HandleEnemyDied(SpawnRecord record)
        {
            if (record == null || record.DiedHandled) return;

            record.DiedHandled = true;

            if (record.Health != null)
            {
                record.Health.OnDied -= record.HandleDied;
            }

            _active.Remove(record);
            OnEnemyDefeated?.Invoke();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                SpawnRecord record = _active[i];
                if (record != null && record.Health != null)
                {
                    record.Health.OnDied -= record.HandleDied;
                }
            }

            _active.Clear();
        }

        /// <summary>
        /// Per-enemy bookkeeping. A dedicated object keeps the death handler
        /// stable for subscription and unsubscription (no closure re-use bugs).
        /// </summary>
        private sealed class SpawnRecord
        {
            private readonly EnemySpawner _owner;

            public readonly GameObject Instance;
            public readonly EnemyHealth Health;
            public bool DiedHandled;

            public SpawnRecord(EnemySpawner owner, GameObject instance, EnemyHealth health)
            {
                _owner = owner;
                Instance = instance;
                Health = health;
            }

            public void HandleDied()
            {
                if (_owner != null)
                {
                    _owner.HandleEnemyDied(this);
                }
            }
        }
    }
}
