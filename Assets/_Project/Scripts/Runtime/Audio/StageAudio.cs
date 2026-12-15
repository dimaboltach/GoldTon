using System;
using GoldTon.Player;
using UnityEngine;

namespace GoldTon.Audio
{
    /// <summary>
    /// Stage 2 pilot audio: river and forest ambience, warm music loop and a few event sounds
    /// (footsteps, digging, coins, UI clicks, sluice thunk). Reacts to GameSession facts only.
    /// </summary>
    public sealed class StageAudio : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private FirstPersonWalker _walker;
        [SerializeField] private AudioSource _riverSource;
        [SerializeField] private AudioSource _forestSource;
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private AudioSource _sfxSource;
        [SerializeField] private AudioClip[] _digClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _coinClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _stepClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _uiClips = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _sluiceClips = Array.Empty<AudioClip>();
        [SerializeField] private float _stepDistance = 1.55f;
        [SerializeField] private float _stepVolume = 0.32f;

        private Vector3 _lastStepPosition;
        private float _stepAccumulator;
        private bool _hasStepOrigin;
        private bool _started;
        private bool _isSubscribed;

        public void Configure(
            GameSession session,
            FirstPersonWalker walker,
            AudioSource riverSource,
            AudioSource forestSource,
            AudioSource musicSource,
            AudioSource sfxSource,
            AudioClip[] digClips,
            AudioClip[] coinClips,
            AudioClip[] stepClips,
            AudioClip[] uiClips,
            AudioClip[] sluiceClips)
        {
            _session = session;
            _walker = walker;
            _riverSource = riverSource;
            _forestSource = forestSource;
            _musicSource = musicSource;
            _sfxSource = sfxSource;
            _digClips = digClips ?? Array.Empty<AudioClip>();
            _coinClips = coinClips ?? Array.Empty<AudioClip>();
            _stepClips = stepClips ?? Array.Empty<AudioClip>();
            _uiClips = uiClips ?? Array.Empty<AudioClip>();
            _sluiceClips = sluiceClips ?? Array.Empty<AudioClip>();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Start()
        {
            EnsureLooping(_riverSource);
            EnsureLooping(_forestSource);
            EnsureLooping(_musicSource);
            _started = true;
        }

        private void Subscribe()
        {
            if (_session == null || _isSubscribed)
            {
                return;
            }

            _session.CellChanged += OnCellChanged;
            _session.GoldCredited += OnGoldCredited;
            _session.ToolChanged += OnToolChanged;
            _session.SluiceChanged += OnSluiceChanged;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (_session == null || !_isSubscribed)
            {
                return;
            }

            _session.CellChanged -= OnCellChanged;
            _session.GoldCredited -= OnGoldCredited;
            _session.ToolChanged -= OnToolChanged;
            _session.SluiceChanged -= OnSluiceChanged;
            _isSubscribed = false;
        }

        private static void EnsureLooping(AudioSource source)
        {
            if (source != null && source.clip != null && !source.isPlaying)
            {
                source.loop = true;
                source.Play();
            }
        }

        private void OnCellChanged(int depositIndex, int cellIndex)
        {
            PlayRandom(_digClips, 0.62f, 0.94f, 1.08f);
        }

        private void OnGoldCredited(long goldDg)
        {
            PlayRandom(_coinClips, 0.55f, 0.96f, 1.06f);
        }

        private void OnToolChanged(ToolId tool)
        {
            if (_started)
            {
                PlayRandom(_uiClips, 0.22f, 0.98f, 1.04f);
            }
        }

        private void OnSluiceChanged()
        {
            PlayRandom(_sluiceClips, 0.45f, 0.92f, 1.05f);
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
            _sfxSource.PlayOneShot(clip, volume);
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
                // Teleport (tests, scene reset): do not count it as walking.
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
