using GoldTon.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoldTon.Player
{
    /// <summary>First-person walker: WASD + mouse, CharacterController, Space jump, camera shake impulses.</summary>
    public sealed class FirstPersonWalker : MonoBehaviour
    {
        private const float Gravity = -9.81f;

        [SerializeField] private BalanceConfig _balance;
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private float _lookSensitivity = 0.12f;

        private CharacterController _characterController;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private float _jumpSpeed = 3.84f;
        private bool _jumpRequested;
        private bool _isCursorLocked;
        private bool _isInitialized;
        private float _pitchDegrees;
        private float _verticalVelocity;
        private Vector3 _cameraBaseLocalPosition;
        private float _shakeRemaining;
        private float _shakeDuration;
        private float _shakeAmplitude;
        private const float PitchClamp = 85f;

        public bool IsCursorLocked => _isCursorLocked;

        public float PitchDegrees => _pitchDegrees;

        public float SpeedMultiplier { get; set; } = 1f;

        public bool IsGrounded => _characterController != null && _characterController.isGrounded;

        public float LookSensitivity
        {
            get => _lookSensitivity;
            set => _lookSensitivity = Mathf.Clamp(value, 0.02f, 0.4f);
        }

        public bool InvertY { get; set; }

        public void Configure(BalanceConfig balance, Transform cameraTransform, float lookSensitivity = 0.12f)
        {
            _balance = balance;
            _cameraTransform = cameraTransform;
            _lookSensitivity = lookSensitivity;
        }

        public void Initialize()
        {
            if (_isInitialized)
            {
                return;
            }

            _characterController = GetComponent<CharacterController>();
            // The capsule reaches 0.32 m above the eye, so the camera near plane can never poke through rock
            // when standing under a low ceiling or against a freshly dug wall (the old see-through artifact).
            _characterController.height = _balance.EyeHeight + 0.32f;
            _characterController.center = new Vector3(0f, _characterController.height * 0.5f, 0f);
            _characterController.stepOffset = 0.45f;
            _characterController.skinWidth = 0.04f;
            // High-FPS machines produce sub-millimetre per-frame moves; the default 1 mm threshold would drop them.
            _characterController.minMoveDistance = 0f;
            _jumpSpeed = Mathf.Sqrt(2f * Mathf.Abs(Gravity) * Mathf.Max(0.05f, _balance.JumpHeightMeters));

            if (_cameraTransform != null)
            {
                _cameraBaseLocalPosition = new Vector3(0f, _balance.EyeHeight, 0f);
                _cameraTransform.localPosition = _cameraBaseLocalPosition;
                _cameraTransform.localRotation = Quaternion.identity;
                Camera cameraComponent = _cameraTransform.GetComponent<Camera>();
                if (cameraComponent != null)
                {
                    cameraComponent.fieldOfView = _balance.FieldOfView;
                }
            }

            _moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            _jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _jumpAction.performed += OnJumpPerformed;
            _moveAction.Enable();
            _lookAction.Enable();
            _jumpAction.Enable();
            _isInitialized = true;
            LockCursor();
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            if (_isInitialized && _isCursorLocked)
            {
                _jumpRequested = true;
            }
        }

        public void AddShake(float amplitude, float duration = 0.3f)
        {
            _shakeAmplitude = Mathf.Max(_shakeAmplitude, amplitude);
            _shakeDuration = Mathf.Max(0.01f, duration);
            _shakeRemaining = Mathf.Max(_shakeRemaining, duration);
        }

        /// <summary>Restores a saved player position and view angles (uses the CharacterController safely).</summary>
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

            _pitchDegrees = Mathf.Clamp(pitchDegrees, -PitchClamp, PitchClamp);
            _verticalVelocity = 0f;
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
            UpdateShake();
            if (!_isInitialized || !IsCursorLocked)
            {
                _jumpRequested = false;
                return;
            }

            UpdateLook();
            UpdateMovement();
        }

        private void UpdateShake()
        {
            if (_cameraTransform == null)
            {
                return;
            }

            if (_shakeRemaining <= 0f)
            {
                return;
            }

            _shakeRemaining = Mathf.Max(0f, _shakeRemaining - Time.deltaTime);
            float falloff = _shakeDuration > 0f ? _shakeRemaining / _shakeDuration : 0f;
            Vector3 offset = Random.insideUnitSphere * (_shakeAmplitude * falloff);
            offset.z = 0f;
            _cameraTransform.localPosition = _cameraBaseLocalPosition + offset;
            if (_shakeRemaining <= 0f)
            {
                _shakeAmplitude = 0f;
                _cameraTransform.localPosition = _cameraBaseLocalPosition;
            }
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
            _pitchDegrees = Mathf.Clamp(_pitchDegrees + pitchDelta, -PitchClamp, PitchClamp);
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

            float speed = _balance.WalkSpeed * SpeedMultiplier;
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

            float verticalDt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!grounded || _verticalVelocity > 0f)
            {
                _verticalVelocity += Gravity * verticalDt;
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
