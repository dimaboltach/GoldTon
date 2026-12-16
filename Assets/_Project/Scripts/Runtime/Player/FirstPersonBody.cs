using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// The player's miner body (torso, backpack, helmet, arms, legs built from primitives under the walker root).
    /// It is rendered ONLY into the shadow map (materials use the GoldTon/ShadowOnly shader), so the player never
    /// sees their own body in first person — but the body exists and casts a real moving shadow on the world,
    /// with limbs swinging as the player walks and jumps.
    /// </summary>
    public sealed class FirstPersonBody : MonoBehaviour
    {
        [SerializeField] private FirstPersonWalker _walker;
        [SerializeField] private Transform _bodyRoot;
        [SerializeField] private Transform _leftLeg;
        [SerializeField] private Transform _rightLeg;
        [SerializeField] private Transform _leftArm;
        [SerializeField] private Transform _rightArm;
        [SerializeField] private float _legSwingDegrees = 34f;
        [SerializeField] private float _armSwingDegrees = 20f;
        [SerializeField] private float _stridePerMeter = 1.9f;
        [SerializeField] private float _bobMeters = 0.028f;

        private Vector3 _lastPosition;
        private float _phase;
        private float _amplitude;
        private float _crouch;
        private bool _hasLast;

        public Transform BodyRoot => _bodyRoot;

        public void Configure(FirstPersonWalker walker, Transform bodyRoot, Transform leftLeg, Transform rightLeg, Transform leftArm, Transform rightArm)
        {
            _walker = walker;
            _bodyRoot = bodyRoot;
            _leftLeg = leftLeg;
            _rightLeg = rightLeg;
            _leftArm = leftArm;
            _rightArm = rightArm;
        }

        private void OnEnable()
        {
            _hasLast = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 position = transform.position;
            float speed = 0f;
            if (_hasLast)
            {
                Vector3 delta = position - _lastPosition;
                delta.y = 0f;
                speed = delta.magnitude / dt;
            }

            _lastPosition = position;
            _hasLast = true;

            bool grounded = _walker == null || _walker.IsGrounded;
            float target = grounded ? Mathf.Clamp01(speed / 3.6f) : 0f;
            _amplitude = Mathf.MoveTowards(_amplitude, target, dt * 6f);
            if (target > 0f)
            {
                _phase += speed * dt * _stridePerMeter;
                if (_phase > Mathf.PI * 200f)
                {
                    _phase -= Mathf.PI * 200f;
                }
            }

            float swing = Mathf.Sin(_phase) * _amplitude;
            float legAngle = _legSwingDegrees * swing;
            float armAngle = _armSwingDegrees * swing;
            if (!grounded)
            {
                // Light airborne tuck: one leg forward, the other back.
                legAngle = 16f;
                armAngle = -12f;
            }

            if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Euler(legAngle, 0f, 0f);
            if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Euler(-legAngle, 0f, 0f);
            if (_leftArm != null) _leftArm.localRotation = Quaternion.Euler(-armAngle, 0f, 0f);
            if (_rightArm != null) _rightArm.localRotation = Quaternion.Euler(armAngle, 0f, 0f);
            if (_bodyRoot != null)
            {
                // The body root sits at the feet; the bob follows the stride but never drops below the ground.
                float bob = Mathf.Abs(Mathf.Sin(_phase)) * _bobMeters * _amplitude;
                Vector3 local = _bodyRoot.localPosition;
                local.y = bob;
                _bodyRoot.localPosition = local;

                // Crouch (feedback 16.12.2026): the view and the hands lowered with the camera, but the body kept
                // standing, so the shadow stayed tall. Squash the shadow body around the feet in sync with the capsule.
                float crouchTarget = _walker != null ? _walker.CrouchAmount : 0f;
                _crouch = Mathf.MoveTowards(_crouch, crouchTarget, dt * 7f);
                _bodyRoot.localScale = new Vector3(Mathf.Lerp(1f, 1.08f, _crouch), Mathf.Lerp(1f, 0.68f, _crouch), Mathf.Lerp(1f, 1.08f, _crouch));
            }
        }
    }
}
