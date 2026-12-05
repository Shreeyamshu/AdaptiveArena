using UnityEngine;
using UnityEngine.UI;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Player;

namespace AdaptiveArena.UI
{
    /// <summary>
    /// Simple Phase 1 HUD: player health bar, equipped weapon name, crosshair,
    /// control hints and a live telemetry readout (handy for verifying that
    /// combat statistics are being recorded). Also shows the health of the
    /// enemy currently under the crosshair when one is in view.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Player References")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private PlayerTelemetry telemetry;
        [SerializeField] private Camera targetCamera;

        [Header("Health UI")]
        [SerializeField] private Image healthFill;
        [SerializeField] private Text healthText;

        [Header("Weapon UI")]
        [SerializeField] private Text weaponText;

        [Header("Crosshair")]
        [SerializeField] private GameObject crosshair;

        [Header("Enemy Health UI")]
        [SerializeField] private GameObject enemyHealthGroup;
        [SerializeField] private Image enemyHealthFill;
        [SerializeField] private Text enemyHealthText;
        [SerializeField] private float enemyDisplayRange = 60f;

        [Header("Misc UI")]
        [SerializeField] private Text hintsText;
        [SerializeField] private Text telemetryText;
        [SerializeField] private Text deathText;

        private void OnEnable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        private void Start()
        {
            if (deathText != null) deathText.gameObject.SetActive(false);
            if (enemyHealthGroup != null) enemyHealthGroup.SetActive(false);

            if (hintsText != null)
            {
                hintsText.text = "WASD Move  |  Mouse Look  |  LMB Attack  |  Wheel / 1-2 Weapon\n" +
                                 "V Camera  |  Esc Cursor  |  R Reset Stats";
            }
        }

        private void Update()
        {
            UpdateHealth();
            UpdateWeapon();
            UpdateTelemetry();
            UpdateEnemyTarget();
        }

        private void UpdateHealth()
        {
            if (playerHealth == null) return;

            float ratio = playerHealth.MaxHealth > 0f
                ? playerHealth.CurrentHealth / playerHealth.MaxHealth
                : 0f;

            if (healthFill != null) healthFill.fillAmount = ratio;
            if (healthText != null)
            {
                healthText.text = $"{Mathf.CeilToInt(playerHealth.CurrentHealth)} / {Mathf.CeilToInt(playerHealth.MaxHealth)}";
            }
        }

        private void UpdateWeapon()
        {
            if (weaponSwitcher != null && weaponText != null)
            {
                weaponText.text = "Weapon: " + weaponSwitcher.CurrentWeaponName;
            }
        }

        private void UpdateTelemetry()
        {
            if (telemetry == null || telemetryText == null) return;

            telemetryText.text =
                "TELEMETRY\n" +
                $"Ranged: {telemetry.RangedHits}/{telemetry.RangedShots}  ({telemetry.RangedAccuracy:P0})\n" +
                $"Melee:  {telemetry.MeleeHits}/{telemetry.MeleeAttacks}  ({telemetry.MeleeAccuracy:P0})\n" +
                $"Damage Taken: {telemetry.DamageTaken:0}\n" +
                $"Avg Attack Dist: {telemetry.AverageAttackDistance:0.0} m\n" +
                $"Moving Time: {telemetry.TimeSpentMoving:0.0}s";
        }

        private void UpdateEnemyTarget()
        {
            if (targetCamera == null || enemyHealthGroup == null) return;

            Ray ray = new Ray(targetCamera.transform.position, targetCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, enemyDisplayRange, ~0, QueryTriggerInteraction.Ignore))
            {
                EnemyHealth enemy = hit.collider.GetComponentInParent<EnemyHealth>();
                if (enemy != null && enemy.IsAlive)
                {
                    enemyHealthGroup.SetActive(true);
                    if (enemyHealthFill != null)
                    {
                        enemyHealthFill.fillAmount = enemy.MaxHealth > 0f ? enemy.CurrentHealth / enemy.MaxHealth : 0f;
                    }
                    if (enemyHealthText != null)
                    {
                        enemyHealthText.text = $"Enemy  {Mathf.CeilToInt(enemy.CurrentHealth)} / {Mathf.CeilToInt(enemy.MaxHealth)}";
                    }
                    return;
                }
            }

            enemyHealthGroup.SetActive(false);
        }

        private void HandlePlayerDied()
        {
            if (deathText != null) deathText.gameObject.SetActive(true);
            if (crosshair != null) crosshair.SetActive(false);
            if (enemyHealthGroup != null) enemyHealthGroup.SetActive(false);
        }
    }
}
