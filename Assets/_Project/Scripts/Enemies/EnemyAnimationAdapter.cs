using UnityEngine;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.Enemies
{
    /// <summary>
    /// Bridges the Phase 1 enemy FSM to the imported monster Animator. The FSM
    /// still owns decisions; this adapter only translates state and events into
    /// animation parameters.
    /// </summary>
    public class EnemyAnimationAdapter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private BasicEnemy enemy;
        [SerializeField] private EnemyHealth health;

        [Header("Animator Parameters")]
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string attackParameter = "Attack";
        [SerializeField] private string deadParameter = "Dead";

        [Header("Tuning")]
        [SerializeField] private float maxSpeedForBlend = 4.5f;

        private int _speedHash;
        private int _attackHash;
        private int _deadHash;
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private float previousHealth;
        private bool _subscribed;

        public void Configure(Animator targetAnimator, BasicEnemy targetEnemy, EnemyHealth targetHealth)
        {
            animator = targetAnimator;
            enemy = targetEnemy;
            health = targetHealth;
            CacheHashes();
        }

        private void Awake()
        {
            CacheHashes();
        }

        private void CacheHashes()
        {
            _speedHash = Animator.StringToHash(speedParameter);
            _attackHash = Animator.StringToHash(attackParameter);
            _deadHash = Animator.StringToHash(deadParameter);
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;

            if (enemy != null) enemy.AttackPerformed += HandleAttackPerformed;
            if (health != null)
            {
                previousHealth = health.MaxHealth;
                health.OnHealthChanged += HandleHealthChanged;
                health.OnDied += HandleDied;
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;

            if (enemy != null) enemy.AttackPerformed -= HandleAttackPerformed;
            if (health != null)
            {
                health.OnHealthChanged -= HandleHealthChanged;
                health.OnDied -= HandleDied;
            }
        }

        private void Update()
        {
            if (animator == null || enemy == null) return;

            float speed = 0f;
            if (enemy.Agent != null)
            {
                Vector3 velocity = enemy.Agent.velocity;
                velocity.y = 0f;
                speed = velocity.magnitude;
            }

            float blend = maxSpeedForBlend > 0f
                ? Mathf.Clamp01(speed / maxSpeedForBlend)
                : 0f;

            animator.SetFloat(_speedHash, blend);
        }

        private void HandleAttackPerformed()
        {
            if (animator != null) animator.SetTrigger(_attackHash);
        }

        private void HandleHealthChanged(float current, float maximum)
        {
            if (animator != null && current > 0f && current < previousHealth)
                animator.SetTrigger(HitHash);
            previousHealth = current;
        }

        private void HandleDied()
        {
            if (animator != null)
            {
                animator.SetBool(_deadHash, true);
                animator.SetFloat(_speedHash, 0f);
            }
        }
    }
}
