using UnityEngine;
using AdaptiveArena.Combat;

namespace AdaptiveArena.Player
{
    /// <summary>
    /// Bridges Phase 1 gameplay components to the imported character Animator.
    /// It only reads state and listens to existing events; movement, damage and
    /// weapon behaviour remain owned by their original components.
    /// </summary>
    public class PlayerAnimationAdapter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private WeaponBase[] weapons;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private GameObject modelSword;

        [Header("Animator Parameters")]
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string gunAttackParameter = "GunAttack";
        [SerializeField] private string swordAttackParameter = "SwordAttack";
        [SerializeField] private string deadParameter = "Dead";

        [Header("Tuning")]
        [SerializeField] private float maxSpeedForBlend = 6f;

        private int _speedHash;
        private int _gunAttackHash;
        private int _swordAttackHash;
        private int _deadHash;
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private float previousHealth;
        private bool _subscribed;

        private void Awake()
        {
            _speedHash = Animator.StringToHash(speedParameter);
            _gunAttackHash = Animator.StringToHash(gunAttackParameter);
            _swordAttackHash = Animator.StringToHash(swordAttackParameter);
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

            if (health != null)
            {
                previousHealth = health.MaxHealth;
                health.OnHealthChanged += HandleHealthChanged;
                health.OnDied += HandleDied;
                health.OnRevived += HandleRevived;
            }

            if (weapons != null)
            {
                for (int i = 0; i < weapons.Length; i++)
                {
                    if (weapons[i] != null) weapons[i].AttackPerformed += HandleAttackPerformed;
                }
            }

            if (weaponSwitcher != null)
            {
                weaponSwitcher.OnWeaponChanged += HandleWeaponChanged;
                HandleWeaponChanged(weaponSwitcher.CurrentWeaponName);
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;

            if (health != null)
            {
                health.OnHealthChanged -= HandleHealthChanged;
                health.OnDied -= HandleDied;
                health.OnRevived -= HandleRevived;
            }

            if (weapons != null)
            {
                for (int i = 0; i < weapons.Length; i++)
                {
                    if (weapons[i] != null) weapons[i].AttackPerformed -= HandleAttackPerformed;
                }
            }

            if (weaponSwitcher != null)
            {
                weaponSwitcher.OnWeaponChanged -= HandleWeaponChanged;
            }
        }

        private void HandleWeaponChanged(string weaponName)
        {
            // The imported Rogue mesh includes its own blade. Only show it
            // while the sword is equipped so the gun pose stays readable.
            if (modelSword == null) return;
            bool swordEquipped = !string.IsNullOrEmpty(weaponName) &&
                weaponName.IndexOf("Sword", System.StringComparison.OrdinalIgnoreCase) >= 0;
            modelSword.SetActive(swordEquipped);
        }

        private void Update()
        {
            if (animator == null || motor == null) return;

            float blend = maxSpeedForBlend > 0f
                ? Mathf.Clamp01(motor.CurrentPlanarSpeed / maxSpeedForBlend)
                : 0f;

            animator.SetFloat(_speedHash, blend);
        }

        private void HandleAttackPerformed(WeaponBase weapon)
        {
            if (animator == null) return;

            if (weapon is RangedWeapon)
            {
                animator.SetTrigger(_gunAttackHash);
            }
            else
            {
                animator.SetTrigger(_swordAttackHash);
            }
        }

        private void HandleHealthChanged(float current, float maximum)
        {
            if (animator != null && current > 0f && current < previousHealth)
                animator.SetTrigger(HitHash);
            previousHealth = current;
        }

        private void HandleDied()
        {
            if (animator != null) animator.SetBool(_deadHash, true);
        }

        private void HandleRevived()
        {
            if (animator != null)
            {
                animator.ResetTrigger(HitHash);
                animator.ResetTrigger(_gunAttackHash);
                animator.ResetTrigger(_swordAttackHash);
                animator.SetBool(_deadHash, false);
                animator.SetFloat(_speedHash, 0f);
            }
        }
    }
}
