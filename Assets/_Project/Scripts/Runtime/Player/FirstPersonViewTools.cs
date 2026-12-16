using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// First-person view models: one hand-held model per tool slot (bare hands, pickaxe, shovel, jackhammer, dynamite,
    /// diamond drill, plasma cutter) attached to a shoulder pivot. Only the selected tool is visible.
    /// <see cref="TriggerSwing"/> plays a tool-specific motion when a strike lands: a wide overhead arc for the pick
    /// and shovel, a short heavy jolt for the jackhammer / drill / cutter.
    /// </summary>
    public sealed class FirstPersonViewTools : MonoBehaviour
    {
        private struct SwingStyle
        {
            public float Pitch;
            public float Roll;
            public float Push;
            public float Drop;
            public float Seconds;

            public SwingStyle(float pitch, float roll, float push, float drop, float seconds)
            {
                Pitch = pitch;
                Roll = roll;
                Push = push;
                Drop = drop;
                Seconds = seconds;
            }
        }

        [SerializeField] private GameSession _session;
        [SerializeField] private Transform _pickPivot;
        // Indexed by ToolId: Hands, Pick, Shovel, Jackhammer, Dynamite, Drill, Cutter.
        [SerializeField] private GameObject[] _toolModels = new GameObject[ToolCatalog.ToolCount];
        [SerializeField] private float _bobAmplitude = 0.006f;
        [SerializeField] private float _bobSpeed = 1.8f;

        private static readonly SwingStyle PickSwing = new SwingStyle(68f, -22f, 0.14f, 0.07f, 0.24f);
        private static readonly SwingStyle ShovelSwing = new SwingStyle(54f, -14f, 0.12f, 0.06f, 0.30f);
        private static readonly SwingStyle JackhammerSwing = new SwingStyle(-7f, 3f, 0.035f, 0.012f, 0.11f);
        private static readonly SwingStyle DynamiteSwing = new SwingStyle(-12f, 0f, 0.05f, 0.02f, 0.2f);
        private static readonly SwingStyle DrillSwing = new SwingStyle(5f, -2f, 0.035f, 0.008f, 0.09f);
        private static readonly SwingStyle CutterSwing = new SwingStyle(-4f, 4f, 0.03f, 0.01f, 0.14f);
        private static readonly SwingStyle HandsSwing = new SwingStyle(-16f, 0f, 0.05f, 0.02f, 0.18f);

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _swingRemaining;
        private float _swingDuration = 0.24f;
        private float _swingStrength = 1f;
        private SwingStyle _swing;
        private bool _isSubscribed;
        private ToolId _selectedTool = ToolId.Hands;
        private float _chargeProgress;

        /// <summary>0..1 swing pose, also used by tests.</summary>
        public float DigPose
        {
            get
            {
                if (_swingRemaining <= 0f || _swingDuration <= 0f)
                {
                    return 0f;
                }

                float t = 1f - Mathf.Clamp01(_swingRemaining / _swingDuration);
                return Mathf.Sin(t * Mathf.PI);
            }
        }

        public Vector3 PickPivotLocalPosition => _pickPivot != null ? _pickPivot.localPosition : Vector3.zero;

        /// <summary>All tool models present under the pivot (read-only view for tests and checks).</summary>
        public GameObject[] ToolModels => _toolModels;

        public ToolId SelectedTool => _selectedTool;

        /// <summary>0..1 wind-up of the pickaxe (RMB held); the model leans back and is yanked forward on release.</summary>
        public float ChargeProgress
        {
            get => _chargeProgress;
            set => _chargeProgress = Mathf.Clamp01(value);
        }

        /// <summary>Whether the view model is currently wound up for a heavy swing (also checked by tests).</summary>
        public bool IsCharging => _chargeProgress > 0.01f;

        public void Configure(GameSession session, Transform pickPivot, GameObject[] toolModels)
        {
            _session = session;
            _pickPivot = pickPivot;
            if (toolModels != null)
            {
                _toolModels = new GameObject[ToolCatalog.ToolCount];
                for (int i = 0; i < toolModels.Length && i < _toolModels.Length; i++)
                {
                    _toolModels[i] = toolModels[i];
                }
            }
        }

        private void Awake()
        {
            if (_pickPivot != null)
            {
                _basePosition = _pickPivot.localPosition;
                _baseRotation = _pickPivot.localRotation;
                if (_toolModels == null || _toolModels.Length != ToolCatalog.ToolCount)
                {
                    _toolModels = new GameObject[ToolCatalog.ToolCount];
                }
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

        private static SwingStyle StyleFor(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PickSwing;
                case ToolId.Shovel: return ShovelSwing;
                case ToolId.Jackhammer: return JackhammerSwing;
                case ToolId.Dynamite: return DynamiteSwing;
                case ToolId.Drill: return DrillSwing;
                case ToolId.Cutter: return CutterSwing;
                default: return HandsSwing;
            }
        }

        public void TriggerSwing(float strength = 1f)
        {
            _swing = StyleFor(_selectedTool);
            _swingDuration = Mathf.Max(0.05f, _swing.Seconds);
            _swingRemaining = _swingDuration;
            _swingStrength = Mathf.Clamp(strength, 0.5f, 2f);
        }

        private void ApplyTool(ToolId tool)
        {
            _selectedTool = tool;
            if (_toolModels != null)
            {
                for (int i = 0; i < _toolModels.Length; i++)
                {
                    if (_toolModels[i] != null)
                    {
                        _toolModels[i].SetActive(i == (int)tool);
                    }
                }
            }

            _swingRemaining = 0f;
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
            // Wind-up: the pick tilts back, rises and pulls toward the shoulder; full charge adds a slight tremble.
            float tremble = _chargeProgress > 0.98f ? Mathf.Sin(time * 42f) * 0.006f : 0f;
            float charge = _chargeProgress;
            var offset = new Vector3(bobX + tremble, bobY - (_swing.Drop * pose) + (0.05f * charge), _swing.Push * pose - (0.09f * charge));
            _pickPivot.localPosition = _basePosition + offset;
            _pickPivot.localRotation = _baseRotation
                * Quaternion.Euler((_swing.Pitch * pose) - (34f * charge), 0f, (_swing.Roll * pose) - (12f * charge));
        }
    }
}
