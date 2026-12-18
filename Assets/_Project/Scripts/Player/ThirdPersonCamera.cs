using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveArena.Player
{
    /// <summary>
    /// Orbit-style third-person camera. The camera is not parented to the
    /// player so it does not inherit the player's rotation. Mouse X/Y orbits
    /// around the target, pitch is clamped, and a sphere cast keeps the camera
    /// out of geometry. Cursor is locked on start; Esc releases it and a click
    /// re-locks it.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.6f, 0f);

        [Header("Orbit")]
        [SerializeField] private float distance = 5f;
        [SerializeField] private float shoulderOffset = .82f;
        [SerializeField] private float startingPitch = 8f;
        [SerializeField] private float mouseSensitivityX = 3f;
        [SerializeField] private float mouseSensitivityY = 3f;
        [SerializeField] private float minPitch = -30f;
        [SerializeField] private float maxPitch = 70f;

        [Header("Smoothing")]
        [SerializeField] private float positionSmoothTime = 0.05f;

        [Header("Collision")]
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private float collisionRadius = 0.3f;

        [Header("Mode")]
        [SerializeField] private bool startInFirstPerson = false;
        [SerializeField] private KeyCode toggleModeKey = KeyCode.V;
        [SerializeField] private Vector3 firstPersonOffset = new Vector3(0f, 1.6f, 0f);
        [SerializeField] private float firstPersonMinPitch = -80f;
        [SerializeField] private float firstPersonMaxPitch = 80f;
        [SerializeField] private bool rotatePlayerWithCameraInFirstPerson = true;

        private float _yaw;
        private float _pitch;
        private Vector3 _smoothVelocity;
        private bool _cursorLocked = true;
        private bool _firstPerson;
        private Renderer[] _firstPersonHidden;

        public bool CursorLocked => _cursorLocked;
        public Transform Target => target;

        private void Start()
        {
            if (target != null)
            {
                _yaw = target.eulerAngles.y;
                _pitch = startingPitch;
            }

            CacheFirstPersonVisuals();
            ApplyFirstPersonState(startInFirstPerson);
            LockCursor(true);
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleModeKey))
            {
                SetFirstPerson(!_firstPerson);
            }

            HandleCursor();

            if (!_cursorLocked) return;

            // Mouse axes already represent per-frame delta, so do not multiply
            // by Time.deltaTime here.
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivityX;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivityY;

            _yaw += mouseX;
            _pitch -= mouseY;

            float low = _firstPerson ? firstPersonMinPitch : minPitch;
            float high = _firstPerson ? firstPersonMaxPitch : maxPitch;
            _pitch = Mathf.Clamp(_pitch, low, high);
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            if (_firstPerson)
            {
                transform.position = target.position + firstPersonOffset;
                transform.rotation = rotation;

                if (rotatePlayerWithCameraInFirstPerson)
                {
                    target.rotation = Quaternion.Euler(0f, _yaw, 0f);
                }
                return;
            }

            Vector3 desired = OrbitPosition(rotation);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _smoothVelocity, positionSmoothTime);
            transform.rotation = rotation;
        }

        private Vector3 OrbitPosition(Quaternion rotation)
        {
            Vector3 pivot = target.position + targetOffset;
            Vector3 desired = pivot + rotation * new Vector3(shoulderOffset, 0, -distance);
            Vector3 castDirection = desired - pivot;
            float castDistance = castDirection.magnitude;

            if (castDistance > 0.0001f &&
                Physics.SphereCast(pivot, collisionRadius, castDirection.normalized, out RaycastHit hit,
                    castDistance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                desired = pivot + castDirection.normalized * Mathf.Max(0.1f, hit.distance);
            }

            return desired;
        }

        private void HandleCursor()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                LockCursor(false);
            }
            else if (!_cursorLocked && Input.GetMouseButtonDown(0))
            {
                LockCursor(true);
            }
        }

        private void LockCursor(bool lockIt)
        {
            _cursorLocked = lockIt;
            Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockIt;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        /// <summary>
        /// Restores the default orbit angle and snaps the camera to the target.
        /// Used when a run restarts so the player starts from a predictable view.
        /// </summary>
        public void ResetView()
        {
            if (target == null) return;

            _yaw = target.eulerAngles.y;
            _pitch = startingPitch;
            _smoothVelocity = Vector3.zero;

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = _firstPerson ? target.position + firstPersonOffset : OrbitPosition(rotation);
            transform.rotation = rotation;
        }

        /// <summary>Locks or releases the cursor for gameplay or UI interaction.</summary>
        public void SetCursorLocked(bool locked)
        {
            LockCursor(locked);
        }

        public bool IsFirstPerson => _firstPerson;

        /// <summary>Toggles between the third-person orbit camera and an
        /// eye-level first-person view (body visuals are hidden in first person).</summary>
        public void ToggleMode()
        {
            SetFirstPerson(!_firstPerson);
        }

        public void SetFirstPerson(bool state)
        {
            ApplyFirstPersonState(state);
        }

        private void ApplyFirstPersonState(bool state)
        {
            _firstPerson = state;

            if (_firstPersonHidden != null)
            {
                foreach (Renderer renderer in _firstPersonHidden)
                {
                    if (renderer != null) renderer.enabled = !_firstPerson;
                }
            }

            if (_firstPerson)
            {
                _pitch = Mathf.Clamp(_pitch, firstPersonMinPitch, firstPersonMaxPitch);
                _smoothVelocity = Vector3.zero;
            }
            else
            {
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            }
        }

        private void CacheFirstPersonVisuals()
        {
            if (target == null) return;

            List<Renderer> renderers = new List<Renderer>();
            string[] hiddenNames = { "PlayerBody", "PlayerFacing" };
            foreach (string hiddenName in hiddenNames)
            {
                Transform child = target.Find(hiddenName);
                if (child != null)
                {
                    renderers.AddRange(child.GetComponentsInChildren<Renderer>(true));
                }
            }

            _firstPersonHidden = renderers.ToArray();
        }
    }
}
