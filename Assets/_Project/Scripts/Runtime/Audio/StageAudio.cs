using System;
using GoldTon.Player;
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
        [SerializeField] private AudioClip[] _voiceClips = Array.Empty<AudioClip>();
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
        private AudioSource _voiceSource;

        /// <summary>Number of voiced story lines (intro cards + God's lines) available to menu screens.</summary>
        public int VoiceClipCount => _voiceClips != null ? _voiceClips.Length : 0;

        /// <summary>Extra clips authored by the scene builder: crusher loop, truck rumble and voiced story lines.</summary>
        public void ConfigureExtraClips(AudioClip[] crushClips, AudioClip[] truckClips, AudioClip[] voiceClips)
        {
            _crushClips = crushClips ?? Array.Empty<AudioClip>();
            _truckClips = truckClips ?? Array.Empty<AudioClip>();
            _voiceClips = voiceClips ?? Array.Empty<AudioClip>();
        }

        /// <summary>Plays a voiced story line on a dedicated 2D source (stops any previous line).</summary>
        public void PlayVoice(int index)
        {
            if (_voiceClips == null || index < 0 || index >= _voiceClips.Length)
            {
                return;
            }

            AudioClip clip = _voiceClips[index];
            if (clip == null)
            {
                return;
            }

            if (_voiceSource == null)
            {
                var voiceObject = new GameObject("Voice");
                voiceObject.transform.SetParent(transform, false);
                _voiceSource = voiceObject.AddComponent<AudioSource>();
                _voiceSource.spatialBlend = 0f;
                _voiceSource.playOnAwake = false;
                _voiceSource.loop = false;
                _voiceSource.priority = 16;
            }

            _voiceSource.Stop();
            _voiceSource.clip = clip;
            _voiceSource.volume = 0.9f * Mathf.Clamp01(_sfxScale);
            _voiceSource.Play();
        }

        public void StopVoice()
        {
            if (_voiceSource != null)
            {
                _voiceSource.Stop();
            }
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

        private void Update()
        {
            if (_walker == null || !_walker.IsCursorLocked)
            {
                _hasStepOrigin = false;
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
                PlayRandom(_stepClips, _stepVolume, 0.9f, 1.08f);
            }
        }
    }
}
