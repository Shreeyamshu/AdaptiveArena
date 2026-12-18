using System;
using UnityEngine;
using UnityEngine.UI;
using AdaptiveArena.Combat;
using AdaptiveArena.Data;
using AdaptiveArena.Enemies;
using AdaptiveArena.Managers;
using AdaptiveArena.Player;

namespace AdaptiveArena.UI
{
    /// <summary>
    /// Phase 2 HUD: player health, equipped weapon, crosshair, telemetry, enemy
    /// health, wave progress, announcements, intermission countdown, death
    /// screen and run-complete summary. It only presents state owned by
    /// <see cref="WaveManager"/>; it never changes run logic itself except by
    /// forwarding the Restart button.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Player References")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private PlayerTelemetry telemetry;
        [SerializeField] private PlaystyleProfiler profiler;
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

        [Header("Wave UI")]
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private Text waveText;
        [SerializeField] private Text enemiesText;
        [SerializeField] private Text announcementText;

        [Header("Death UI")]
        [SerializeField] private GameObject deathPanel;
        [SerializeField] private Text deathText;
        [SerializeField] private Text deathHintText;
        [SerializeField] private Button deathRestartButton;

        [Header("Run Complete UI")]
        [SerializeField] private GameObject runCompletePanel;
        [SerializeField] private Text runCompleteTitleText;
        [SerializeField] private Text runCompleteStatsText;
        [SerializeField] private Button runCompleteRestartButton;

        [Header("Misc UI")]
        [SerializeField] private Text hintsText;
        [SerializeField] private GameObject telemetryPanel;
        [SerializeField] private Text telemetryText;
        [SerializeField] private Text researchText;

        private float _announcementUntil;

        private int _lastWave = -1;
        private int _lastTotalWaves = -1;
        private int _lastRemaining = -1;
        private int _lastIntermissionSeconds = -1;
        private bool _listenersAdded;

        private void OnEnable()
        {
            if (waveManager != null)
            {
                waveManager.RunStarted += HandleRunStarted;
                waveManager.Announcement += HandleAnnouncement;
                waveManager.PlayerDied += HandlePlayerDied;
                waveManager.RunCompleted += HandleRunCompleted;
            }
            else if (playerHealth != null)
            {
                playerHealth.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            if (waveManager != null)
            {
                waveManager.RunStarted -= HandleRunStarted;
                waveManager.Announcement -= HandleAnnouncement;
                waveManager.PlayerDied -= HandlePlayerDied;
                waveManager.RunCompleted -= HandleRunCompleted;
            }
            else if (playerHealth != null)
            {
                playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        private void Start()
        {
            if (deathPanel != null) deathPanel.SetActive(false);
            if (runCompletePanel != null) runCompletePanel.SetActive(false);
            if (enemyHealthGroup != null) enemyHealthGroup.SetActive(false);

            AddRestartListeners();
            SetTelemetryVisible(false);

            if (hintsText != null)
            {
                hintsText.text = "WASD Move    Shift Sprint    LMB Attack    F3 Stats    F5/F6 Study\n" +
                                 "1 / 2 or Wheel Equip    V View    Esc Cursor    R Restart / Reset";
            }
        }

        private void OnDestroy()
        {
            RemoveRestartListeners();
        }

        private void Update()
        {
            if (researchText && waveManager) researchText.text = waveManager.ResearchDisplay;
            UpdateHealth();
            UpdateWeapon();
            UpdateTelemetry();
            UpdateEnemyTarget();
            UpdateWaveInfo();
            UpdateAnnouncement();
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
                weaponText.text = weaponSwitcher.CurrentWeaponName;
            }
        }

        public void SetTelemetryVisible(bool visible)
        {
            if (telemetryPanel != null) telemetryPanel.SetActive(visible);
        }

        private void UpdateTelemetry()
        {
            if (telemetry == null || telemetryText == null || telemetryPanel == null) return;
            if (Input.GetKeyDown(KeyCode.F3)) SetTelemetryVisible(!telemetryPanel.activeSelf);
            if (!telemetryPanel.activeSelf) return;

            var profile = profiler ? profiler.Current : default;
            string style;
            if (profile.Wave == 0)
                style = "Finish a full wave to see your style";
            else if (profile.Classification == PlaystyleProfile.Style.InsufficientData)
                style = $"Wave {profile.Wave}   •   Insufficient data\n{profile.Attacks} attacks";
            else
                style = $"Wave {profile.Wave}   •   <b>{profile.Classification}</b>\n" +
                    $"Ranged share (smoothed)   {profile.SmoothedRangedShare:P0}\n" +
                    $"Confidence   {profile.Confidence:P0}";

            telemetryText.text =
                "<color=#FFC773><b>RUN TELEMETRY</b></color>\n" +
                $"Gun   {telemetry.RangedHits}/{telemetry.RangedShots} hits   ({telemetry.RangedAccuracy:P0})\n" +
                $"Sword   {telemetry.MeleeHits} hits   •   {telemetry.MeleeAttacks} swings   ({telemetry.MeleeAccuracy:P0})\n" +
                $"Damage taken   {telemetry.DamageTaken:0}     Moving   {telemetry.TimeSpentMoving:0.0}s\n" +
                $"Average hit distance   {telemetry.AverageAttackDistance:0.0} m\n\n" +
                "<color=#FFC773><b>PLAYSTYLE</b></color>\n" + style;

            if (!waveManager || waveManager.CurrentPlan.Wave == 0) return;
            bool upcoming = waveManager.State == WaveManager.RunState.Intermission &&
                waveManager.UpcomingPlan.Wave > 0 && profile.Wave != 0;
            var plan = upcoming ? waveManager.UpcomingPlan : waveManager.CurrentPlan;
            string mode = waveManager.AdaptiveMode ? "ADAPTIVE" : "STANDARD";
            telemetryText.text += $"\n\n<color=#FFC773><b>{mode}   /   WAVE {plan.Wave}</b></color>\n" +
                $"{plan.Reason}\nBasic {plan.Basics}   Rush {plan.Rushers}   Caster {plan.Casters}\n" +
                $"Spawn interval   {plan.Interval:0.00}s";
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

        private void UpdateWaveInfo()
        {
            if (waveManager == null) return;

            int wave = waveManager.CurrentWaveNumber;
            int total = waveManager.TotalWaves;
            int remaining = waveManager.EnemiesRemaining;

            if (waveText != null && (wave != _lastWave || total != _lastTotalWaves))
            {
                waveText.text = total > 0 ? $"WAVE {wave} / {total}" : "WAVE -";
                _lastWave = wave;
                _lastTotalWaves = total;
            }

            if (enemiesText != null && remaining != _lastRemaining)
            {
                enemiesText.text = $"Enemies: {remaining}";
                _lastRemaining = remaining;
            }
        }

        private void UpdateAnnouncement()
        {
            if (announcementText == null) return;

            if (waveManager != null && waveManager.State == WaveManager.RunState.Intermission &&
                Time.time > _announcementUntil)
            {
                int seconds = Mathf.CeilToInt(waveManager.IntermissionRemaining);
                if (seconds != _lastIntermissionSeconds)
                {
                    announcementText.text = "NEXT WAVE IN " + seconds;
                    announcementText.color = new Color(1f, 0.78f, 0.35f);
                    _lastIntermissionSeconds = seconds;
                }
                return;
            }

            _lastIntermissionSeconds = -1;

            if (Time.time >= _announcementUntil && !string.IsNullOrEmpty(announcementText.text))
            {
                announcementText.text = string.Empty;
            }
        }

        private void HandleRunStarted()
        {
            if (deathPanel != null) deathPanel.SetActive(false);
            if (runCompletePanel != null) runCompletePanel.SetActive(false);
            if (crosshair != null) crosshair.SetActive(true);

            _announcementUntil = 0f;
            if (announcementText != null) announcementText.text = string.Empty;

            _lastWave = -1;
            _lastRemaining = -1;
            _lastIntermissionSeconds = -1;
        }

        private void HandleAnnouncement(string message, float duration)
        {
            if (announcementText == null) return;

            announcementText.text = message;
            announcementText.color = GetAnnouncementColor(message);
            _announcementUntil = Time.time + Mathf.Max(0.1f, duration);
            _lastIntermissionSeconds = -1;
        }

        private Color GetAnnouncementColor(string message)
        {
            if (message != null && message.IndexOf("DIED", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.95f, 0.2f, 0.2f);
            }

            if (message != null && message.IndexOf("COMPLETE", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.4f, 0.9f, 1f);
            }

            if (message != null && message.IndexOf("CLEARED", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.4f, 1f, 0.55f);
            }

            return new Color(1f, 0.82f, 0.4f);
        }

        private void HandlePlayerDied()
        {
            if (deathPanel != null) deathPanel.SetActive(true);
            if (runCompletePanel != null) runCompletePanel.SetActive(false);
            if (crosshair != null) crosshair.SetActive(false);
            if (enemyHealthGroup != null) enemyHealthGroup.SetActive(false);

            if (deathText != null) deathText.text = "YOU DIED";
            if (deathHintText != null) deathHintText.text = RestartHint;

            _announcementUntil = 0f;
            if (announcementText != null) announcementText.text = string.Empty;
        }

        private void HandleRunCompleted(WaveManager.RunSummary summary)
        {
            if (runCompletePanel != null) runCompletePanel.SetActive(true);
            if (deathPanel != null) deathPanel.SetActive(false);
            if (crosshair != null) crosshair.SetActive(false);
            if (enemyHealthGroup != null) enemyHealthGroup.SetActive(false);

            if (runCompleteTitleText != null) runCompleteTitleText.text = "RUN COMPLETE";

            if (runCompleteStatsText != null)
            {
                runCompleteStatsText.text = FormatSummary(summary);
            }

            _announcementUntil = 0f;
            if (announcementText != null) announcementText.text = string.Empty;
        }

        private string FormatSummary(WaveManager.RunSummary summary)
        {
            string time = FormatTime(summary.RunDuration);

            return
                $"Waves Completed: {summary.WavesCompleted}\n" +
                $"Enemies Defeated: {summary.EnemiesDefeated}\n" +
                $"Run Time: {time}\n" +
                $"Damage Taken: {summary.DamageTaken:0}\n" +
                $"Ranged: {summary.RangedHits}/{summary.RangedShots} ({summary.RangedAccuracy:P0})\n" +
                $"Melee: {summary.MeleeHits} hits • {summary.MeleeAttacks} swings ({summary.MeleeAccuracy:P0})\n\n" +
                RestartHint;
        }

        private string RestartHint => waveManager && waveManager.Comparing
            ? "Press R to continue" : "Press R or click Restart";

        private string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int minutes = total / 60;
            int remainder = total % 60;
            return minutes + ":" + remainder.ToString("00");
        }

        private void AddRestartListeners()
        {
            if (_listenersAdded) return;
            _listenersAdded = true;

            if (deathRestartButton != null) deathRestartButton.onClick.AddListener(HandleRestartClicked);
            if (runCompleteRestartButton != null) runCompleteRestartButton.onClick.AddListener(HandleRestartClicked);
        }

        private void RemoveRestartListeners()
        {
            if (!_listenersAdded) return;
            _listenersAdded = false;

            if (deathRestartButton != null) deathRestartButton.onClick.RemoveListener(HandleRestartClicked);
            if (runCompleteRestartButton != null) runCompleteRestartButton.onClick.RemoveListener(HandleRestartClicked);
        }

        private void HandleRestartClicked()
        {
            if (waveManager != null) waveManager.RestartRun();
        }
    }
}
