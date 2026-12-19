using GoldTon.Economy;
using GoldTon.World;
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
        private Vector3 _horizontalVelocity;
        private InputAction _crouchAction;
        private GameSession _session;
        private LadderView _climbLadder;
        private bool _isClimbing;
        private float _climbCooldown;
        private float _jumpHeightMultiplier = 1f;
        private const float ClimbSpeed = 2.35f;
        private bool _isCrouching;
        private float _standHeight;
        private float _crouchHeight;
        private readonly Collider[] _headroomBuffer = new Collider[8];
        private const float CrouchEyeHeight = 0.98f;
        private const float CrouchSpeedMultiplier = 0.55f;
        private const float AirControlAcceleration = 7f;
        private const float CrouchTransitionSpeed = 4.5f;
        private Vector3 _cameraBaseLocalPosition;
        private Vector3 _cameraAppliedLocalPosition;
        private float _shakeRemaining;
        private float _shakeDuration;
        private float _shakeAmplitude;
        private const float PitchClamp = 85f;

        public bool IsCursorLocked => _isCursorLocked;

        public float PitchDegrees => _pitchDegrees;

        public float SpeedMultiplier { get; set; } = 1f;

        public bool IsGrounded => _characterController != null && _characterController.isGrounded;

        public bool IsCrouching => _isCrouching;

        public bool IsClimbing => _isClimbing;

        /// <summary>Multiplier for the jump height from the «Прыжок» card (1 = base 0.75 m, 1.40 at level 5).</summary>
        public float JumpHeightMultiplier
        {
            get => _jumpHeightMultiplier;
            set
            {
                _jumpHeightMultiplier = Mathf.Clamp(value, 0.5f, 3f);
                RefreshJumpSpeed();
            }
        }

        /// <summary>0 = standing, 1 = fully crouched (used by the shadow body so the shadow crouches too).</summary>
        public float CrouchAmount
        {
            get
            {
                if (_characterController == null || _standHeight <= _crouchHeight + 0.001f)
                {
                    return 0f;
                }

                return Mathf.Clamp01((_standHeight - _characterController.height) / (_standHeight - _crouchHeight));
            }
        }

        /// <summary>Current capsule height (shrinks when crouching).</summary>
        public float CurrentHeight => _characterController != null ? _characterController.height : 0f;

        /// <summary>Target camera eye height above the feet.</summary>
        public float CurrentEyeHeight => _cameraBaseLocalPosition.y;

        /// <summary>Real local height of the camera transform (what the player actually sees; crouch must change it).</summary>
        public float CameraLocalHeight => _cameraTransform != null ? _cameraTransform.localPosition.y : _cameraBaseLocalPosition.y;

        /// <summary>Extra multiplier for the current action (e.g. winding up a heavy pickaxe swing).</summary>
        public float ActionSpeedMultiplier { get; set; } = 1f;

        /// <summary>Horizontal velocity used for movement (kept while airborne: air momentum).</summary>
        public Vector3 HorizontalVelocity => _horizontalVelocity;

        public float StandHeight => _standHeight;

        public float CrouchHeight => _crouchHeight;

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
            _standHeight = _balance.EyeHeight + 0.32f;
            _crouchHeight = Mathf.Min(1.15f, _standHeight);
            _characterController.height = _standHeight;
            _characterController.center = new Vector3(0f, _standHeight * 0.5f, 0f);
            _characterController.stepOffset = 0.45f;
            _characterController.skinWidth = 0.04f;
            // High-FPS machines produce sub-millimetre per-frame moves; the default 1 mm threshold would drop them.
            _characterController.minMoveDistance = 0f;
            _session = _session != null ? _session : FindAnyObjectByType<GameSession>();
            RefreshJumpSpeed();

            if (_cameraTransform != null)
            {
                _cameraBaseLocalPosition = new Vector3(0f, _balance.EyeHeight, 0f);
                _cameraTransform.localPosition = _cameraBaseLocalPosition;
                _cameraAppliedLocalPosition = _cameraBaseLocalPosition;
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
            _crouchAction = new InputAction("Crouch", InputActionType.Button);
            _crouchAction.AddBinding("<Keyboard>/leftCtrl");
            _crouchAction.AddBinding("<Keyboard>/c");
            _moveAction.Enable();
            _lookAction.Enable();
            _jumpAction.Enable();
            _crouchAction.Enable();
            _isInitialized = true;
            LockCursor();
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            if (_session != null && (_session.IsPouringCrusher || _session.IsChatInputActive))
            {
                return;
            }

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

        /// <summary>Sets the view angles directly (used by the finale cutscene camera pan).</summary>
        public void SetLookAngles(float yawDegrees, float pitchDegrees)
        {
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            _pitchDegrees = Mathf.Clamp(pitchDegrees, -PitchClamp, PitchClamp);
            if (_cameraTransform != null)
            {
                _cameraTransform.localRotation = Quaternion.Euler(_pitchDegrees, 0f, 0f);
            }
        }

        /// <summary>Turns the view toward a world point at a limited angular speed (cutscenes).</summary>
        public void LookTowards(Vector3 worldPoint, float maxDegrees)
        {
            Vector3 eye = _cameraTransform != null ? _cameraTransform.position : transform.position + (Vector3.up * _balance.EyeHeight);
            Vector3 direction = worldPoint - eye;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            direction.Normalize();
            float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float targetPitch = -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetYaw, maxDegrees);
            float pitch = Mathf.MoveTowards(_pitchDegrees, targetPitch, maxDegrees);
            SetLookAngles(yaw, pitch);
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
            _horizontalVelocity = Vector3.zero;
            _isCrouching = false;
            StopClimbing();
            _climbCooldown = 0f;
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

            if (_session != null && _session.IsChatInputActive)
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

            Vector3 offset = Vector3.zero;
            if (_shakeRemaining > 0f)
            {
                _shakeRemaining = Mathf.Max(0f, _shakeRemaining - Time.deltaTime);
                float falloff = _shakeDuration > 0f ? _shakeRemaining / _shakeDuration : 0f;
                offset = Random.insideUnitSphere * (_shakeAmplitude * falloff);
                offset.z = 0f;
                if (_shakeRemaining <= 0f)
                {
                    _shakeAmplitude = 0f;
                }
            }

            // The camera always follows its base height (crouch lowers it) plus any active shake. Before v2.5 this
            // ran only while shaking, so the capsule shrank and the walk slowed down but the view never went down.
            _cameraAppliedLocalPosition = _cameraBaseLocalPosition + offset;
            _cameraTransform.localPosition = _cameraAppliedLocalPosition;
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

        private void RefreshJumpSpeed()
        {
            if (_balance == null)
            {
                return;
            }

            _jumpSpeed = Mathf.Sqrt(2f * Mathf.Abs(Gravity) * Mathf.Max(0.05f, _balance.JumpHeightMeters * _jumpHeightMultiplier));
        }

        private void UpdateMovement()
        {
            float dt = Time.deltaTime;
            bool grounded = _characterController.isGrounded;
            if (_climbCooldown > 0f)
            {
                _climbCooldown = Mathf.Max(0f, _climbCooldown - dt);
            }

            // Crouch: hold Ctrl (or C). Standing up again requires free headroom above the crouched capsule.
            bool wantCrouch = _crouchAction != null && _crouchAction.IsPressed();
            if (wantCrouch && !_isCrouching)
            {
                _isCrouching = true;
            }
            else if (!wantCrouch && _isCrouching && HasHeadroom())
            {
                _isCrouching = false;
            }

            float targetHeight = _isCrouching ? _crouchHeight : _standHeight;
            if (Mathf.Abs(_characterController.height - targetHeight) > 0.001f)
            {
                float newHeight = Mathf.MoveTowards(_characterController.height, targetHeight, CrouchTransitionSpeed * dt);
                _characterController.height = newHeight;
                _characterController.center = new Vector3(0f, newHeight * 0.5f, 0f);
            }

            float targetEye = _isCrouching ? CrouchEyeHeight : _balance.EyeHeight;
            if (_cameraTransform != null)
            {
                _cameraBaseLocalPosition.y = Mathf.MoveTowards(_cameraBaseLocalPosition.y, targetEye, CrouchTransitionSpeed * dt);
            }

            Vector2 moveInput = _moveAction.ReadValue<Vector2>();
            // Ladders: walking into a placed ladder (W while facing the wall) climbs it; S backs down onto it from
            // the top; Space hops off. While climbing gravity is off and the player holds on when no key is pressed.
            if (_isClimbing)
            {
                UpdateClimbing(moveInput, dt);
                return;
            }

            if (Mathf.Abs(moveInput.y) > 0.15f && TryStartClimb(moveInput))
            {
                UpdateClimbing(moveInput, dt);
                return;
            }

            Vector3 horizontal = (transform.right * moveInput.x) + (transform.forward * moveInput.y);
            if (horizontal.sqrMagnitude > 1f)
            {
                horizontal.Normalize();
            }

            float speed = _balance.WalkSpeed * SpeedMultiplier * ActionSpeedMultiplier * (_isCrouching ? CrouchSpeedMultiplier : 1f);
            Vector3 desired = horizontal * speed;
            if (grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_jumpRequested)
            {
                if (grounded && !_isCrouching)
                {
                    _verticalVelocity = _jumpSpeed;
                }

                _jumpRequested = false;
            }

            // Horizontal motion:
            //  - on the ground the character follows input directly (snappy start/stop);
            //  - in the air the momentum is kept: releasing W does not stop you mid-flight, it only lets the
            //    retained velocity bleed off slowly, while held input steers with limited air control.
            if (grounded)
            {
                // Snappy, direct control on the ground (same feel as before, including a jump started on the same frame).
                _horizontalVelocity = desired;
            }
            else
            {
                // In the air: retained momentum, only slow steering / bleed-off toward the held input.
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, desired, AirControlAcceleration * dt);
            }

            float verticalDt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!grounded || _verticalVelocity > 0f)
            {
                _verticalVelocity += Gravity * verticalDt;
            }

            Vector3 horizontalStep = _horizontalVelocity * Time.deltaTime;
            Vector3 verticalStep = Vector3.up * (_verticalVelocity * verticalDt);
            CollisionFlags flags = _characterController.Move(horizontalStep + verticalStep);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        // ------------------------------------------------------------------ Ladders

        private bool TryStartClimb(Vector2 moveInput)
        {
            if (_climbCooldown > 0f || _session == null || _characterController == null)
            {
                return false;
            }

            var ladders = _session.Ladders;
            if (ladders == null || ladders.Count == 0)
            {
                return false;
            }

            bool wantUp = moveInput.y > 0.15f;
            bool wantDown = moveInput.y < -0.15f;
            if (!wantUp && !wantDown)
            {
                return false;
            }

            LadderView best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < ladders.Count; i++)
            {
                LadderView ladder = ladders[i];
                if (ladder == null || !ladder.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 local = ladder.ToLocal(transform.position);
                if (local.y < -0.25f || local.y > ladder.Height + 0.45f)
                {
                    continue;
                }

                if (local.z < -0.25f || local.z > 0.95f || Mathf.Abs(local.x) > (ladder.Width * 0.5f) + 0.38f)
                {
                    continue;
                }

                float facing = Vector3.Dot(transform.forward, -ladder.OutwardNormal);
                if (wantUp)
                {
                    if (facing < 0.10f || local.y >= ladder.Height - 0.08f)
                    {
                        continue;
                    }
                }
                else
                {
                    if (facing < -0.45f || local.y <= 0.30f)
                    {
                        continue;
                    }
                }

                float score = Mathf.Abs(local.x) + Mathf.Abs(local.z - 0.43f);
                if (score < bestScore)
                {
                    best = ladder;
                    bestScore = score;
                }
            }

            if (best == null)
            {
                return false;
            }

            _climbLadder = best;
            _isClimbing = true;
            _verticalVelocity = 0f;
            _horizontalVelocity = Vector3.zero;
            return true;
        }

        private void UpdateClimbing(Vector2 moveInput, float dt)
        {
            if (_climbLadder == null)
            {
                StopClimbing();
                return;
            }

            LadderView ladder = _climbLadder;
            Vector3 feet = transform.position;
            Vector3 local = ladder.ToLocal(feet);
            float inputY = Mathf.Abs(moveInput.y) > 0.15f ? Mathf.Sign(moveInput.y) : 0f;

            if (_jumpRequested)
            {
                // Jump off the ladder backwards and away from the wall.
                _jumpRequested = false;
                Vector3 outwardJump = ladder.OutwardNormal;
                StopClimbing();
                _verticalVelocity = _jumpSpeed * 0.85f;
                _horizontalVelocity = outwardJump * 3.2f;
                return;
            }

            if (inputY > 0f && local.y >= ladder.Height - 0.10f)
            {
                LadderView next = FindLadderAbove(ladder, feet);
                if (next != null)
                {
                    _climbLadder = next;
                    ladder = next;
                    local = ladder.ToLocal(feet);
                }
                else if (HasStepOffSpace(ladder, feet))
                {
                    // Top of the ladder with open space ahead: step off onto the ledge.
                    StopClimbing();
                    _climbCooldown = 0.45f;
                    _verticalVelocity = 1.15f;
                    _horizontalVelocity = transform.forward * Mathf.Max(2.0f, _balance.WalkSpeed * 0.65f);
                    return;
                }
                else
                {
                    // Rock wall continues above: hold at the top of this ladder (place another one to go higher).
                    inputY = 0f;
                }
            }

            Vector3 targetLine = ladder.BasePosition + (ladder.OutwardNormal * 0.43f);
            Vector3 snap = targetLine - transform.position;
            snap.y = 0f;
            snap = Vector3.ClampMagnitude(snap, 4f * dt);
            Vector3 step = (Vector3.up * (inputY * ClimbSpeed * dt)) + snap;
            _characterController.Move(step);
            _verticalVelocity = 0f;
            _horizontalVelocity = Vector3.zero;

            local = ladder.ToLocal(transform.position);
            if (local.z < -0.30f || local.z > 1.15f || Mathf.Abs(local.x) > (ladder.Width * 0.5f) + 0.55f)
            {
                StopClimbing();
                return;
            }

            if (inputY < 0f && local.y <= 0.02f && _characterController.isGrounded)
            {
                StopClimbing();
                return;
            }

            if (local.y < -0.30f)
            {
                StopClimbing();
            }
        }

        private LadderView FindLadderAbove(LadderView current, Vector3 feet)
        {
            if (_session == null)
            {
                return null;
            }

            var ladders = _session.Ladders;
            if (ladders == null || ladders.Count == 0)
            {
                return null;
            }

            LadderView best = null;
            float bestTop = current.TopPosition.y + 0.25f;
            for (int i = 0; i < ladders.Count; i++)
            {
                LadderView ladder = ladders[i];
                if (ladder == null || ladder == current || ladder.TopPosition.y <= bestTop)
                {
                    continue;
                }

                Vector3 local = ladder.ToLocal(feet);
                if (local.y < -0.15f || local.y > ladder.Height - 0.15f)
                {
                    continue;
                }

                if (local.z < -0.25f || local.z > 0.95f || Mathf.Abs(local.x) > (ladder.Width * 0.5f) + 0.38f)
                {
                    continue;
                }

                best = ladder;
                bestTop = ladder.TopPosition.y;
            }

            return best;
        }

        private static bool HasStepOffSpace(LadderView ladder, Vector3 feet)
        {
            Vector3 origin = feet + (Vector3.up * 0.75f) + (ladder.OutwardNormal * 0.15f);
            return !Physics.Raycast(origin, -ladder.OutwardNormal, 0.95f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void StopClimbing()
        {
            _isClimbing = false;
            _climbLadder = null;
        }

        /// <summary>Can the capsule return to full standing height without clipping into a ceiling?</summary>
        private bool HasHeadroom()
        {
            float radius = 0.33f;
            Vector3 bottom = transform.position + (Vector3.up * (radius + 0.02f));
            Vector3 top = transform.position + (Vector3.up * Mathf.Max(radius + 0.03f, _standHeight - radius - 0.02f));
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _headroomBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = _headroomBuffer[i];
                if (other != null && !other.transform.IsChildOf(transform))
                {
                    return false;
                }
            }

            return true;
        }

        private void OnEnable()
        {
            if (_isInitialized)
            {
                _moveAction?.Enable();
                _lookAction?.Enable();
                _jumpAction?.Enable();
                _crouchAction?.Enable();
            }
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _lookAction?.Disable();
            _jumpAction?.Disable();
            _crouchAction?.Disable();
        }

        private void OnDestroy()
        {
            if (_jumpAction != null)
            {
                _jumpAction.performed -= OnJumpPerformed;
                _jumpAction.Dispose();
            }

            _crouchAction?.Dispose();
            _lookAction?.Dispose();
            _moveAction?.Dispose();
        }
    }
}
