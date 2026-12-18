using UnityEngine;
using UnityEngine.AI;
using System;
using AdaptiveArena.AI;
using AdaptiveArena.Data;
using AdaptiveArena.Player;

namespace AdaptiveArena.Enemies
{
    /// <summary>
    /// Central controller for a basic melee enemy. Holds all Inspector
    /// tunables, exposes helper queries used by the FSM states, and owns the
    /// <see cref="EnemyStateMachine"/>.
    ///
    /// The FSM itself lives in Assets/_Project/Scripts/AI (one class per
    /// state). This component only provides shared data and actions so the
    /// states stay small and readable.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class BasicEnemy : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private EnemyHealth health;
        [SerializeField] private Transform eyePoint;

        [SerializeField] private DemonBolt bolt;
        public EnemyRole Role { get; private set; }

        // Called once by the spawner before Start. All roles share one rig and health model.
        public void AssignRole(EnemyRole role)
        {
            Role = role;
            if (role == EnemyRole.Basic) return;
            bool caster = role == EnemyRole.Caster;
            if (caster)
            {
                attackRange = 11;
                attackCooldown = 2.4f;
                attackDamage = 8;
            }
            else
            {
                chaseSpeed = 6.2f;
                patrolSpeed = 2.8f;
                detectionRange = 16;
            }
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_RoleTint", caster ? new Color(.03f,.58f,1) : new Color(1,.12f,.01f));
            foreach (var part in GetComponentsInChildren<SkinnedMeshRenderer>())
                part.SetPropertyBlock(properties);
        }

        [Header("Detection")]
        [SerializeField] private float detectionRange = 12f;
        [SerializeField] private float disengageRange = 18f;
        [SerializeField] private LayerMask lineOfSightMask;

        [Header("Attack")]
        [SerializeField] private float attackRange = 2f;
        [SerializeField] private float attackDamage = 10f;
        [SerializeField] private float attackCooldown = 1.2f;

        [Header("Movement")]
        [SerializeField] private float patrolSpeed = 2f;
        [SerializeField] private float chaseSpeed = 4.5f;

        [Header("Patrol")]
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField] private float waypointWaitTime = 1.5f;

        [Header("Gizmos")]
        [SerializeField] private bool drawGizmos = true;

        private EnemyStateMachine _stateMachine;
        private float _nextAttackTime;

        public NavMeshAgent Agent => agent;
        public EnemyHealth Health => health;
        public Transform PlayerTransform { get; private set; }

        /// <summary>Raised after the FSM changes state (animation adapter hook).</summary>
        public event Action<string> StateChanged;

        /// <summary>Raised on a melee strike or bolt launch.</summary>
        public event Action AttackPerformed;

        public float DetectionRange => detectionRange;
        public float DisengageRange => disengageRange;
        public float AttackRange => attackRange;
        public float PatrolSpeed => patrolSpeed;
        public float ChaseSpeed => chaseSpeed;
        public float WaypointWaitTime => waypointWaitTime;
        public Transform[] PatrolWaypoints => patrolWaypoints;

        public bool IsAlive => health != null && health.IsAlive;
        public string CurrentStateName => _stateMachine != null ? _stateMachine.CurrentStateName : "None";

        private void Awake()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (eyePoint == null) eyePoint = transform;
        }

        private void Start()
        {
            FindPlayer();

            if (health != null)
            {
                health.OnDied += HandleDeath;
            }

            _stateMachine = new EnemyStateMachine(this);
            _stateMachine.StateChanged += HandleStateChanged;
            _stateMachine.ChangeState(new PatrolState(this));
        }

        private void HandleStateChanged(string stateName)
        {
            StateChanged?.Invoke(stateName);
        }

        private void Update()
        {
            if (!IsAlive) return;
            _stateMachine?.Tick();
        }

        private void FindPlayer()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                PlayerTransform = player.transform;
            }
        }

        // ------------------------------------------------------------------
        // Queries used by the FSM states
        // ------------------------------------------------------------------

        public float DistanceToPlayer()
        {
            if (PlayerTransform == null)
            {
                FindPlayer();
                if (PlayerTransform == null) return float.PositiveInfinity;
            }

            return Vector3.Distance(transform.position, PlayerTransform.position);
        }

        /// <summary>
        /// Line-of-sight test. A ray is cast from the eye to the player; if it
        /// hits environment geometry before reaching the player the view is
        /// considered blocked. The mask should contain only the Environment
        /// layer.
        /// </summary>
        public bool CanSeePlayer(float maxRange)
        {
            if (PlayerTransform == null)
            {
                FindPlayer();
                if (PlayerTransform == null) return false;
            }

            Vector3 eye = eyePoint != null ? eyePoint.position : transform.position + Vector3.up * 1.5f;
            Vector3 target = PlayerTransform.position + Vector3.up * 1f;
            Vector3 toTarget = target - eye;
            float distance = toTarget.magnitude;

            if (distance > maxRange) return false;

            if (Physics.Raycast(eye, toTarget.normalized, out RaycastHit hit, distance, lineOfSightMask, QueryTriggerInteraction.Ignore))
            {
                // Something blocked the line of sight and it was not the player.
                return hit.collider.transform.root == PlayerTransform.root;
            }

            return true;
        }

        // ------------------------------------------------------------------
        // Actions used by the FSM states
        // ------------------------------------------------------------------

        public void MoveTo(Vector3 destination, float speed)
        {
            if (agent == null || !agent.isOnNavMesh) return;

            agent.isStopped = false;
            agent.speed = speed;
            agent.SetDestination(destination);
        }

        public void StopMoving()
        {
            if (agent == null) return;

            agent.isStopped = true;
            if (agent.hasPath) agent.ResetPath();
        }

        public void FacePlayer()
        {
            if (PlayerTransform == null) return;

            Vector3 direction = PlayerTransform.position - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 10f);
            }
        }

        /// <summary>
        /// Attempts to damage the player respecting range, line of sight and
        /// cooldown. Returns true if damage was applied.
        /// </summary>
        public bool TryAttackPlayer()
        {
            if (!IsAlive) return false;
            if (PlayerTransform == null) return false;
            if (Time.time < _nextAttackTime) return false;
            if (DistanceToPlayer() > attackRange) return false;
            if (!CanSeePlayer(attackRange + 1f)) return false;

            if (Role == EnemyRole.Caster)
            {
                if (!bolt || bolt.gameObject.activeSelf) return false;
                _nextAttackTime = Time.time + attackCooldown;
                bolt.Launch(health, eyePoint.position, PlayerTransform.position + Vector3.up, attackDamage);
                AttackPerformed?.Invoke();
                return true;
            }
            _nextAttackTime = Time.time + attackCooldown;

            PlayerHealth playerHealth = PlayerTransform.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(attackDamage, PlayerTransform.position, Vector3.up, gameObject);
                AttackPerformed?.Invoke();
            }

            return true;
        }

        public void ChangeState(IEnemyState state)
        {
            _stateMachine?.ChangeState(state);
        }

        /// <summary>Allows a spawner to assign shared patrol waypoints at runtime.</summary>
        public void SetPatrolWaypoints(Transform[] waypoints)
        {
            patrolWaypoints = waypoints;
        }

        private void HandleDeath()
        {
            StopMoving();
            if (agent != null)
            {
                agent.enabled = false;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, disengageRange);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRange);

            if (patrolWaypoints != null)
            {
                Gizmos.color = Color.green;
                foreach (Transform waypoint in patrolWaypoints)
                {
                    if (waypoint != null) Gizmos.DrawWireSphere(waypoint.position, 0.4f);
                }
            }
        }
    }
}
