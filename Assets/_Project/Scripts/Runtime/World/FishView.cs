using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Visual of the golden fish (GDD 6.5): shows the golden fish at the water edge with a splash and a small
    /// leap, bobs/swims while the catch window is open and hides when it escapes or is caught.
    /// </summary>
    public sealed class FishView : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private Transform _visual;
        [SerializeField] private SphereCollider _collider;
        [SerializeField] private ParticleSystem _splashBurst;
        [SerializeField] private ParticleSystem _rippleLoop;
        [SerializeField] private float _bobAmplitude = 0.035f;
        [SerializeField] private float _bobSpeed = 3.4f;
        [SerializeField] private float _swimRadius = 0.55f;
        [SerializeField] private float _swimSpeed = 1.3f;
        [SerializeField] private float _leapHeight = 0.42f;

        private Vector3 _basePosition;
        private float _appearTime;
        private bool _isVisible;
        private bool _isSubscribed;

        public void Configure(
            GameSession session,
            Transform visual,
            SphereCollider fishCollider,
            ParticleSystem splashBurst,
            ParticleSystem rippleLoop)
        {
            _session = session;
            _visual = visual;
            _collider = fishCollider;
            _splashBurst = splashBurst;
            _rippleLoop = rippleLoop;
        }

        private void OnEnable()
        {
            Subscribe();
            SetVisible(false, false);
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_session == null || _isSubscribed)
            {
                return;
            }

            _session.FishAppeared += OnFishAppeared;
            _session.FishEscaped += OnFishEscaped;
            _session.FishCaught += OnFishCaught;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (_session == null || !_isSubscribed)
            {
                return;
            }

            _session.FishAppeared -= OnFishAppeared;
            _session.FishEscaped -= OnFishEscaped;
            _session.FishCaught -= OnFishCaught;
            _isSubscribed = false;
        }

        private void OnFishAppeared()
        {
            _basePosition = _session.FishPosition;
            transform.position = _basePosition;
            _appearTime = 0f;
            SetVisible(true, true);
        }

        private void OnFishEscaped()
        {
            if (_isVisible)
            {
                PlaySplash(1.2f);
            }

            SetVisible(false, false);
        }

        private void OnFishCaught()
        {
            if (_isVisible)
            {
                PlaySplash(1.5f);
            }

            SetVisible(false, false);
        }

        private void SetVisible(bool visible, bool splash)
        {
            _isVisible = visible;
            if (_visual != null)
            {
                _visual.gameObject.SetActive(visible);
            }

            if (_collider != null)
            {
                _collider.enabled = visible;
            }

            if (_rippleLoop != null)
            {
                if (visible && !_rippleLoop.isPlaying)
                {
                    _rippleLoop.Play();
                }
                else if (!visible && _rippleLoop.isPlaying)
                {
                    _rippleLoop.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (splash)
            {
                PlaySplash(1f);
            }
        }

        private void PlaySplash(float scale)
        {
            if (_splashBurst == null)
            {
                return;
            }

            _splashBurst.transform.position = _basePosition + (Vector3.up * 0.03f);
            var main = _splashBurst.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f * scale, 0.2f * scale);
            _splashBurst.Play();
        }

        private void Update()
        {
            if (!_isVisible || _visual == null)
            {
                return;
            }

            _appearTime += Time.deltaTime;
            // A short leap out of the water right after appearing (0.55 s), then it swims in a small circle.
            float leap = 0f;
            if (_appearTime < 0.55f)
            {
                float u = _appearTime / 0.55f;
                leap = Mathf.Sin(u * Mathf.PI) * _leapHeight;
            }

            float angle = _appearTime * _swimSpeed;
            Vector3 offset = new Vector3(Mathf.Cos(angle) * _swimRadius, 0f, Mathf.Sin(angle) * _swimRadius * 0.45f);
            float bob = Mathf.Sin(_appearTime * _bobSpeed) * _bobAmplitude;
            _visual.localPosition = offset + new Vector3(0f, 0.05f + leap + bob, 0f);
            float yaw = Mathf.Atan2(-Mathf.Sin(angle), Mathf.Cos(angle)) * Mathf.Rad2Deg;
            float pitch = _appearTime < 0.55f ? -Mathf.Cos((_appearTime / 0.55f) * Mathf.PI) * 32f : Mathf.Sin(_appearTime * _bobSpeed) * 6f;
            _visual.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
