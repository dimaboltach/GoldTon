using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// First-person tool view model: a pickaxe held in the right hand on a shoulder pivot. Visible for all digging tools,
    /// hidden for bare hands and dynamite. <see cref="TriggerSwing"/> plays a short swing arc when a strike lands.
    /// </summary>
    public sealed class FirstPersonViewTools : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private Transform _pickPivot;
        [SerializeField] private GameObject _pickModel;
        [SerializeField] private float _bobAmplitude = 0.006f;
        [SerializeField] private float _bobSpeed = 1.8f;
        [SerializeField] private float _swingSeconds = 0.24f;
        [SerializeField] private float _swingPitchDegrees = 68f;
        [SerializeField] private float _swingRollDegrees = -22f;
        [SerializeField] private float _swingPush = 0.14f;
        [SerializeField] private float _swingDrop = 0.07f;

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _swingRemaining;
        private float _swingStrength = 1f;
        private bool _isSubscribed;
        private ToolId _selectedTool = ToolId.Hands;

        /// <summary>0..1 swing pose, also used by tests.</summary>
        public float DigPose
        {
            get
            {
                if (_swingRemaining <= 0f || _swingSeconds <= 0f)
                {
                    return 0f;
                }

                float t = 1f - Mathf.Clamp01(_swingRemaining / _swingSeconds);
                return Mathf.Sin(t * Mathf.PI);
            }
        }

        public Vector3 PickPivotLocalPosition => _pickPivot != null ? _pickPivot.localPosition : Vector3.zero;

        public void Configure(GameSession session, Transform pickPivot, GameObject pickModel)
        {
            _session = session;
            _pickPivot = pickPivot;
            _pickModel = pickModel;
        }

        private void Awake()
        {
            if (_pickPivot != null)
            {
                _basePosition = _pickPivot.localPosition;
                _baseRotation = _pickPivot.localRotation;
            }
        }

        private void OnEnable()
        {
            if (_session != null && !_isSubscribed)
            {
                _session.ToolChanged += ApplyTool;
                _isSubscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_session != null && _isSubscribed)
            {
                _session.ToolChanged -= ApplyTool;
                _isSubscribed = false;
            }
        }

        private void Start()
        {
            if (_session != null)
            {
                ApplyTool(_session.SelectedTool);
            }
        }

        public void TriggerSwing(float strength = 1f)
        {
            _swingRemaining = _swingSeconds;
            _swingStrength = Mathf.Clamp(strength, 0.5f, 2f);
        }

        private static bool IsDiggingTool(ToolId tool)
        {
            return tool == ToolId.Pick || tool == ToolId.Shovel || tool == ToolId.Jackhammer || tool == ToolId.Drill || tool == ToolId.Cutter;
        }

        private void ApplyTool(ToolId tool)
        {
            _selectedTool = tool;
            if (_pickModel != null)
            {
                _pickModel.SetActive(IsDiggingTool(tool));
            }

            if (!IsDiggingTool(tool))
            {
                _swingRemaining = 0f;
            }
        }

        private void Update()
        {
            if (_pickPivot == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_swingRemaining > 0f)
            {
                _swingRemaining = Mathf.Max(0f, _swingRemaining - dt);
            }

            float time = Time.time;
            float pose = Mathf.Clamp01(DigPose * _swingStrength);
            float bobX = Mathf.Cos(time * _bobSpeed * 0.5f) * _bobAmplitude * 0.5f;
            float bobY = Mathf.Sin(time * _bobSpeed) * _bobAmplitude;
            var offset = new Vector3(bobX, bobY - (_swingDrop * pose), _swingPush * pose);
            _pickPivot.localPosition = _basePosition + offset;
            _pickPivot.localRotation = _baseRotation * Quaternion.Euler(_swingPitchDegrees * pose, 0f, _swingRollDegrees * pose);
        }
    }
}
