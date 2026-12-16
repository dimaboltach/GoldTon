using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// The village at the foot of the mountain is a FILM SET only (feedback 16.12.2026: the village must not exist in
    /// gameplay). The stage is hidden while the player digs; a dedicated cinematic camera shows it twice:
    ///   • intro film — dry well, sad villagers (before the player takes control);
    ///   • finale film — water rises in the well, villagers jump with joy, God glows above the roofs.
    /// </summary>
    public sealed class VillageView : MonoBehaviour
    {
        public enum CinematicMode
        {
            None = 0,
            Intro = 1,
            Finale = 2
        }

        [SerializeField] private Transform _stage;
        [SerializeField] private Camera _cinematicCamera;
        [SerializeField] private Transform _water;
        [SerializeField] private Transform _god;
        [SerializeField] private Transform[] _villagers = new Transform[0];
        [SerializeField] private float _waterRiseSeconds = 2.6f;
        [SerializeField] private float _godHoverAmplitude = 0.45f;
        [SerializeField] private float _godHoverSpeed = 1.1f;

        private Vector3 _waterFullPosition;
        private Vector3 _waterFullScale = new Vector3(2.05f, 0.02f, 2.05f);
        private Vector3 _godBasePosition;
        private Vector3[] _villagerBasePositions = new Vector3[0];
        private float[] _villagerPhases = new float[0];
        private float _waterLevel;
        private float _waterTarget;
        private float _godHideAt = -1f;
        private float _godShowTime;
        private bool _wired;
        private CinematicMode _mode = CinematicMode.None;
        private float _cineTime;
        private float _previewRemaining;
        private Camera _gameplayCamera;
        private bool _isPreview;

        /// <summary>True once the well is full (the water arrived with the finale).</summary>
        public bool HasWater => _waterLevel >= 0.995f;

        public bool IsWaterAnimating => Mathf.Abs(_waterLevel - _waterTarget) > 0.001f;

        public float WaterLevel => _waterLevel;

        public bool IsGodVisible => _god != null && _god.gameObject.activeSelf;

        public bool IsStageVisible => _stage != null && _stage.gameObject.activeSelf;

        public bool IsCinematicActive => _mode != CinematicMode.None;

        public bool IsPreviewActive => _isPreview && _mode != CinematicMode.None;

        public CinematicMode CurrentMode => _mode;

        public int VillagerCount => _villagers != null ? _villagers.Length : 0;

        public Vector3 GodWorldPosition => _god != null ? _god.position + new Vector3(0f, 8f, 0f) : transform.position + new Vector3(0f, 20f, -6f);

        public void Configure(Transform stage, Transform water, Transform god, Transform[] villagers, Camera cinematicCamera)
        {
            _stage = stage;
            _cinematicCamera = cinematicCamera;
            _water = water;
            _god = god;
            _villagers = villagers ?? new Transform[0];
        }

        private void EnsureWired()
        {
            if (_wired || _stage == null)
            {
                return;
            }

            _wired = true;
            if (_water != null)
            {
                _waterFullPosition = _water.localPosition;
                _waterFullScale = _water.localScale;
            }

            if (_god != null)
            {
                _godBasePosition = _god.localPosition;
                _god.gameObject.SetActive(false);
            }

            _villagerBasePositions = new Vector3[_villagers.Length];
            _villagerPhases = new float[_villagers.Length];
            for (int i = 0; i < _villagers.Length; i++)
            {
                if (_villagers[i] != null)
                {
                    _villagerBasePositions[i] = _villagers[i].localPosition;
                }

                _villagerPhases[i] = i * 1.7f;
            }
        }

        private void Awake()
        {
            // The film set is hidden for the whole gameplay session; it is shown only by the cinematic camera.
            if (_stage != null)
            {
                EnsureWired();
                _stage.gameObject.SetActive(false);
            }

            if (_cinematicCamera != null)
            {
                _cinematicCamera.enabled = false;
            }
        }

        private void Start()
        {
            if (_water != null)
            {
                _water.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ Cinematic camera

        public void BeginIntroShot(Camera gameplayCamera)
        {
            EnsureWired();
            _gameplayCamera = gameplayCamera;
            _isPreview = false;
            _previewRemaining = 0f;
            _waterTarget = 0f;
            _waterLevel = 0f;
            ApplyWater();
            ShowGod(false);
            EnterMode(CinematicMode.Intro, 6.5f);
        }

        public void BeginFinaleShot(Camera gameplayCamera)
        {
            EnsureWired();
            _gameplayCamera = gameplayCamera;
            _isPreview = false;
            _previewRemaining = 0f;
            ShowGod(true);
            PlayWaterArrival();
            EnterMode(CinematicMode.Finale, 5.4f);
        }

        /// <summary>QA preview: shows the happy finale village from the cinematic camera for a few seconds.</summary>
        public void PreviewFinaleShot(float seconds, Camera gameplayCamera)
        {
            EnsureWired();
            _gameplayCamera = gameplayCamera;
            ShowGod(true);
            SetWaterInstant();
            EnterMode(CinematicMode.Finale, 5.4f);
            _isPreview = true;
            _previewRemaining = Mathf.Max(0.5f, seconds);
        }

        private void EnterMode(CinematicMode mode, float duration)
        {
            _mode = mode;
            _cineTime = 0f;
            if (_stage != null)
            {
                _stage.gameObject.SetActive(true);
            }

            if (_gameplayCamera != null)
            {
                _gameplayCamera.enabled = false;
            }

            if (_cinematicCamera != null)
            {
                _cinematicCamera.enabled = true;
            }

            UpdateCinematicCamera();
        }

        /// <summary>Stops the cinematic camera, hides the film set and returns control to the player's camera.</summary>
        public void EndCinematic()
        {
            _mode = CinematicMode.None;
            _isPreview = false;
            _previewRemaining = 0f;
            if (_cinematicCamera != null)
            {
                _cinematicCamera.enabled = false;
            }

            if (_gameplayCamera != null)
            {
                _gameplayCamera.enabled = true;
            }

            ShowGod(false);
            if (_stage != null)
            {
                _stage.gameObject.SetActive(false);
            }
        }

        private void UpdateCinematicCamera()
        {
            if (_cinematicCamera == null || _mode == CinematicMode.None)
            {
                return;
            }

            float duration = _mode == CinematicMode.Intro ? 6.5f : 5.4f;
            float t = Mathf.Clamp01(_cineTime / duration);
            float s = t * t * (3f - 2f * t);
            Vector3 from;
            Vector3 to;
            Vector3 lookFrom;
            Vector3 lookTo;
            float fov;
            if (_mode == CinematicMode.Intro)
            {
                // Dry, sad village: straight down the entrance path between the two front huts, the dry well in the
                // middle, sad villagers around it; a slow push-in.
                from = new Vector3(0.35f, 2.8f, 14.5f);
                to = new Vector3(0.1f, 2.5f, 12.4f);
                lookFrom = new Vector3(0f, 1.9f, -0.5f);
                lookTo = new Vector3(0f, 2.1f, -0.9f);
                fov = 46f;
            }
            else
            {
                // Happy finale: water in the well, jumping villagers and God glowing above the roofs.
                from = new Vector3(0.5f, 4.2f, 17.0f);
                to = new Vector3(0.3f, 3.8f, 15.0f);
                lookFrom = new Vector3(0f, 6.0f, -3.8f);
                lookTo = new Vector3(0f, 6.8f, -3.2f);
                fov = 66f;
            }

            Vector3 worldPosition = transform.TransformPoint(Vector3.Lerp(from, to, s));
            Vector3 worldLook = transform.TransformPoint(Vector3.Lerp(lookFrom, lookTo, s));
            _cinematicCamera.transform.position = worldPosition;
            _cinematicCamera.transform.rotation = Quaternion.LookRotation(worldLook - worldPosition, Vector3.up);
            _cinematicCamera.fieldOfView = fov;
        }

        // ------------------------------------------------------------------ Water / God / villagers

        /// <summary>Starts the finale water animation: the well fills up over a couple of seconds.</summary>
        public void PlayWaterArrival()
        {
            _waterTarget = 1f;
        }

        /// <summary>Instant full well after a finished game or for QA screenshots.</summary>
        public void SetWaterInstant()
        {
            _waterTarget = 1f;
            _waterLevel = 1f;
            ApplyWater();
        }

        public void OnMountainRestored()
        {
            // The film set stays hidden in gameplay; the God screen itself already announced the restore.
        }

        public void ShowGodFor(float seconds)
        {
            EnsureWired();
            ShowGod(true);
            _godHideAt = Time.time + Mathf.Max(0.1f, seconds);
        }

        public void ShowGod(bool visible)
        {
            if (_god == null)
            {
                return;
            }

            _god.gameObject.SetActive(visible);
            _godHideAt = -1f;
            if (visible)
            {
                _godShowTime = 0f;
                _god.localPosition = _godBasePosition;
            }
        }

        private void ApplyWater()
        {
            if (_water == null)
            {
                return;
            }

            bool visible = _waterLevel > 0.02f;
            _water.gameObject.SetActive(visible);
            if (visible)
            {
                // The water disc starts at the bottom of the well and rises to its rim.
                float depth = 1.0f;
                _water.localPosition = _waterFullPosition + new Vector3(0f, -(1f - _waterLevel) * depth, 0f);
                _water.localScale = new Vector3(_waterFullScale.x, _waterFullScale.y, _waterFullScale.z * Mathf.Lerp(0.55f, 1f, _waterLevel));
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_isPreview && _previewRemaining > 0f)
            {
                _previewRemaining -= dt;
                if (_previewRemaining <= 0f)
                {
                    EndCinematic();
                    return;
                }
            }

            if (_mode != CinematicMode.None)
            {
                _cineTime += dt;
                UpdateCinematicCamera();
            }

            if (_stage != null && !_stage.gameObject.activeSelf)
            {
                return;
            }

            if (Mathf.Abs(_waterLevel - _waterTarget) > 0.0005f)
            {
                _waterLevel = Mathf.MoveTowards(_waterLevel, _waterTarget, dt / Mathf.Max(0.2f, _waterRiseSeconds));
                ApplyWater();
            }

            // Villagers: sad slow sway while the well is dry, joyful hopping once the water arrives.
            float time = Time.time;
            bool happy = _waterTarget > 0.5f;
            for (int i = 0; i < _villagers.Length; i++)
            {
                Transform villager = _villagers[i];
                if (villager == null)
                {
                    continue;
                }

                float hop = happy ? Mathf.Abs(Mathf.Sin((time * 4.2f) + _villagerPhases[i])) * 0.16f : 0f;
                float sway = Mathf.Sin((time * (happy ? 2.2f : 0.9f)) + _villagerPhases[i]) * (happy ? 0.07f : 0.03f);
                Vector3 basePos = _villagerBasePositions[i];
                villager.localPosition = new Vector3(basePos.x, basePos.y + hop, basePos.z);
                villager.localRotation = Quaternion.Euler(0f, sway * 90f, 0f);
            }

            if (_god != null && _god.gameObject.activeSelf)
            {
                _godShowTime += dt;
                float bob = Mathf.Sin(time * _godHoverSpeed) * _godHoverAmplitude;
                _god.localPosition = _godBasePosition + new Vector3(0f, bob, 0f);
                _god.localRotation = Quaternion.Euler(0f, time * 6f, 0f);
                if (_godHideAt > 0f && Time.time >= _godHideAt)
                {
                    ShowGod(false);
                }
            }
        }
    }
}
