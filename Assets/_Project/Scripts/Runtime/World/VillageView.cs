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

        private const float IntroDurationSeconds = 8.5f;
        private const float FinaleDurationSeconds = 9.5f;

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
            EnterMode(CinematicMode.Intro, IntroDurationSeconds);
        }

        public void BeginFinaleShot(Camera gameplayCamera)
        {
            EnsureWired();
            _gameplayCamera = gameplayCamera;
            _isPreview = false;
            _previewRemaining = 0f;
            ShowGod(true);
            PlayWaterArrival();
            EnterMode(CinematicMode.Finale, FinaleDurationSeconds);
        }

        /// <summary>QA preview: shows the finale village fly-through from the cinematic camera for a few seconds.</summary>
        public void PreviewFinaleShot(float seconds, Camera gameplayCamera)
        {
            EnsureWired();
            _gameplayCamera = gameplayCamera;
            SetWaterInstant();
            ShowGod(true);
            EnterMode(CinematicMode.Finale, FinaleDurationSeconds);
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

        private static float Smooth01(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        /// <summary>
        /// Multi-shot live camera fly-through (feedback 17.12.2026: no MP4 files — a lightweight in-engine film):
        /// intro = wide push-in down the path, eye-level dry well with the waiting villagers, close-up of a face;
        /// finale = wide shot while the well fills, medium shot of the joyful villagers, hero shot with God above roofs.
        /// Cuts happen at fixed times, each shot has its own smooth dolly move, FOV and framing.
        /// </summary>
        private void UpdateCinematicCamera()
        {
            if (_cinematicCamera == null || _mode == CinematicMode.None)
            {
                return;
            }

            Vector3 from;
            Vector3 to;
            Vector3 lookFrom;
            Vector3 lookTo;
            float fov;
            float u;
            if (_mode == CinematicMode.Intro)
            {
                if (_cineTime < 3.0f)
                {
                    // Shot 1: wide establishing shot of the dry village.
                    u = Smooth01(_cineTime / 3.0f);
                    from = new Vector3(1.0f, 3.0f, 15.8f);
                    to = new Vector3(0.4f, 2.7f, 12.4f);
                    lookFrom = new Vector3(0f, 1.7f, -0.8f);
                    lookTo = new Vector3(0f, 2.0f, -1.2f);
                    fov = 44f;
                }
                else if (_cineTime < 5.5f)
                {
                    // Shot 2: eye-level close shot of the dry well and the waiting villagers.
                    u = Smooth01((_cineTime - 3.0f) / 2.5f);
                    from = new Vector3(0.9f, 1.78f, 8.6f);
                    to = new Vector3(0.5f, 1.70f, 7.0f);
                    lookFrom = new Vector3(0.35f, 1.50f, 1.4f);
                    lookTo = new Vector3(0.15f, 1.45f, 0.9f);
                    fov = 38f;
                }
                else
                {
                    // Shot 3: close-up of a villager's face (eyes, brows, nose, mouth).
                    u = Smooth01((_cineTime - 5.5f) / 3.0f);
                    Vector3 villager = new Vector3(2.5f, 0f, -2.4f);
                    Vector3 dir = new Vector3(-2.5f, 0f, 2.4f).normalized;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 eye = villager + (dir * 0.24f) + new Vector3(0f, 1.67f, 0f);
                    from = eye + (dir * 1.28f) + (side * 0.10f);
                    to = eye + (dir * 1.02f) + (side * 0.05f);
                    lookFrom = eye + new Vector3(0f, 0.04f, 0f);
                    lookTo = lookFrom;
                    fov = 30f;
                }
            }
            else
            {
                if (_cineTime < 3.0f)
                {
                    // Shot 1: wide shot of the village while the well fills.
                    u = Smooth01(_cineTime / 3.0f);
                    from = new Vector3(0.8f, 4.4f, 18.0f);
                    to = new Vector3(0.4f, 4.0f, 15.6f);
                    lookFrom = new Vector3(0f, 5.6f, -3.0f);
                    lookTo = new Vector3(0f, 5.8f, -3.0f);
                    fov = 62f;
                }
                else if (_cineTime < 6.0f)
                {
                    // Shot 2: medium shot of the full well and the joyful, hopping villagers.
                    u = Smooth01((_cineTime - 3.0f) / 3.0f);
                    from = new Vector3(0.9f, 2.15f, 9.8f);
                    to = new Vector3(0.5f, 2.0f, 8.0f);
                    lookFrom = new Vector3(0.2f, 1.50f, 0.3f);
                    lookTo = new Vector3(0.1f, 1.45f, 0.1f);
                    fov = 42f;
                }
                else
                {
                    // Shot 3: hero shot of the restored village with water and God above the roofs.
                    u = Smooth01((_cineTime - 6.0f) / 4.0f);
                    from = new Vector3(0.5f, 4.2f, 17.0f);
                    to = new Vector3(0.3f, 3.8f, 15.0f);
                    lookFrom = new Vector3(0f, 6.6f, -3.4f);
                    lookTo = new Vector3(0f, 6.9f, -3.3f);
                    fov = 66f;
                }
            }

            Vector3 worldPosition = transform.TransformPoint(Vector3.Lerp(from, to, u));
            Vector3 worldLook = transform.TransformPoint(Vector3.Lerp(lookFrom, lookTo, u));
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
            bool happy = _waterTarget > 0.5f && _waterLevel > 0.35f;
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
