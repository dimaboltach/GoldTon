using GoldTon.Economy;
using GoldTon.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoldTon.Player
{
    /// <summary>
    /// First-person walker: WASD + mouse, CharacterController, no jump. Water walking is slower (GDD 13.2).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonWalker : MonoBehaviour
    {
        [SerializeField] private BalanceConfig _balance;
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private WaterZone _waterZone;
        [SerializeField] private float _lookSensitivity = 0.12f;
        [SerializeField] private float _pitchClampDegrees = 80f;
        [SerializeField] private float _gravity = -18f;

        private CharacterController _characterController;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private float _pitchDegrees;
        private float _verticalVelocity;
        private float _jumpSpeed = 5.2f;
        private bool _jumpRequested;
        private bool _isInitialized;
        private bool _isCursorLocked;

        /// <summary>
        /// Logical gameplay capture state (cursor locked for play). Kept separate from Cursor.lockState
        /// so gameplay input gating also works in batch-mode tests where the OS cursor cannot be locked.
        /// </summary>
        public bool IsCursorLocked => _isCursorLocked;

        /// <summary>
        /// Additive walk-speed multiplier from skills/upgrades (1 = base 3.2 m/s).
        /// </summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>
        /// Mouse look sensitivity in degrees per pixel (0.12 by default, adjustable in the Esc menu).
        /// </summary>
        public float LookSensitivity
        {
            get => _lookSensitivity;
            set => _lookSensitivity = Mathf.Clamp(value, 0.02f, 0.4f);
        }

        public bool InvertY { get; set; }

        /// <summary>"Лёгкий шаг": share of the water slowdown removed (bp, 2000 per rank).</summary>
        public int WaterSlowdownReductionBp { get; set; }

        /// <summary>"Второе дыхание" (R): water does not slow the player while active.</summary>
        public bool IgnoreWaterSlowdown { get; set; }

        public void Configure(BalanceConfig balance, Transform cameraTransform, WaterZone waterZone, float lookSensitivity = 0.12f)
        {
            _balance = balance;
            _cameraTransform = cameraTransform;
            _waterZone = waterZone;
            _lookSensitivity = lookSensitivity;
        }

        public void Initialize()
        {
            if (_isInitialized)
            {
                return;
            }

            _characterController = GetComponent<CharacterController>();
            _characterController.height = _balance.EyeHeight;
            _characterController.center = new Vector3(0f, _balance.EyeHeight * 0.5f, 0f);
            // 0.55 m lets the player walk up the 0.5 m terraces of the layered mounds / Gold Mountain without jumping.
            _characterController.stepOffset = 0.55f;
            _characterController.skinWidth = 0.04f;

            if (_cameraTransform != null)
            {
                _cameraTransform.localPosition = new Vector3(0f, _balance.EyeHeight, 0f);
                _cameraTransform.localRotation = Quaternion.identity;
                var cameraComponent = _cameraTransform.GetComponent<Camera>();
                if (cameraComponent != null)
                {
                    cameraComponent.fieldOfView = _balance.FieldOfView;
                }
            }

            _moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            _lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            _jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _jumpAction.performed += OnJumpPerformed;

            // v = sqrt(2 * g * h): jump apex equals BalanceConfig.JumpHeightMeters.
            _jumpSpeed = Mathf.Sqrt(2f * Mathf.Abs(_gravity) * Mathf.Max(0.05f, _balance.JumpHeightMeters));

            _moveAction.Enable();
            _lookAction.Enable();
            _jumpAction.Enable();
            _isInitialized = true;
            LockCursor();
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            // Jump only during active gameplay (not while a menu with a free cursor is open).
            if (_isInitialized && _isCursorLocked)
            {
                _jumpRequested = true;
            }
        }

        public float PitchDegrees => _pitchDegrees;

        /// <summary>Restores the saved player position and view angles (uses the CharacterController safely).</summary>
        public void RestorePose(Vector3 position, float yawDegrees, float pitchDegrees)
        {
            if (_characterController == null)
            {
                _characterController = GetComponent<CharacterController>();
            }

            if (_characterController != null)
            {
                bool wasEnabled = _characterController.enabled;
                _characterController.enabled = false;
                transform.position = position;
                transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
                _characterController.enabled = wasEnabled;
            }
            else
            {
                transform.position = position;
                transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            }

            _pitchDegrees = Mathf.Clamp(pitchDegrees, -_pitchClampDegrees, _pitchClampDegrees);
            if (_cameraTransform != null)
            {
                _cameraTransform.localRotation = Quaternion.Euler(_pitchDegrees, 0f, 0f);
            }
        }

        public void LockCursor()
        {
            _isCursorLocked = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void UnlockCursor()
        {
            _isCursorLocked = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (!_isInitialized || !IsCursorLocked)
            {
                _jumpRequested = false;
                return;
            }

            UpdateLook();
            UpdateMovement();
        }

        private void UpdateLook()
        {
            Vector2 lookDelta = _lookAction.ReadValue<Vector2>();
            if (lookDelta.sqrMagnitude <= 0f)
            {
                return;
            }

            transform.Rotate(0f, lookDelta.x * _lookSensitivity, 0f, Space.World);
            float pitchDelta = lookDelta.y * _lookSensitivity * (InvertY ? 1f : -1f);
            _pitchDegrees = Mathf.Clamp(_pitchDegrees + pitchDelta, -_pitchClampDegrees, _pitchClampDegrees);
            if (_cameraTransform != null)
            {
                _cameraTransform.localRotation = Quaternion.Euler(_pitchDegrees, 0f, 0f);
            }
        }

        private void UpdateMovement()
        {
            Vector2 moveInput = _moveAction.ReadValue<Vector2>();
            Vector3 horizontal = (transform.right * moveInput.x) + (transform.forward * moveInput.y);
            if (horizontal.sqrMagnitude > 1f)
            {
                horizontal.Normalize();
            }

            bool isInWater = _waterZone != null && _waterZone.Area.ContainsXz(transform.position) && transform.position.y < -0.1f;
            float speed = _balance.WalkSpeed * SpeedMultiplier;
            if (isInWater && !IgnoreWaterSlowdown)
            {
                // Base: water 2.4 vs land 3.2 (25 % slowdown). "Лёгкий шаг" removes 20 % of that slowdown per rank.
                float baseSlowdown = 1f - Mathf.Clamp01(_balance.WaterWalkSpeed / Mathf.Max(0.01f, _balance.WalkSpeed));
                float reduction = Mathf.Clamp(WaterSlowdownReductionBp, 0, 10000) / 10000f;
                speed *= 1f - (baseSlowdown * (1f - reduction));
            }

            bool grounded = _characterController.isGrounded;
            if (grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_jumpRequested)
            {
                if (grounded)
                {
                    _verticalVelocity = _jumpSpeed;
                }

                _jumpRequested = false;
            }

            // Vertical motion uses a clamped step: one long frame (loading hitch, batch-mode tests) must not
            // swallow the launch impulse (gravity * dt > jump speed) or tunnel through the ground.
            float verticalDt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!grounded || _verticalVelocity > 0f)
            {
                // Covers free fall and the frames right after a jump while the controller still reports grounded.
                _verticalVelocity += _gravity * verticalDt;
            }

            Vector3 horizontalStep = horizontal * (speed * Time.deltaTime);
            Vector3 verticalStep = Vector3.up * (_verticalVelocity * verticalDt);
            _characterController.Move(horizontalStep + verticalStep);
        }

        private void OnEnable()
        {
            if (_isInitialized)
            {
                _moveAction?.Enable();
                _lookAction?.Enable();
                _jumpAction?.Enable();
            }
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _lookAction?.Disable();
            _jumpAction?.Disable();
        }

        private void OnDestroy()
        {
            if (_jumpAction != null)
            {
                _jumpAction.performed -= OnJumpPerformed;
                _jumpAction.Dispose();
            }

            _lookAction?.Dispose();
            _moveAction?.Dispose();
        }
    }
}
