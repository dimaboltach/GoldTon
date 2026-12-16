using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Processing yard at the foot of the mountain: an ore crusher with a spinning toothed drum (shakes hard, puffs
    /// dust, shows a big glowing progress bar and plays grinder sounds while crushing a backpack load) and low-poly
    /// trucks that haul every crushed batch away. In the finale three loaded trucks leave together in a convoy.
    /// Pure presentation: timers and gold live in GameSession.
    /// </summary>
    public sealed class YardView : MonoBehaviour
    {
        private enum TruckState
        {
            Parked = 0,
            Leaving = 1,
            Away = 2,
            Arriving = 3
        }

        private const int TruckCount = 3;

        [SerializeField] private Transform _crusherHead;
        [SerializeField] private Transform _drum;
        [SerializeField] private Transform _truck;
        [SerializeField] private Transform _cargo;
        [SerializeField] private Transform _truckColliderRoot;
        [SerializeField] private Transform[] _convoyTrucks = new Transform[0];
        [SerializeField] private Transform[] _convoyCargos = new Transform[0];
        [SerializeField] private Transform _progressBack;
        [SerializeField] private Transform _progressFill;
        [SerializeField] private ParticleSystem _crusherDust;
        [SerializeField] private ParticleSystem _crusherSparks;
        [SerializeField] private Vector3 _truckParkedPosition;
        [SerializeField] private Vector3 _truckExitPosition;
        [SerializeField] private float _truckTravelSeconds = 3.2f;
        [SerializeField] private float _truckAwaySeconds = 1.2f;
        [SerializeField] private float _drumDegreesPerSecond = 900f;
        [SerializeField] private float _progressWidth = 1.9f;

        private Vector3 _headBasePosition;
        private Vector3 _cargoBaseScale;
        private float _crushRemaining;
        private float _crushTotal;
        private float _lastReportedProgress;
        private TruckState _truckState = TruckState.Parked;
        private float _truckTimer;
        private float _truckYaw;
        private bool _convoyActive;
        private float _convoyTimer;
        private Collider[] _truckColliders = new Collider[0];

        public bool IsCrushing => _crushRemaining > 0f;

        public float CrushProgress => _crushTotal > 0f ? Mathf.Clamp01(1f - (_crushRemaining / _crushTotal)) : 0f;

        public bool IsTruckParked => _truckState == TruckState.Parked;

        public bool IsConvoyActive => _convoyActive;

        public bool IsProgressBarVisible => _progressBack != null && _progressBack.gameObject.activeSelf;

        public float ProgressBarFill
        {
            get
            {
                if (_progressFill == null)
                {
                    return 0f;
                }

                // The fill is anchored at its left edge: its X scale equals the visible fraction of the bar.
                return Mathf.Clamp01(_progressFill.localScale.x);
            }
        }

        public void Configure(
            Transform crusherHead,
            Transform drum,
            Transform truck,
            Transform cargo,
            Vector3 truckParkedPosition,
            Vector3 truckExitPosition,
            Transform[] convoyTrucks,
            Transform[] convoyCargos,
            Transform progressBack,
            Transform progressFill,
            ParticleSystem crusherDust,
            ParticleSystem crusherSparks,
            Transform truckColliderRoot)
        {
            _crusherHead = crusherHead;
            _drum = drum;
            _truck = truck;
            _cargo = cargo;
            _truckParkedPosition = truckParkedPosition;
            _truckExitPosition = truckExitPosition;
            _convoyTrucks = convoyTrucks ?? new Transform[0];
            _convoyCargos = convoyCargos ?? new Transform[0];
            _progressBack = progressBack;
            _progressFill = progressFill;
            _crusherDust = crusherDust;
            _crusherSparks = crusherSparks;
            _truckColliderRoot = truckColliderRoot;
        }

        private void Awake()
        {
            if (_crusherHead != null)
            {
                _headBasePosition = _crusherHead.localPosition;
            }

            if (_cargo != null)
            {
                _cargoBaseScale = _cargo.localScale;
            }

            if (_truck != null)
            {
                _truckYaw = _truck.transform.eulerAngles.y;
            }
        }

        private void Start()
        {
            if (_truck != null)
            {
                _truck.position = _truckParkedPosition;
            }

            _truckColliders = _truckColliderRoot != null ? _truckColliderRoot.GetComponentsInChildren<Collider>(true) : new Collider[0];
            SetCargoVisible(_cargo, _cargoBaseScale, 0f);
            for (int i = 0; i < _convoyTrucks.Length; i++)
            {
                if (_convoyTrucks[i] != null)
                {
                    _convoyTrucks[i].gameObject.SetActive(false);
                }
            }

            SetProgressVisible(false);
        }

        /// <summary>Starts the crushing animation for the given duration; the crusher shakes, its drum spins and dust flies.</summary>
        public void PlayCrush(float seconds)
        {
            _crushTotal = Mathf.Max(0.2f, seconds);
            _crushRemaining = _crushTotal;
            _lastReportedProgress = -1f;
            SetProgressVisible(true);
            ApplyProgress(0f);
            if (_crusherDust != null)
            {
                _crusherDust.Play();
            }

            if (_crusherSparks != null)
            {
                _crusherSparks.Play();
            }
        }

        /// <summary>Sends the single truck away with a full load of gold and brings it back empty.</summary>
        public void DispatchTruck(float loadFraction = 1f)
        {
            if (_convoyActive)
            {
                return;
            }

            SetCargoVisible(_cargo, _cargoBaseScale, loadFraction);
            _truckState = TruckState.Leaving;
            _truckTimer = 0f;
            SetTruckColliders(true);
        }

        /// <summary>
        /// Finale: three loaded trucks line up on the road and leave one after another. The village water starts
        /// rising at the same time (VillageView.PlayWaterArrival).
        /// </summary>
        public void PlayFinaleConvoy()
        {
            _convoyActive = true;
            _convoyTimer = 0f;
            _truckState = TruckState.Parked;
            if (_truck != null)
            {
                _truck.position = _truckParkedPosition;
                _truck.rotation = Quaternion.Euler(0f, _truckYaw, 0f);
                _truck.gameObject.SetActive(true);
            }

            SetCargoVisible(_cargo, _cargoBaseScale, 1f);
            for (int i = 0; i < _convoyTrucks.Length; i++)
            {
                Transform convoy = _convoyTrucks[i];
                if (convoy == null)
                {
                    continue;
                }

                float lane = (i % 2 == 0) ? -3.1f : 3.1f;
                float z = _truckParkedPosition.z - 5.2f - ((i / 2) * 5.0f);
                convoy.position = new Vector3(_truckParkedPosition.x + lane, 0f, z);
                convoy.rotation = Quaternion.Euler(0f, _truckYaw, 0f);
                convoy.gameObject.SetActive(true);
                Transform cargo = i < _convoyCargos.Length ? _convoyCargos[i] : null;
                SetCargoVisible(cargo, _cargoBaseScale, 1f);
            }

            SetTruckColliders(true);
        }

        /// <summary>Puts the yard back to normal after the epilogue («Играть ещё»): trucks parked empty, convoy hidden.</summary>
        public void ResetConvoy()
        {
            _convoyActive = false;
            _convoyTimer = 0f;
            _truckState = TruckState.Parked;
            if (_truck != null)
            {
                _truck.gameObject.SetActive(true);
                _truck.position = _truckParkedPosition;
                _truck.rotation = Quaternion.Euler(0f, _truckYaw, 0f);
            }

            SetCargoVisible(_cargo, _cargoBaseScale, 0f);
            for (int i = 0; i < _convoyTrucks.Length; i++)
            {
                if (_convoyTrucks[i] != null)
                {
                    _convoyTrucks[i].gameObject.SetActive(false);
                }
            }

            SetTruckColliders(true);
        }

        private void SetTruckColliders(bool enabled)
        {
            if (_truckColliders == null)
            {
                return;
            }

            for (int i = 0; i < _truckColliders.Length; i++)
            {
                if (_truckColliders[i] != null)
                {
                    _truckColliders[i].enabled = enabled;
                }
            }
        }

        private static void SetCargoVisible(Transform cargo, Vector3 baseScale, float fraction)
        {
            if (cargo == null)
            {
                return;
            }

            bool show = fraction > 0.02f;
            cargo.gameObject.SetActive(show);
            if (show)
            {
                cargo.localScale = new Vector3(baseScale.x, baseScale.y * Mathf.Lerp(0.35f, 1f, fraction), baseScale.z);
            }
        }

        private void SetProgressVisible(bool visible)
        {
            if (_progressBack != null)
            {
                _progressBack.gameObject.SetActive(visible);
            }

            if (_progressFill != null)
            {
                _progressFill.gameObject.SetActive(visible);
            }
        }

        private void ApplyProgress(float progress)
        {
            if (_progressFill == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(progress);
            float width = Mathf.Max(0.05f, _progressWidth);
            _progressFill.localScale = new Vector3(Mathf.Max(0.001f, clamped) * width, _progressFill.localScale.y, _progressFill.localScale.z);
            Vector3 local = _progressFill.localPosition;
            local.x = (-width * 0.5f) + (width * clamped * 0.5f);
            _progressFill.localPosition = local;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateCrush(dt);
            if (_convoyActive)
            {
                UpdateConvoy(dt);
            }
            else
            {
                UpdateTruck(dt);
            }
        }

        private void UpdateCrush(float dt)
        {
            if (_crushRemaining > 0f)
            {
                _crushRemaining = Mathf.Max(0f, _crushRemaining - dt);
            }

            bool active = _crushRemaining > 0f;
            if (_drum != null && active)
            {
                _drum.Rotate(0f, _drumDegreesPerSecond * dt, 0f, Space.Self);
            }

            if (active)
            {
                float progress = CrushProgress;
                if (Mathf.Abs(progress - _lastReportedProgress) > 0.002f)
                {
                    _lastReportedProgress = progress;
                    ApplyProgress(progress);
                }
            }
            else if (_progressBack != null && _progressBack.gameObject.activeSelf)
            {
                SetProgressVisible(false);
                if (_crusherDust != null)
                {
                    _crusherDust.Stop();
                }

                if (_crusherSparks != null)
                {
                    _crusherSparks.Stop();
                }
            }

            if (_crusherHead != null)
            {
                if (active)
                {
                    // Noticeable shake (was a barely visible 1.8 cm): the whole house rattles while the drum grinds.
                    float shakeX = Mathf.Sin(Time.time * 47f) * 0.045f;
                    float shakeZ = Mathf.Cos(Time.time * 39f) * 0.03f;
                    float shakeY = Mathf.Abs(Mathf.Sin(Time.time * 31f)) * 0.02f;
                    _crusherHead.localPosition = new Vector3(shakeX, _headBasePosition.y + shakeY, _headBasePosition.z + shakeZ);
                }
                else if (_crusherHead.localPosition != _headBasePosition)
                {
                    _crusherHead.localPosition = _headBasePosition;
                }
            }
        }

        private void UpdateConvoy(float dt)
        {
            _convoyTimer += dt;
            // Each truck starts 0.9 s after the previous one and drives 3.4 s to the exit; the whole convoy is gone by ~6 s.
            const float stagger = 0.9f;
            const float travel = 3.4f;
            var convoyStarts = new Vector3[TruckCount];
            int index = 0;
            if (_truck != null)
            {
                convoyStarts[index] = _truckParkedPosition;
                index++;
            }

            for (int i = 0; i < _convoyTrucks.Length; i++)
            {
                if (_convoyTrucks[i] == null || index >= TruckCount)
                {
                    continue;
                }

                float lane = (i % 2 == 0) ? -3.1f : 3.1f;
                float z = _truckParkedPosition.z - 5.2f - ((i / 2) * 5.0f);
                convoyStarts[index] = new Vector3(_truckParkedPosition.x + lane, 0f, z);
                index++;
            }

            bool anyLeaving = false;
            for (int t = 0; t < TruckCount; t++)
            {
                Transform truck = t == 0 ? _truck : (t - 1 < _convoyTrucks.Length ? _convoyTrucks[t - 1] : null);
                if (truck == null)
                {
                    continue;
                }

                float local = Mathf.Clamp01((_convoyTimer - (t * stagger)) / travel);
                if (local <= 0f)
                {
                    anyLeaving = true;
                    continue;
                }

                if (local < 1f)
                {
                    Vector3 from = convoyStarts[t];
                    Vector3 to = new Vector3(_truckExitPosition.x + ((t - 1) * 1.6f), 0f, _truckExitPosition.z - 4f - (t * 3f));
                    truck.position = Vector3.Lerp(from, to, Smooth(local));
                    anyLeaving = true;
                }
                else
                {
                    truck.gameObject.SetActive(false);
                }
            }

            if (!anyLeaving && _convoyTimer >= ((TruckCount - 1) * stagger) + travel)
            {
                _convoyActive = false;
                _truckState = TruckState.Away;
                SetTruckColliders(false);
                SetCargoVisible(_cargo, _cargoBaseScale, 0f);
                for (int i = 0; i < _convoyCargos.Length; i++)
                {
                    if (_convoyCargos[i] != null)
                    {
                        _convoyCargos[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        private void UpdateTruck(float dt)
        {
            if (_truck == null)
            {
                return;
            }

            switch (_truckState)
            {
                case TruckState.Leaving:
                    _truckTimer += dt;
                    float leaveT = Mathf.Clamp01(_truckTimer / Mathf.Max(0.2f, _truckTravelSeconds));
                    _truck.position = Vector3.Lerp(_truckParkedPosition, _truckExitPosition, Smooth(leaveT));
                    if (leaveT >= 1f)
                    {
                        _truckState = TruckState.Away;
                        _truckTimer = 0f;
                        SetCargoVisible(_cargo, _cargoBaseScale, 0f);
                        _truck.gameObject.SetActive(false);
                        SetTruckColliders(false);
                    }

                    break;
                case TruckState.Away:
                    _truckTimer += dt;
                    if (_truckTimer >= _truckAwaySeconds)
                    {
                        _truckState = TruckState.Arriving;
                        _truckTimer = 0f;
                        _truck.gameObject.SetActive(true);
                        _truck.position = _truckExitPosition;
                        SetTruckColliders(true);
                    }

                    break;
                case TruckState.Arriving:
                    _truckTimer += dt;
                    float arriveT = Mathf.Clamp01(_truckTimer / Mathf.Max(0.2f, _truckTravelSeconds));
                    _truck.position = Vector3.Lerp(_truckExitPosition, _truckParkedPosition, Smooth(arriveT));
                    if (arriveT >= 1f)
                    {
                        _truck.position = _truckParkedPosition;
                        _truck.rotation = Quaternion.Euler(0f, _truckYaw, 0f);
                        _truckState = TruckState.Parked;
                    }

                    break;
            }
        }

        private static float Smooth(float t)
        {
            return t * t * (3f - (2f * t));
        }
    }
}
