using GoldTon.UI;
using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// First-person view models: the wooden gold pan (with sand shown while a portion is held) and
    /// the shovel with the sleeve/hand on a shared shoulder pivot. Only the selected tool is shown.
    /// Idle bob is always on; the pan swirls while washing, the shovel thrusts into the ground while
    /// LMB is held (driven by the dig progress in HudState) and lifts slightly when the load is full.
    /// </summary>
    public sealed class FirstPersonViewTools : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private Transform _panRoot;
        [SerializeField] private GameObject _panContent;
        [SerializeField] private Transform _shovelRoot;
        [SerializeField] private GameObject _shovelArm;
        [SerializeField] private Transform _shovelPivot;
        [SerializeField] private float _bobAmplitude = 0.006f;
        [SerializeField] private float _bobSpeed = 1.8f;
        [SerializeField] private float _washSwayDegrees = 7f;
        [SerializeField] private float _washSwaySpeed = 9f;
        [SerializeField] private float _digPitchDegrees = 26f;
        [SerializeField] private float _digDrop = 0.06f;
        [SerializeField] private float _digPush = 0.09f;
        [SerializeField] private float _carryLift = 0.06f;

        private Vector3 _panBasePosition;
        private Quaternion _panBaseRotation;
        private Vector3 _pivotBasePosition;
        private Quaternion _pivotBaseRotation;
        private ToolId _selectedTool = ToolId.Hands;
        private bool _isWashing;
        private bool _hasPanPortion;
        private bool _isDigging;
        private float _digProgress;
        private float _washBlend;
        private float _digBlend;
        private float _carryBlend;
        private bool _isSubscribed;

        /// <summary>Smoothed dig pose (0 = idle, 1 = shovel pushed into the ground); also used by tests.</summary>
        public float DigPose => _digBlend * _digBlend * (3f - 2f * _digBlend);

        public Vector3 ShovelPivotLocalPosition => _shovelPivot != null ? _shovelPivot.localPosition : Vector3.zero;

        public void Configure(
            GameSession session,
            Transform panRoot,
            GameObject panContent,
            Transform shovelRoot,
            GameObject shovelArm,
            Transform shovelPivot)
        {
            _session = session;
            _panRoot = panRoot;
            _panContent = panContent;
            _shovelRoot = shovelRoot;
            _shovelArm = shovelArm;
            _shovelPivot = shovelPivot;
        }

        private void Awake()
        {
            if (_panRoot != null)
            {
                _panBasePosition = _panRoot.localPosition;
                _panBaseRotation = _panRoot.localRotation;
            }

            if (_shovelPivot != null)
            {
                _pivotBasePosition = _shovelPivot.localPosition;
                _pivotBaseRotation = _shovelPivot.localRotation;
            }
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
            if (_session != null)
            {
                ApplyTool(_session.SelectedTool);
            }
        }

        private void Subscribe()
        {
            if (_session == null || _isSubscribed)
            {
                return;
            }

            _session.ToolChanged += ApplyTool;
            _session.HudStateChanged += OnHudStateChanged;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (_session == null || !_isSubscribed)
            {
                return;
            }

            _session.ToolChanged -= ApplyTool;
            _session.HudStateChanged -= OnHudStateChanged;
            _isSubscribed = false;
        }

        private void ApplyTool(ToolId tool)
        {
            _selectedTool = tool;

            if (_panRoot != null)
            {
                _panRoot.gameObject.SetActive(tool == ToolId.Pan);
            }

            if (_shovelRoot != null)
            {
                _shovelRoot.gameObject.SetActive(tool == ToolId.Shovel);
            }

            if (_shovelArm != null)
            {
                _shovelArm.SetActive(tool == ToolId.Shovel);
            }

            if (tool != ToolId.Pan)
            {
                _isWashing = false;
                _hasPanPortion = false;
            }

            if (tool != ToolId.Shovel)
            {
                _isDigging = false;
                _digProgress = 0f;
            }

            RefreshPanContent();
        }

        private void OnHudStateChanged(HudState state)
        {
            bool ring = state != null && state.IsRingVisible;
            _isWashing = ring && state.IsWashLabelVisible;
            // The ring is visible only while a pan portion is held or the shovel is digging.
            _hasPanPortion = ring && _selectedTool == ToolId.Pan;
            _isDigging = ring && !state.IsWashLabelVisible && _selectedTool == ToolId.Shovel;
            _digProgress = _isDigging ? Mathf.Clamp01(state.RingProgress) : 0f;
            RefreshPanContent();
        }

        private void RefreshPanContent()
        {
            bool showSand = _selectedTool == ToolId.Pan && _hasPanPortion;
            if (_panContent != null && _panContent.activeSelf != showSand)
            {
                _panContent.SetActive(showSand);
            }
        }

        private void Update()
        {
            float time = Time.time;
            float dt = Time.deltaTime;
            _washBlend = Mathf.MoveTowards(_washBlend, _isWashing ? 1f : 0f, dt * 4f);

            if (_panRoot != null && _panRoot.gameObject.activeSelf)
            {
                float wash = _washBlend;
                var offset = new Vector3(
                    (Mathf.Cos(time * _bobSpeed * 0.5f) * _bobAmplitude * 0.6f) + (Mathf.Sin(time * 11f) * 0.014f * wash),
                    (Mathf.Sin(time * _bobSpeed) * _bobAmplitude) + (Mathf.Cos(time * 18f) * 0.007f * wash),
                    0f);
                _panRoot.localPosition = _panBasePosition + offset;
                float sway = Mathf.Sin(time * _washSwaySpeed) * _washSwayDegrees * wash;
                float swirl = Mathf.Cos(time * _washSwaySpeed) * _washSwayDegrees * 0.7f * wash;
                _panRoot.localRotation = _panBaseRotation * Quaternion.Euler(swirl, 0f, sway);
            }

            if (_shovelPivot != null && _shovelRoot != null && _shovelRoot.gameObject.activeSelf)
            {
                // Dig progress pushes the shovel into the ground; when the grip is released it eases back.
                float digTarget = _isDigging ? _digProgress : 0f;
                _digBlend = Mathf.MoveTowards(_digBlend, digTarget, dt * (_digBlend < digTarget ? 9f : 3.5f));
                bool hasLoad = _session != null && _session.PlayerTools != null && _session.PlayerTools.HasShovelLoad;
                _carryBlend = Mathf.MoveTowards(_carryBlend, hasLoad ? 1f : 0f, dt * 4f);

                float pose = DigPose;
                float shake = Mathf.Sin(time * 42f) * 1.4f * pose;
                float bobX = Mathf.Cos(time * _bobSpeed * 0.5f) * _bobAmplitude * 0.5f;
                float bobY = Mathf.Sin(time * _bobSpeed) * _bobAmplitude;
                var offset = new Vector3(
                    bobX,
                    (bobY - (_digDrop * pose)) + (_carryLift * _carryBlend),
                    (_digPush * pose) - (0.03f * _carryBlend));
                _shovelPivot.localPosition = _pivotBasePosition + offset;
                _shovelPivot.localRotation = _pivotBaseRotation * Quaternion.Euler(
                    (_digPitchDegrees * pose) + shake - (14f * _carryBlend),
                    0f,
                    (4f * pose) - (8f * _carryBlend));
            }
        }
    }
}
