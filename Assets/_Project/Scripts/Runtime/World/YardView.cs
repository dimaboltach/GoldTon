using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Processing yard at the foot of the mountain: an ore crusher with a spinning toothed drum (shakes while
    /// crushing a backpack load) and a low-poly truck that hauls every crushed batch away and drives back empty
    /// for the next one. Pure presentation: timers and gold live in GameSession.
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

        [SerializeField] private Transform _crusherHead;
        [SerializeField] private Transform _drum;
        [SerializeField] private Transform _truck;
        [SerializeField] private Transform _cargo;
        [SerializeField] private Vector3 _truckParkedPosition;
        [SerializeField] private Vector3 _truckExitPosition;
        [SerializeField] private float _truckTravelSeconds = 3.2f;
        [SerializeField] private float _truckAwaySeconds = 1.2f;
        [SerializeField] private float _drumDegreesPerSecond = 720f;

        private Vector3 _headBasePosition;
        private Vector3 _cargoBaseScale;
        private float _crushRemaining;
        private float _crushTotal;
        private float _loadFraction;
        private TruckState _truckState = TruckState.Parked;
        private float _truckTimer;
        private float _truckYaw;

        public bool IsCrushing => _crushRemaining > 0f;

        public float CrushProgress => _crushTotal > 0f ? Mathf.Clamp01(1f - (_crushRemaining / _crushTotal)) : 0f;

        public bool IsTruckParked => _truckState == TruckState.Parked;

        public void Configure(Transform crusherHead, Transform drum, Transform truck, Transform cargo, Vector3 truckParkedPosition, Vector3 truckExitPosition)
        {
            _crusherHead = crusherHead;
            _drum = drum;
            _truck = truck;
            _cargo = cargo;
            _truckParkedPosition = truckParkedPosition;
            _truckExitPosition = truckExitPosition;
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

            SetCargoVisible(0f);
        }

        /// <summary>Starts the crushing animation for the given duration; the crusher shakes and its drum spins.</summary>
        public void PlayCrush(float seconds)
        {
            _crushTotal = Mathf.Max(0.2f, seconds);
            _crushRemaining = _crushTotal;
        }

        /// <summary>Sends the truck away with a full load of gold and brings it back empty.</summary>
        public void DispatchTruck(float loadFraction = 1f)
        {
            _loadFraction = Mathf.Clamp01(loadFraction);
            SetCargoVisible(_loadFraction);
            _truckState = TruckState.Leaving;
            _truckTimer = 0f;
        }

        private void SetCargoVisible(float fraction)
        {
            if (_cargo == null)
            {
                return;
            }

            bool show = fraction > 0.02f;
            _cargo.gameObject.SetActive(show);
            if (show)
            {
                _cargo.localScale = new Vector3(_cargoBaseScale.x, _cargoBaseScale.y * Mathf.Lerp(0.35f, 1f, fraction), _cargoBaseScale.z);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateCrush(dt);
            UpdateTruck(dt);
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

            if (_crusherHead != null)
            {
                if (active)
                {
                    float shake = Mathf.Sin(Time.time * 47f) * 0.018f;
                    float shakeZ = Mathf.Cos(Time.time * 39f) * 0.012f;
                    _crusherHead.localPosition = new Vector3(shake, _headBasePosition.y, _headBasePosition.z + shakeZ);
                }
                else if (_crusherHead.localPosition != _headBasePosition)
                {
                    _crusherHead.localPosition = _headBasePosition;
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
                        SetCargoVisible(0f);
                    }

                    break;
                case TruckState.Away:
                    _truckTimer += dt;
                    if (_truckTimer >= _truckAwaySeconds)
                    {
                        _truckState = TruckState.Arriving;
                        _truckTimer = 0f;
                        _truck.position = _truckExitPosition;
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
