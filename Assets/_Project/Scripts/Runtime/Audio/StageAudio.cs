using System;
using GoldTon.Player;
using GoldTon.World;
using UnityEngine;

namespace GoldTon.Audio
{
    /// <summary>Mountain ambience (forest loop + music) and event sounds: rock strikes, explosions, coins, UI, footsteps.</summary>
    public sealed class StageAudio : MonoBehaviour
    {
        // v2.28: inside a cave (WeatherView.IsSheltered) weather loops, birds and thunder are muffled and dimmed:
        // their volumes drop to 22 % and a low-pass filter rolls everything off above ~520 Hz (open air: 22 kHz).
        public const float ShelterVolumeFactor = 0.22f;
        public const float OpenCutoffHz = 22000f;
        public const float ShelterCutoffHz = 520f;
        public const float ShelterBlendSpeed = 3.2f;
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
        [SerializeField] private AudioClip _hailClip;
        [SerializeField] private AudioClip _birdsClip;
        [SerializeField] private AudioClip _windClip;
        [SerializeField] private AudioClip _blizzardClip;
        [SerializeField] private AudioClip[] _thunderClips = Array.Empty<AudioClip>();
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
        private AudioSource _hailSource;
        private AudioSource _birdsSource;
        private AudioSource _windSource;
        private AudioSource _blizzardSource;
        private static AudioClip _rainClipCache;
        private float _rainVolume;
        private float _hailVolume;
        private float _birdsVolume;
        private float _windVolume;
        private float _blizzardVolume;
        private int _lastLightningCount = -1;
        private int _thunderPlayedCount;
        private float _remoteCrushFxRemaining = -1f;
        private bool _localCrushLoopActive;
        private AudioSource _thunderSource;
        private float _shelterBlend;
        private float _lastThunderVolume;
        private float _weatherCutoffHz = OpenCutoffHz;

        /// <summary>The recorded CC0 rain loop wired by the scene builder (Kresiek, «AMB Rain Loop 2», 50 s); empty in raw tests.</summary>
        public AudioClip RainClip => _rainClip;
        public AudioClip HailClip => _hailClip;
        public AudioClip BirdsClip => _birdsClip;
        public AudioClip WindClip => _windClip;
        /// <summary>Procedural howling blizzard loop (v2.22) played only while it snows.</summary>
        public AudioClip BlizzardClip => _blizzardClip;
        public int ThunderClipCount => _thunderClips != null ? _thunderClips.Length : 0;
        public float RainLoopVolume => _rainVolume;
        public float HailLoopVolume => _hailVolume;
        public float BirdsLoopVolume => _birdsVolume;
        public float WindLoopVolume => _windVolume;
        public float BlizzardLoopVolume => _blizzardVolume;
        public int ThunderPlayedCount => _thunderPlayedCount;

        /// <summary>0 in the open air, 1 fully sheltered inside the mountain (smoothed, drives muffling).</summary>
        public float WeatherMuffle => _shelterBlend;

        /// <summary>Cutoff frequency of the weather low-pass filters (22 kHz outside, ~520 Hz deep in a cave).</summary>
        public float WeatherLowPassCutoffHz => _weatherCutoffHz;

        /// <summary>Volume multiplier of the last thunder one-shot (dimmed while inside a cave).</summary>
        public float LastThunderVolume => _lastThunderVolume;

        /// <summary>How many footstep sounds have been played (used by tests to verify silence while airborne).</summary>
        public int FootstepCount { get; private set; }

        /// <summary>Extra clips authored by the scene builder: crusher loop, truck rumble and the weather rain loop.</summary>
        public void ConfigureExtraClips(AudioClip[] crushClips, AudioClip[] truckClips, AudioClip rainClip = null)
        {
            _crushClips = crushClips ?? Array.Empty<AudioClip>();
            _truckClips = truckClips ?? Array.Empty<AudioClip>();
            if (rainClip != null)
            {
                _rainClip = rainClip;
            }
        }

        /// <summary>Weather ambience clips wired by the scene builder: rain, hail, birds, wind, blizzard loop and thunder one-shots.</summary>
        public void ConfigureWeatherClips(AudioClip rainClip, AudioClip hailClip, AudioClip birdsClip, AudioClip windClip, AudioClip[] thunderClips, AudioClip blizzardClip = null)
        {
            _rainClip = rainClip;
            _hailClip = hailClip;
            _birdsClip = birdsClip;
            _windClip = windClip;
            _blizzardClip = blizzardClip;
            _thunderClips = thunderClips ?? Array.Empty<AudioClip>();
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

        private static void SetLoopLowPass(AudioSource source, float cutoffHz)
        {
            if (source == null)
            {
                return;
            }

            AudioLowPassFilter filter = source.GetComponent<AudioLowPassFilter>();
            if (filter == null)
            {
                filter = source.gameObject.AddComponent<AudioLowPassFilter>();
            }

            filter.cutoffFrequency = cutoffHz;
            filter.lowpassResonanceQ = 1f;
            filter.enabled = cutoffHz < OpenCutoffHz - 10f;
        }

        private AudioSource EnsureThunderSource()
        {
            if (_thunderSource == null)
            {
                var go = new GameObject("ThunderSource");
                go.transform.SetParent(transform, false);
                _thunderSource = go.AddComponent<AudioSource>();
                _thunderSource.spatialBlend = 0f;
                _thunderSource.playOnAwake = false;
                _thunderSource.loop = false;
                _thunderSource.priority = 48;
                _thunderSource.volume = 1f;
                SetLoopLowPass(_thunderSource, _weatherCutoffHz);
            }

            return _thunderSource;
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
                _session.CrushFxStarted += OnRemoteCrushFxStarted;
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
                _session.CrushFxStarted -= OnRemoteCrushFxStarted;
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
            _localCrushLoopActive = true;
            _remoteCrushFxRemaining = -1f;
            EnsureCrushLoop();
            if (_crushLoopSource != null && _crushLoopSource.clip != null)
            {
                _crushLoopSource.pitch = 0.82f;
                _crushLoopSource.volume = 0.55f * Mathf.Clamp01(_sfxScale);
                _crushLoopSource.Play();
            }

            PlayRandom(_boomClips, 0.55f, 0.6f, 0.7f);
        }

        /// <summary>Co-op: a partner started crushing — play the grinder loop for the known duration, then stop it.</summary>
        private void OnRemoteCrushFxStarted(float seconds)
        {
            EnsureCrushLoop();
            if (_crushLoopSource != null && _crushLoopSource.clip != null)
            {
                _crushLoopSource.pitch = 0.82f;
                _crushLoopSource.volume = 0.55f * Mathf.Clamp01(_sfxScale);
                _crushLoopSource.Play();
            }

            _remoteCrushFxRemaining = Mathf.Max(0.2f, seconds);
            PlayRandom(_boomClips, 0.55f, 0.6f, 0.7f);
        }

        private void OnCrushCompleted(int pieces, long goldDg)
        {
            _localCrushLoopActive = false;
            _remoteCrushFxRemaining = -1f;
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
        /// Weather ambience (feedback 20.12.2026 + v2.22: «звук снега не нравится — должна быть вьюга» + v2.28: cave
        /// muffling): each weather has its own sound set — rain loop for Rain, the same rain plus thunder one-shots for
        /// Storm (played when WeatherView lightning strikes), hail pellets for Hail, a howling blizzard loop for Snow
        /// (no rain hiss, no plain wind bed), birds for Clear (quiet birds + soft wind for Cloudy). Inside a cave all
        /// weather loops and thunder are dimmed to 22 % and routed through a ~520 Hz low-pass filter; in the open air
        /// the filter is off (22 kHz). Volumes fade smoothly and follow the ambience/sfx volume scales.
        /// </summary>
        private void UpdateWeatherAudio(float dt)
        {
            float step = Mathf.Max(0.0001f, dt);
            WeatherView weather = _session != null ? _session.Weather : null;

            // Cave shelter: smooth 0..1 blend so entering/leaving a cave crossfades rather than clicking.
            bool sheltered = weather != null && weather.IsSheltered;
            _shelterBlend = Mathf.MoveTowards(_shelterBlend, sheltered ? 1f : 0f, step * ShelterBlendSpeed);
            float exposure = Mathf.Lerp(1f, ShelterVolumeFactor, _shelterBlend);
            _weatherCutoffHz = Mathf.Lerp(OpenCutoffHz, ShelterCutoffHz, _shelterBlend);

            float rainTarget = 0f;
            float hailTarget = 0f;
            float birdsTarget = 0f;
            float windTarget = 0f;
            float blizzardTarget = 0f;
            if (weather != null)
            {
                float scale = Mathf.Clamp01(Mathf.Max(_ambienceScale, _sfxScale * 0.8f));
                WeatherKind kind = weather.Weather;
                // Rain + thunderstorm: new natural rain loop (Kresiek, 50 s). Storm adds thunder on lightning flashes.
                rainTarget = weather.RainIntensity * 0.36f;
                // Hail: icy pellets loop, no rain bed.
                hailTarget = weather.HailIntensity * 0.26f;
                // Clear: birds chirping; Cloudy: a few birds + soft wind; other weather has no birds.
                // v2.29: birds sleep at night — no bird ambience after dusk or before dawn.
                birdsTarget = weather.IsNight ? 0f
                    : (kind == WeatherKind.Clear ? 0.58f : kind == WeatherKind.Cloudy ? 0.20f : 0f) * (1f - (0.30f * weather.Cloudiness));
                // Snow (v2.22): its own howling blizzard loop — never the rain clip, never the old plain wind bed.
                blizzardTarget = weather.SnowIntensity * 0.44f;
                // Cloudy / storm keep a quiet wind bed; clear has none.
                windTarget = (kind == WeatherKind.Cloudy ? 0.14f * weather.Cloudiness : 0f)
                    + (weather.StormIntensity * 0.10f);

                rainTarget *= scale * exposure;
                hailTarget *= scale * exposure;
                birdsTarget *= scale * exposure;
                windTarget *= scale * exposure;
                blizzardTarget *= scale * exposure;

                if (_lastLightningCount < 0)
                {
                    _lastLightningCount = weather.LightningCount;
                }
                else if (weather.LightningCount != _lastLightningCount)
                {
                    _lastLightningCount = weather.LightningCount;
                    if (_thunderClips != null && _thunderClips.Length > 0)
                    {
                        AudioClip thunder = _thunderClips[UnityEngine.Random.Range(0, _thunderClips.Length)];
                        if (thunder != null)
                        {
                            AudioSource thunderSource = EnsureThunderSource();
                            thunderSource.pitch = UnityEngine.Random.Range(0.92f, 1.04f);
                            _lastThunderVolume = 0.60f * _sfxScale * Mathf.Lerp(1f, 0.42f, _shelterBlend);
                            thunderSource.PlayOneShot(thunder, _lastThunderVolume);
                            _thunderPlayedCount++;
                        }
                    }
                }
            }

            // Rain loop (fallback to the 3-second procedural bed only when no rain clip is assigned at all).
            AudioClip rainClip = _rainClip;
            if (rainClip == null)
            {
                if (_rainClipCache == null)
                {
                    _rainClipCache = CreateRainClip();
                }

                rainClip = _rainClipCache;
            }

            _rainSource = EnsureWeatherLoop(_rainSource, "RainLoop", rainClip);
            UpdateWeatherLoop(_rainSource, ref _rainVolume, rainTarget, step, 0.70f);
            if (weather != null)
            {
                float stormPitch = 1f + (weather.HailIntensity * 0.10f) - (weather.SnowIntensity * 0.05f);
                _rainSource.pitch = Mathf.Lerp(_rainSource.pitch, stormPitch, 0.08f);
            }

            _hailSource = EnsureWeatherLoop(_hailSource, "HailLoop", _hailClip);
            UpdateWeatherLoop(_hailSource, ref _hailVolume, hailTarget, step, 0.80f);

            _birdsSource = EnsureWeatherLoop(_birdsSource, "BirdsLoop", _birdsClip);
            UpdateWeatherLoop(_birdsSource, ref _birdsVolume, birdsTarget, step, 0.45f);

            _windSource = EnsureWeatherLoop(_windSource, "WindLoop", _windClip);
            UpdateWeatherLoop(_windSource, ref _windVolume, windTarget, step, 0.55f);

            _blizzardSource = EnsureWeatherLoop(_blizzardSource, "BlizzardLoop", _blizzardClip);
            UpdateWeatherLoop(_blizzardSource, ref _blizzardVolume, blizzardTarget, step, 0.50f);

            // Apply the cave low-pass to every weather / ambience source (thunder uses its own dedicated source).
            SetLoopLowPass(_rainSource, _weatherCutoffHz);
            SetLoopLowPass(_hailSource, _weatherCutoffHz);
            SetLoopLowPass(_birdsSource, _weatherCutoffHz);
            SetLoopLowPass(_windSource, _weatherCutoffHz);
            SetLoopLowPass(_blizzardSource, _weatherCutoffHz);
            SetLoopLowPass(_ambienceSource, _weatherCutoffHz);
            SetLoopLowPass(_thunderSource, _weatherCutoffHz);
        }

        private AudioSource EnsureWeatherLoop(AudioSource source, string name, AudioClip clip)
        {
            if (clip == null)
            {
                return source;
            }

            if (source == null)
            {
                var loopObject = new GameObject(name);
                loopObject.transform.SetParent(transform, false);
                source = loopObject.AddComponent<AudioSource>();
                source.spatialBlend = 0f;
                source.loop = true;
                source.playOnAwake = false;
                source.priority = 64;
                source.volume = 0f;
            }

            if (source.clip != clip)
            {
                source.clip = clip;
            }

            return source;
        }

        private static void UpdateWeatherLoop(AudioSource source, ref float volume, float target, float dt, float fadeSpeed)
        {
            volume = Mathf.MoveTowards(volume, target, dt * fadeSpeed);
            if (source == null)
            {
                return;
            }

            if (volume <= 0.002f)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }

                return;
            }

            if (!source.isPlaying)
            {
                source.Play();
            }

            source.volume = volume;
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
            if (_remoteCrushFxRemaining >= 0f)
            {
                _remoteCrushFxRemaining -= Time.unscaledDeltaTime;
                if (_remoteCrushFxRemaining <= 0f)
                {
                    _remoteCrushFxRemaining = -1f;
                    if (!_localCrushLoopActive && _crushLoopSource != null)
                    {
                        _crushLoopSource.Stop();
                    }
                }
            }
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
