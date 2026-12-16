using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// The village at the foot of the mountain (story layer, v2.6): dry huts, a dry well in the middle and the
    /// villagers. In the finale the well fills with water while the three trucks leave; God (a giant glowing low-poly
    /// figure above the mountain) appears for the mid-game restore and for the epilogue. Pure presentation.
    /// </summary>
    public sealed class VillageView : MonoBehaviour
    {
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

        /// <summary>True once the well is full (the water arrived with the finale).</summary>
        public bool HasWater => _waterLevel >= 0.995f;

        public bool IsWaterAnimating => Mathf.Abs(_waterLevel - _waterTarget) > 0.001f;

        public float WaterLevel => _waterLevel;

        public bool IsGodVisible => _god != null && _god.gameObject.activeSelf;

        /// <summary>World point the finale cutscene camera pans to (God's chest above the village).</summary>
        public Vector3 GodWorldPosition => _god != null ? _god.position + new Vector3(0f, 8f, 0f) : new Vector3(17f, 20f, -30f);

        public int VillagerCount => _villagers != null ? _villagers.Length : 0;

        public void Configure(Transform water, Transform god, Transform[] villagers)
        {
            _water = water;
            _god = god;
            _villagers = villagers ?? new Transform[0];
        }

        private void Awake()
        {
            EnsureWired();
        }

        private void EnsureWired()
        {
            if (_wired)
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

        private void Start()
        {
            ApplyWater();
        }

        /// <summary>Starts the finale water animation: the well fills up over a couple of seconds.</summary>
        public void PlayWaterArrival()
        {
            _waterTarget = 1f;
        }

        /// <summary>Instant full well after loading a finished game or for QA screenshots.</summary>
        public void SetWaterInstant()
        {
            EnsureWired();
            _waterTarget = 1f;
            _waterLevel = 1f;
            ApplyWater();
        }

        /// <summary>The mid-game God restore: the figure lights up above the mountain for a few seconds.</summary>
        public void OnMountainRestored()
        {
            ShowGodFor(6f);
        }

        public void ShowGodFor(float seconds)
        {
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
                // Keep the authored disc size (2.05 m diameter, 4 cm thick) and only shrink it horizontally while rising.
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

            if (Mathf.Abs(_waterLevel - _waterTarget) > 0.0005f)
            {
                _waterLevel = Mathf.MoveTowards(_waterLevel, _waterTarget, dt / Mathf.Max(0.2f, _waterRiseSeconds));
                ApplyWater();
            }

            // Villagers gently sway while they wait and cheer when the water arrives.
            float time = Time.time;
            for (int i = 0; i < _villagers.Length; i++)
            {
                Transform villager = _villagers[i];
                if (villager == null)
                {
                    continue;
                }

                float hop = _waterTarget > 0.5f ? Mathf.Abs(Mathf.Sin((time * 4f) + _villagerPhases[i])) * 0.14f : 0f;
                float sway = Mathf.Sin((time * 1.3f) + _villagerPhases[i]) * 0.04f;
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
