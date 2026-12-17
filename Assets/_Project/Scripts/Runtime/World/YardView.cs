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
        [SerializeField] private float _truckTravelSeconds = 3.4f;
        [SerializeField] private float _truckReturnSeconds = 4.2f;
        [SerializeField] private float _truckAwaySeconds = 1.4f;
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
        private Vector3[] _convoyPath;
        private Collider[] _truckColliders = new Collider[0];

        // Forward-only loop route (feedback 16.12.2026: the truck used to reverse into the yard and vanished on a
        // tiny road; now it leaves forward behind the hillock and comes back forward around the east turnaround lane).
        // Feedback 17.12.2026: the hillock must not stand on the road — the truck follows the asphalt loop road
        // AROUND the grassy hillock island (matches BackdropView.YardLoopControl): west lane south, U-turn behind
        // the hill, east lane back to the yard.
        private static readonly Vector3[] LeavePath =
        {
            new Vector3(0.6f, 0f, -29.2f), new Vector3(-0.2f, 0f, -33.4f), new Vector3(-4.0f, 0f, -37.7f),
            new Vector3(-7.0f, 0f, -42.2f), new Vector3(-7.7f, 0f, -47.2f), new Vector3(-6.5f, 0f, -51.6f),
            new Vector3(-3.4f, 0f, -54.4f), new Vector3(-0.2f, 0f, -54.9f)
        };

        private static readonly Vector3[] ReturnPath =
        {
            new Vector3(1.6f, 0f, -54.9f), new Vector3(4.8f, 0f, -54.2f), new Vector3(7.3f, 0f, -51.4f),
            new Vector3(7.9f, 0f, -46.5f), new Vector3(7.7f, 0f, -41.0f), new Vector3(7.6f, 0f, -35.8f),
            new Vector3(7.1f, 0f, -31.9f), new Vector3(5.5f, 0f, -29.2f), new Vector3(3.0f, 0f, -28.2f),
            new Vector3(1.4f, 0f, -28.6f), new Vector3(0.6f, 0f, -29.2f)
        };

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
            // Finale convoy path (feedback 17.12.2026): instead of vanishing right behind the hillock, the three trucks
            // drive out of the yard onto the continuation country road and wind away down it into the distance.
            _convoyPath = RoadMap.BuildConvoyPath(LeavePath, -1);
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

                float startU = (i + 1) * 0.032f;
                convoy.position = CatmullRom(_convoyPath != null ? _convoyPath : LeavePath, startU);
                convoy.rotation = PathRotation(_convoyPath != null ? _convoyPath : LeavePath, startU);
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
            // Three loaded trucks leave one after another (0.85 s apart), follow the yard lane behind the hillock and
            // then wind away along the continuation country road; the first truck reaches the far bend in ~7.5 s.
            const float stagger = 0.85f;
            const float travel = 8.2f;
            const float hideAt = 0.90f;
            Vector3[] path = _convoyPath != null ? _convoyPath : LeavePath;
            var trucks = new Transform[TruckCount];
            var cargos = new Transform[TruckCount];
            trucks[0] = _truck;
            cargos[0] = _cargo;
            for (int i = 0; i < _convoyTrucks.Length && i + 1 < TruckCount; i++)
            {
                trucks[i + 1] = _convoyTrucks[i];
                cargos[i + 1] = i < _convoyCargos.Length ? _convoyCargos[i] : null;
            }

            for (int t = 0; t < TruckCount; t++)
            {
                Transform truck = trucks[t];
                if (truck == null || !truck.gameObject.activeSelf)
                {
                    continue;
                }

                float startU = t * 0.032f;
                float local = startU + (Mathf.Max(0f, _convoyTimer - (t * stagger)) / travel) * (1f - startU);
                if (local >= hideAt)
                {
                    // The truck has wound away down the country road into the distance.
                    truck.gameObject.SetActive(false);
                    if (cargos[t] != null)
                    {
                        cargos[t].gameObject.SetActive(false);
                    }

                    continue;
                }

                float u = Mathf.Clamp01(local);
                truck.position = CatmullRom(path, u);
                truck.rotation = PathRotation(path, u);
            }

            if (_convoyTimer >= ((TruckCount - 1) * stagger) + (travel * 0.9f))
            {
                _convoyActive = false;
                _truckState = TruckState.Away;
                SetTruckColliders(false);
                SetCargoVisible(_cargo, _cargoBaseScale, 0f);
                for (int i = 0; i < _convoyTrucks.Length; i++)
                {
                    if (_convoyTrucks[i] != null)
                    {
                        _convoyTrucks[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        private static Vector3 CatmullRom(Vector3[] points, float t)
        {
            if (points == null || points.Length == 0)
            {
                return Vector3.zero;
            }

            if (points.Length == 1)
            {
                return points[0];
            }

            float scaled = Mathf.Clamp01(t) * (points.Length - 1);
            int segment = Mathf.Min((int)scaled, points.Length - 2);
            float u = scaled - segment;
            Vector3 p0 = points[Mathf.Max(segment - 1, 0)];
            Vector3 p1 = points[segment];
            Vector3 p2 = points[segment + 1];
            Vector3 p3 = points[Mathf.Min(segment + 2, points.Length - 1)];
            return 0.5f * ((2f * p1) + ((-p0 + p2) * u) + ((2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u) + ((-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u));
        }

        private static Quaternion PathRotation(Vector3[] points, float t)
        {
            Vector3 before = CatmullRom(points, Mathf.Clamp01(t - 0.02f));
            Vector3 after = CatmullRom(points, Mathf.Clamp01(t + 0.02f));
            Vector3 tangent = after - before;
            tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.0001f)
            {
                tangent = Vector3.back;
            }

            // The truck model faces +X: LookRotation aligns +Z with the tangent, then rotate -90° around Y.
            return Quaternion.LookRotation(tangent.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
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
                    _truck.position = CatmullRom(LeavePath, leaveT);
                    _truck.rotation = PathRotation(LeavePath, leaveT);
                    if (leaveT >= 1f)
                    {
                        // Hidden behind the hillock.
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
                        _truck.position = CatmullRom(ReturnPath, 0f);
                        _truck.rotation = PathRotation(ReturnPath, 0f);
                        SetTruckColliders(true);
                    }

                    break;
                case TruckState.Arriving:
                    _truckTimer += dt;
                    float arriveT = Mathf.Clamp01(_truckTimer / Mathf.Max(0.2f, _truckReturnSeconds));
                    _truck.position = CatmullRom(ReturnPath, arriveT);
                    _truck.rotation = PathRotation(ReturnPath, arriveT);
                    if (arriveT >= 1f)
                    {
                        // Comes back forward around the turnaround lane and parks facing south again (ready to leave).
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
