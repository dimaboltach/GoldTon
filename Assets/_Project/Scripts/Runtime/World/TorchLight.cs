using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Placed camp torch: a small warm point light with a soft, non-repeating flame flicker, a rising smoke
    /// particle trail and a looping ember-crackle sound (v2.30).
    /// </summary>
    public sealed class TorchLight : MonoBehaviour
    {
        [SerializeField] private Light _light;
        [SerializeField] private float _baseIntensity = 2.6f;
        [SerializeField] private ParticleSystem _smoke;
        [SerializeField] private AudioSource _embers;

        private float _seed;

        public float BaseIntensity => _baseIntensity;
        public Light Light => _light;
        public ParticleSystem Smoke => _smoke;
        public AudioSource Embers => _embers;

        public void Configure(Light light, float baseIntensity, ParticleSystem smoke = null, AudioSource embers = null)
        {
            _light = light;
            _baseIntensity = Mathf.Max(0.1f, baseIntensity);
            _smoke = smoke;
            _embers = embers;
        }

        private void Awake()
        {
            if (_light == null)
            {
                _light = GetComponentInChildren<Light>(true);
            }

            if (_smoke == null)
            {
                _smoke = GetComponentInChildren<ParticleSystem>(true);
            }

            if (_embers == null)
            {
                foreach (AudioSource source in GetComponentsInChildren<AudioSource>(true))
                {
                    if (source != null && source.loop)
                    {
                        _embers = source;
                        break;
                    }
                }
            }

            Vector3 p = transform.position;
            _seed = Mathf.Repeat((p.x * 12.9898f) + (p.z * 78.233f) + (p.y * 37.719f), 97f) + 1f;
            Apply(0f);
        }

        private void OnEnable()
        {
            if (_smoke != null && !_smoke.isPlaying)
            {
                _smoke.Play(true);
            }

            if (_embers != null && _embers.clip != null && !_embers.isPlaying)
            {
                _embers.Play();
            }
        }

        private void Update()
        {
            Apply(Time.time);
        }

        private void Apply(float time)
        {
            if (_light == null)
            {
                return;
            }

            float slow = Mathf.PerlinNoise(_seed, time * 4.3f);
            float fast = Mathf.PerlinNoise(_seed + 19.7f, time * 11.5f);
            _light.intensity = _baseIntensity * (0.82f + (0.16f * slow) + (0.06f * fast));
        }
    }
}
