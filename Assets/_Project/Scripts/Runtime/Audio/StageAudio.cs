using System;
using GoldTon.Player;
using GoldTon.World;
using UnityEngine;

namespace GoldTon.Audio
{
    /// <summary>Mountain ambience (forest loop + music) and event sounds: rock strikes, explosions, coins, UI, footsteps.</summary>
    public sealed class StageAudio : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private FirstPersonWalker _walker;
        [SerializeField] private AudioSource _ambienceSource;
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private AudioSource _sfxSource;
        [SerializeField] private AudioClip[] _digClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _coinClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _stepClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _uiClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _boomClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _crushClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _truckClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip _rainClip;
        [SerializeField] private float _stepDistance = 1.55f;
        [SerializeField] private float _stepVolume = 0.32f;

        private Vector3 _lastStepPosition;
        private float _stepAccumulator;
        private bool _hasStepOrigin;
        private bool _started;
        private bool _isSubscribed;
        private float _ambienceBaseVolume;
        private float _musicBaseVolume;
        private float _musicScale = 1f;
        private float _sfxScale = 1f;
        private float _ambienceScale = 1f;
        private AudioSource _crushLoopSource;
        private AudioSource _rainSource;
        private static AudioClip _rainClipCache;
        private float _rainVolume;

        /// <summary>The recorded CC0 rain loop wired by the scene builder (Ylmir, «Rain (loopable)», 45 s); empty in raw tests.</summary>
        public AudioClip RainClip => _rainClip;

        /// <summary>How many footstep sounds have been played (used by tests to verify silence while airborne).</summary>
        public int FootstepCount { get; private set; }

        /// <summary>Extra clips authored by the scene builder: crusher loop, truck rumble and the weather rain loop.</summary>
        public void ConfigureExtraClips(AudioClip[] crushClips, AudioClip[] truckClips, AudioClip rainClip = null)
        {
            _crushClips = crushClips ?? Array.Empty<AudioClip>();
            _truckClips = truckClips ?? Array.Empty<AudioClip>();
            _rainClip = rainClip;
        }

        private void EnsureCrushLoop()
        {
            if (_crushLoopSource == null)
            {
                var loopObject = new GameObject("CrushLoop");
                loopObject.transform.SetParent(transform, false);
                _crushLoopSource = loopObject.AddComponent<AudioSource>();
                _crushLoopSource.spatialBlend = 0f;
                _crushLoopSource.playOnAwake = false;
                _crushLoopSource.loop = true;
                _crushLoopSource.priority = 48;
                if (_crushClips != null && _crushClips.Length > 0)
                {
                    _crushLoopSource.clip = _crushClips[0];
                }
            }
        }

        public void Configure(
            GameSession session,
            FirstPersonWalker walker,
            AudioSource ambienceSource,
            AudioSource musicSource,
            AudioSource sfxSource,
            AudioClip[] digClips,
            AudioClip[] coinClips,
            AudioClip[] stepClips,
            AudioClip[] uiClips,
            AudioClip[] boomClips)
        {
            _session = session;
            _walker = walker;
            _ambienceSource = ambienceSource;
            _musicSource = musicSource;
            _sfxSource = sfxSource;
            _digClips = digClips ?? Array.Empty<AudioClip>();
            _coinClips = coinClips ?? Array.Empty<AudioClip>();
            _stepClips = stepClips ?? Array.Empty<AudioClip>();
            _uiClips = uiClips ?? Array.Empty<AudioClip>();
            _boomClips = boomClips ?? Array.Empty<AudioClip>();
            _ambienceBaseVolume = ambienceSource != null ? ambienceSource.volume : 0f;
            _musicBaseVolume = musicSource != null ? musicSource.volume : 0f;
        }

        public void SetVolumeScales(float music, float sfx, float ambience)
        {
            _musicScale = Mathf.Clamp01(music);
            _sfxScale = Mathf.Clamp01(sfx);
            _ambienceScale = Mathf.Clamp01(ambience);
            if (_ambienceSource != null) _ambienceSource.volume = _ambienceBaseVolume * _ambienceScale;
            if (_musicSource != null) _musicSource.volume = _musicBaseVolume * _musicScale;
        }

        private void OnEnable()
        {
            if (_session != null && !_isSubscribed)
            {
                _session.BlockDug += OnBlockDug;
                _session.Exploded += OnExploded;
                _session.Collapsed += OnCollapsed;
                _session.ToolChanged += OnToolChanged;
                _session.LevelGained += OnLevelGained;
                _session.GoalCompleted += OnGoalCompleted;
                _session.ArtifactCollected += OnArtifactCollected;
                _session.CrushStarted += OnCrushStarted;
                _session.CrushCompleted += OnCrushCompleted;
                _session.FinaleCutsceneStarted += OnFinaleCutsceneStarted;
                _isSubscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_session != null && _isSubscribed)
            {
                _session.BlockDug -= OnBlockDug;
                _session.Exploded -= OnExploded;
                _session.Collapsed -= OnCollapsed;
                _session.ToolChanged -= OnToolChanged;
                _session.LevelGained -= OnLevelGained;
                _session.GoalCompleted -= OnGoalCompleted;
                _session.ArtifactCollected -= OnArtifactCollected;
                _session.CrushStarted -= OnCrushStarted;
                _session.CrushCompleted -= OnCrushCompleted;
                _session.FinaleCutsceneStarted -= OnFinaleCutsceneStarted;
                if (_crushLoopSource != null)
                {
                    _crushLoopSource.Stop();
                }

                _isSubscribed = false;
            }
        }

        private void Start()
        {
            _ambienceBaseVolume = _ambienceSource != null ? _ambienceSource.volume : 0f;
            _musicBaseVolume = _musicSource != null ? _musicSource.volume : 0f;
            EnsureLooping(_ambienceSource);
            EnsureLooping(_musicSource);
            SetVolumeScales(_musicScale, _sfxScale, _ambienceScale);
            _started = true;
        }

        private static void EnsureLooping(AudioSource source)
        {
            if (source != null && source.clip != null && !source.isPlaying)
            {
                source.loop = true;
                source.Play();
            }
        }

        private void OnBlockDug(int material, Vector3 position, bool heavy)
        {
            float pitchLow = heavy ? 0.72f : 0.9f;
            PlayRandom(_digClips, heavy ? 0.75f : 0.6f, pitchLow, 1.1f);
        }

        private void OnCollapsed(Vector3 center, int voxels)
        {
            if (voxels >= 4)
            {
                PlayRandom(_boomClips, 0.55f, 0.7f, 0.85f);
            }
        }

        private void OnExploded(Vector3 position, float radius)
        {
            PlayRandom(_boomClips, 0.95f, 0.62f, 0.72f);
            PlayRandom(_coinClips, 0.3f, 0.7f, 0.8f);
        }

        private void OnArtifactCollected(int index)
        {
            PlayRandom(_uiClips, 0.5f, 1.3f, 1.45f);
            PlayRandom(_coinClips, 0.55f, 1.1f, 1.2f);
        }

        private void OnLevelGained(int level)
        {
            PlayRandom(_uiClips, 0.4f, 1.18f, 1.26f);
        }

        private void OnGoalCompleted(int index)
        {
            PlayRandom(_uiClips, 0.36f, 1.06f, 1.12f);
        }

        private void OnToolChanged(ToolId tool)
        {
            if (_started)
            {
                PlayRandom(_uiClips, 0.22f, 0.98f, 1.04f);
            }
        }

        private void OnCrushStarted()
        {
            EnsureCrushLoop();
            if (_crushLoopSource != null && _crushLoopSource.clip != null)
            {
                _crushLoopSource.pitch = 0.82f;
                _crushLoopSource.volume = 0.55f * Mathf.Clamp01(_sfxScale);
                _crushLoopSource.Play();
            }

            PlayRandom(_boomClips, 0.55f, 0.6f, 0.7f);
        }

        private void OnCrushCompleted(int pieces, long goldDg)
        {
            if (_crushLoopSource != null)
            {
                _crushLoopSource.Stop();
            }

            // Coins counted out + truck leaving with the load.
            PlayRandom(_coinClips, 0.75f, 0.95f, 1.05f);
            PlayRandom(_coinClips, 0.6f, 1.15f, 1.25f);
            PlayRandom(_uiClips, 0.5f, 1.25f, 1.35f);
            PlayRandom(_truckClips, 0.6f, 0.55f, 0.65f);
        }

        private void OnFinaleCutsceneStarted()
        {
            PlayRandom(_truckClips, 0.75f, 0.5f, 0.58f);
        }

        private void PlayRandom(AudioClip[] clips, float volume, float pitchMin, float pitchMax)
        {
            if (_sfxSource == null || clips == null || clips.Length == 0)
            {
                return;
            }

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip == null)
            {
                return;
            }

            _sfxSource.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            _sfxSource.PlayOneShot(clip, volume * _sfxScale);
        }

        /// <summary>
        /// Weather ambience: a real 45-second CC0 rain loop (Ylmir, OpenGameArt «Rain (loopable)», 3.ogg) wired by the
        /// scene builder, fading in with rain / storm / hail (and whispering quietly in snow), scaled by the ambience
        /// volume setting. The old 3-second procedural bed stays only as a fallback when no clip is assigned.
        /// </summary>
        private void UpdateWeatherAudio(float dt)
        {
            WeatherView weather = _session != null ? _session.Weather : null;
            float target = 0f;
            float pitch = 1f;
            if (weather != null)
            {
                // Soft background bed: loud hiss hurt the ears (feedback 18.12.2026: «ай, ушам больно»).
                target = (weather.RainIntensity * 0.24f) + (weather.StormIntensity * 0.05f) + (weather.HailIntensity * 0.15f) + (weather.SnowIntensity * 0.045f);
                // The recorded loop (3.ogg, RMS about -27 dBFS) is ~5 dB quieter than the old procedural bed (-22 dBFS);
                // gain 1.78 keeps the same perceived rain level as before.
                if (_rainClip != null)
                {
                    target *= 1.78f;
                }

                target *= Mathf.Clamp01(Mathf.Max(_ambienceScale, _sfxScale * 0.8f));
                pitch = 1f + (weather.HailIntensity * 0.18f) - (weather.SnowIntensity * 0.08f);
            }

            _rainVolume = Mathf.MoveTowards(_rainVolume, target, Mathf.Max(0.0001f, dt) * 0.85f);
            if (_rainVolume <= 0.002f)
            {
                if (_rainSource != null && _rainSource.isPlaying)
                {
                    _rainSource.Stop();
                }

                return;
            }

            if (_rainSource == null)
            {
                AudioClip clip = _rainClip;
                if (clip == null)
                {
                    if (_rainClipCache == null)
                    {
                        _rainClipCache = CreateRainClip();
                    }

                    clip = _rainClipCache;
                }

                var rainObject = new GameObject("RainLoop");
                rainObject.transform.SetParent(transform, false);
                _rainSource = rainObject.AddComponent<AudioSource>();
                _rainSource.clip = clip;
                _rainSource.loop = true;
                _rainSource.spatialBlend = 0f;
                _rainSource.playOnAwake = false;
                _rainSource.priority = 64;
                _rainSource.volume = 0f;
            }

            if (!_rainSource.isPlaying)
            {
                _rainSource.Play();
            }

            _rainSource.volume = _rainVolume;
            _rainSource.pitch = Mathf.Lerp(_rainSource.pitch, pitch, 0.08f);
        }

        /// <summary>Fallback only: synthesises a 3-second seamless rain bed (hiss + soft low rumble + slow gusts) as mono PCM.</summary>
        private static AudioClip CreateRainClip()
        {
            const int sampleRate = 44100;
            const float seconds = 3f;
            int count = Mathf.RoundToInt(sampleRate * seconds);
            int fade = sampleRate / 5;
            var rng = new System.Random(20261217);
            var raw = new float[count + fade];
            float low = 0f;
            float low2 = 0f;
            float mid = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float white = ((float)rng.NextDouble() * 2f) - 1f;
                low += 0.11f * (white - low);
                low2 += 0.006f * (white - low2);
                mid += 0.28f * ((white - low) - mid);
                float hiss = white - low;
                float t = i / (float)sampleRate;
                float gust = 0.84f + (0.11f * Mathf.Sin(t * 2.1f)) + (0.05f * Mathf.Sin((t * 5.7f) + 1.3f));
                // Sparse heavier drops on top of the steady bed.
                float drop = 0f;
                if (rng.NextDouble() < 0.0009)
                {
                    drop = (((float)rng.NextDouble() * 0.6f) + 0.4f) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                }

                // Rolled-off (dark) rain bed: mostly soft low/mid noise, only a little high hiss.
                float value = ((hiss * 0.12f) + (mid * 0.42f) + (low * 0.40f) + (low2 * 1.25f) + drop * 0.10f) * gust * 0.55f;
                raw[i] = Mathf.Clamp(value, -0.8f, 0.8f);
            }

            // Crossfade the tail into the head so the loop point is inaudible.
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (i < fade)
                {
                    float u = i / (float)fade;
                    samples[i] = (raw[i] * u) + (raw[count + i] * (1f - u));
                }
                else
                {
                    samples[i] = raw[i];
                }
            }

            AudioClip clip = AudioClip.Create("RainLoop", count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void Update()
        {
            UpdateWeatherAudio(Time.unscaledDeltaTime);
            if (_walker == null || !_walker.IsCursorLocked)
            {
                _hasStepOrigin = false;
                return;
            }

            // No footsteps while airborne (jumping / falling) or while climbing a ladder: the walking sound must stop
            // as soon as the feet leave the ground, even if W is held and the player keeps moving forward.
            if (!_walker.IsGrounded || _walker.IsClimbing)
            {
                _hasStepOrigin = false;
                _stepAccumulator = 0f;
                return;
            }

            Vector3 position = _walker.transform.position;
            if (!_hasStepOrigin)
            {
                _hasStepOrigin = true;
                _lastStepPosition = position;
                _stepAccumulator = 0f;
                return;
            }

            Vector3 delta = position - _lastStepPosition;
            delta.y = 0f;
            _lastStepPosition = position;
            float distance = delta.magnitude;
            if (distance > 0.5f)
            {
                _stepAccumulator = 0f;
                return;
            }

            _stepAccumulator += distance;
            if (_stepAccumulator >= _stepDistance)
            {
                _stepAccumulator -= _stepDistance;
                FootstepCount++;
                PlayRandom(_stepClips, _stepVolume, 0.9f, 1.08f);
            }
        }
    }
}
