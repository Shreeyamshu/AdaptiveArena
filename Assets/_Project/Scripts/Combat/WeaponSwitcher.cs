using System;
using UnityEngine;
using AdaptiveArena.Data;

namespace AdaptiveArena.Combat
{
    /// <summary>
    /// Owns the player's weapon list and routes input to the currently equipped
    /// weapon. Press 1 for the gun, 2 for the sword. Holding the fire button
    /// uses the current weapon; the weapon's own cooldown limits the rate.
    /// </summary>
    public class WeaponSwitcher : MonoBehaviour
    {
        [Header("Weapons (index 0 = Gun, index 1 = Sword)")]
        [SerializeField] private WeaponBase[] weapons;
        [SerializeField] private int startingWeaponIndex = 0;
        [SerializeField] private PlayerTelemetry telemetry;

        [Header("Input")]
        [SerializeField] private KeyCode[] selectionKeys;
        [SerializeField] private bool inputEnabled = true;

        [Header("Scroll Switching")]
        [SerializeField] private bool enableScrollSwitching = true;
        [SerializeField] private float scrollThreshold = 0.01f;

        private int _currentIndex = -1;

        public WeaponBase CurrentWeapon =>
            (_currentIndex >= 0 && _currentIndex < weapons.Length) ? weapons[_currentIndex] : null;

        public string CurrentWeaponName => CurrentWeapon != null ? CurrentWeapon.DisplayName : "None";
        public int CurrentIndex => _currentIndex;

        /// <summary>Raised whenever the equipped weapon changes (used by the HUD).</summary>
        public event Action<string> OnWeaponChanged;

        private void Start()
        {
            EnsureSelectionKeys();

            // Make sure every weapon starts unequipped so only the selected
            // weapon ends up active, regardless of how the prefab was authored.
            if (weapons != null)
            {
                foreach (WeaponBase weapon in weapons)
                {
                    if (weapon != null) weapon.OnUnequipped();
                }
            }

            Select(startingWeaponIndex, force: true);
        }

        private void Update()
        {
            if (!inputEnabled) return;

            for (int i = 0; i < selectionKeys.Length && i < weapons.Length; i++)
            {
                if (Input.GetKeyDown(selectionKeys[i]))
                {
                    Select(i);
                }
            }

            if (enableScrollSwitching)
            {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > scrollThreshold)
                {
                    CycleWeapon(scroll > 0f ? 1 : -1);
                }
            }

            if (CurrentWeapon != null && Input.GetMouseButton(0))
            {
                CurrentWeapon.TryUse(telemetry);
            }
        }

        private void EnsureSelectionKeys()
        {
            int count = weapons != null ? weapons.Length : 0;
            if (selectionKeys == null || selectionKeys.Length != count)
            {
                selectionKeys = new KeyCode[count];
                for (int i = 0; i < count; i++)
                {
                    selectionKeys[i] = KeyCode.Alpha1 + i;
                }
            }
        }

        public void Select(int index, bool force = false)
        {
            if (weapons == null || index < 0 || index >= weapons.Length) return;
            if (!force && index == _currentIndex) return;

            if (CurrentWeapon != null)
            {
                CurrentWeapon.OnUnequipped();
            }

            _currentIndex = index;

            if (CurrentWeapon != null)
            {
                CurrentWeapon.OnEquipped();
            }

            OnWeaponChanged?.Invoke(CurrentWeaponName);
        }

        /// <summary>Cycles forward (+1) or backward (-1) through the weapon list.</summary>
        public void CycleWeapon(int direction)
        {
            if (weapons == null || weapons.Length == 0 || direction == 0) return;

            int next = (_currentIndex + direction) % weapons.Length;
            if (next < 0) next += weapons.Length;
            Select(next);
        }

        public void SetInputEnabled(bool state)
        {
            inputEnabled = state;
        }

        public void SetTelemetry(PlayerTelemetry newTelemetry)
        {
            telemetry = newTelemetry;
        }
    }
}
