using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// The camp merchant NPC (feedback 18.12.2026: a real shop-keeper who stands at his stall, talks to the player and
    /// opens the shop / upgrades screen on E). He gently breathes, turns to face the player when they come close and
    /// waves his right arm while they are near or right after a conversation.
    /// </summary>
    public sealed class MerchantNpcView : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private Transform _armR;

        private Vector3 _baseLocalPosition;
        private float _baseYaw;
        private float _waveTimer;
        private bool _wired;

        /// <summary>True while the merchant is waving (set by TalkToMerchant through Wave()).</summary>
        public bool IsWaving => _waveTimer > 0f;

        public void Configure(GameSession session, Transform armR)
        {
            _session = session;
            _armR = armR;
        }

        private void Start()
        {
            _wired = true;
            _baseLocalPosition = transform.localPosition;
            _baseYaw = transform.eulerAngles.y;
        }

        /// <summary>Starts a short friendly wave (called when the player talks to the merchant).</summary>
        public void Wave()
        {
            _waveTimer = 2.4f;
        }

        private void Update()
        {
            if (!_wired)
            {
                _baseLocalPosition = transform.localPosition;
                _baseYaw = transform.eulerAngles.y;
                _wired = true;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float time = Time.time;
            if (_waveTimer > 0f)
            {
                _waveTimer = Mathf.Max(0f, _waveTimer - dt);
            }

            float distance = 999f;
            Vector3 toPlayer = Vector3.zero;
            if (_session != null && _session.Walker != null)
            {
                toPlayer = _session.Walker.transform.position - transform.position;
                toPlayer.y = 0f;
                distance = toPlayer.magnitude;
            }

            // Turn toward the player when they are close; return to the stall pose when they leave.
            bool near = distance < 7.5f;
            float targetYaw = near && distance > 0.05f ? Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg : _baseYaw;
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetYaw, 230f * dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.localPosition = _baseLocalPosition + new Vector3(0f, Mathf.Sin(time * 1.7f) * 0.015f, 0f);

            if (_armR != null)
            {
                bool waving = _waveTimer > 0f || distance < 4.2f;
                float targetZ = waving ? 142f + (Mathf.Sin(time * 9f) * 20f) : 0f;
                Vector3 euler = _armR.localEulerAngles;
                float z = Mathf.LerpAngle(euler.z, targetZ, Mathf.Clamp01(dt * 8f));
                _armR.localRotation = Quaternion.Euler(0f, 0f, z);
            }
        }
    }
}
