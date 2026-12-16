using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// The visible miner body of the first-person player: torso, backpack, helmet, arms and legs built from primitives
    /// under the walker root. The camera sits inside the head (back faces are culled, so it never blocks the view),
    /// while the body casts a real shadow on the ground and is visible when looking down. Limbs swing with walking.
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

            // Looking steeply at your own feet: hide the body so the camera never stares into the chest geometry
            // from a few centimetres away (the shadow stays when looking ahead; standard first-person trick).
            if (_bodyRoot != null)
            {
                bool showBody = _walker == null || _walker.PitchDegrees < 55f;
                if (_bodyRoot.gameObject.activeSelf != showBody)
                {
                    _bodyRoot.gameObject.SetActive(showBody);
                }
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
            }
        }
    }
}
