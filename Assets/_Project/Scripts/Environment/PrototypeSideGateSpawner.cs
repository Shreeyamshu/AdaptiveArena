using UnityEngine;
using UnityEngine.AI;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.Environment
{
    /// <summary>
    /// Prototype spawner for Phase 1. Spawns exactly one basic enemy at each of
    /// the two side-gate anchors. There is deliberately no wave progression,
    /// boss behaviour or conditional/adaptive spawning here.
    ///
    /// The North Gate anchor is left untouched as the future boss entrance.
    /// </summary>
    public class PrototypeSideGateSpawner : MonoBehaviour
    {
        [Header("Prefab")]
        [SerializeField] private GameObject enemyPrefab;

        [Header("Side Gate Anchors")]
        [SerializeField] private Transform leftSpawn;
        [SerializeField] private Transform rightSpawn;

        [Header("Shared Patrol Waypoints")]
        [SerializeField] private Transform[] patrolWaypoints;

        [Header("Behaviour")]
        [SerializeField] private bool spawnOnStart = true;

        private void Start()
        {
            if (spawnOnStart)
            {
                SpawnPrototypeEnemies();
            }
        }

        /// <summary>Spawns one enemy at each side gate anchor.</summary>
        public void SpawnPrototypeEnemies()
        {
            SpawnOne(leftSpawn);
            SpawnOne(rightSpawn);
        }

        private void SpawnOne(Transform spawn)
        {
            if (enemyPrefab == null || spawn == null) return;

            GameObject instance = Instantiate(enemyPrefab, spawn.position, spawn.rotation);

            NavMeshAgent agent = instance.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                // Snap onto the nearest NavMesh point to guarantee a valid start.
                if (NavMesh.SamplePosition(spawn.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                }
            }

            BasicEnemy enemy = instance.GetComponent<BasicEnemy>();
            if (enemy != null)
            {
                enemy.SetPatrolWaypoints(patrolWaypoints);
            }
        }
    }
}
