using UnityEngine;
using AdaptiveArena.Data;

namespace AdaptiveArena.Player
{
    /// <summary>
    /// CharacterController based third-person movement.
    /// Horizontal movement is relative to the camera, and gravity is applied
    /// every frame so the player stays grounded. Movement time is forwarded to
    /// the telemetry component.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CharacterController controller;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private PlayerTelemetry telemetry;

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6f;
        [SerializeField] private float turnSmoothTime = 0.08f;
        [SerializeField] private float gravity = -20f;

        private float _verticalVelocity;
        private float _turnSmoothVelocity;
        private bool _inputEnabled = true;

        public bool IsMoving { get; private set; }
        public bool InputEnabled => _inputEnabled;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<CharacterController>();
            }
        }

        private void Update()
        {
            if (!_inputEnabled)
            {
                IsMoving = false;
                ApplyGravity(Vector3.zero);
                return;
            }

            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            Vector3 direction = BuildMoveDirection(horizontal, vertical);

            IsMoving = direction.sqrMagnitude > 0.0001f;
            if (IsMoving)
            {
                FaceMoveDirection(direction);
                if (telemetry != null)
                {
                    telemetry.AddMovingTime(Time.deltaTime);
                }
            }

            ApplyGravity(direction * moveSpeed);
        }

        private Vector3 BuildMoveDirection(float horizontal, float vertical)
        {
            if (cameraTransform != null)
            {
                Vector3 forward = cameraTransform.forward;
                forward.y = 0f;
                forward.Normalize();

                Vector3 right = cameraTransform.right;
                right.y = 0f;
                right.Normalize();

                Vector3 dir = forward * vertical + right * horizontal;
                return dir.sqrMagnitude > 1f ? dir.normalized : dir;
            }

            return new Vector3(horizontal, 0f, vertical);
        }

        private void FaceMoveDirection(Vector3 direction)
        {
            float targetAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref _turnSmoothVelocity, turnSmoothTime);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        private void ApplyGravity(Vector3 horizontalVelocity)
        {
            if (controller.isGrounded && _verticalVelocity < 0f)
            {
                // Small downward force keeps the controller glued to slopes.
                _verticalVelocity = -2f;
            }

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = horizontalVelocity;
            velocity.y = _verticalVelocity;

            controller.Move(velocity * Time.deltaTime);
        }

        /// <summary>Disables movement input (used on death).</summary>
        public void SetInputEnabled(bool state)
        {
            _inputEnabled = state;
        }
    }
}
