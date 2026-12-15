using GoldTon.UI;
using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// First-person view models for the pan and the shovel. Shows only the tool of the selected slot
    /// and adds a subtle idle sway; the pan gently tilts while washing.
    /// </summary>
    public sealed class FirstPersonViewTools : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private Transform _panRoot;
        [SerializeField] private Transform _shovelRoot;
        [SerializeField] private float _bobAmplitude = 0.006f;
        [SerializeField] private float _bobSpeed = 1.8f;
        [SerializeField] private float _washSwayDegrees = 7f;
        [SerializeField] private float _washSwaySpeed = 9f;

        private Vector3 _panBasePosition;
        private Quaternion _panBaseRotation;
        private Vector3 _shovelBasePosition;
        private Quaternion _shovelBaseRotation;
        private bool _isWashing;
        private float _washBlend;
        private bool _isSubscribed;

        public void Configure(GameSession session, Transform panRoot, Transform shovelRoot)
        {
            _session = session;
            _panRoot = panRoot;
            _shovelRoot = shovelRoot;
        }

        private void Awake()
        {
            if (_panRoot != null)
            {
                _panBasePosition = _panRoot.localPosition;
                _panBaseRotation = _panRoot.localRotation;
            }

            if (_shovelRoot != null)
            {
                _shovelBasePosition = _shovelRoot.localPosition;
                _shovelBaseRotation = _shovelRoot.localRotation;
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
            if (_panRoot != null)
            {
                _panRoot.gameObject.SetActive(tool == ToolId.Pan);
            }

            if (_shovelRoot != null)
            {
                _shovelRoot.gameObject.SetActive(tool == ToolId.Shovel);
            }

            if (tool != ToolId.Pan)
            {
                _isWashing = false;
            }
        }

        private void OnHudStateChanged(HudState state)
        {
            _isWashing = state != null && state.IsRingVisible && state.IsWashLabelVisible;
        }

        private void Update()
        {
            float time = Time.time;
            _washBlend = Mathf.MoveTowards(_washBlend, _isWashing ? 1f : 0f, Time.deltaTime * 4f);

            if (_panRoot != null && _panRoot.gameObject.activeSelf)
            {
                var offset = new Vector3(
                    Mathf.Cos(time * _bobSpeed * 0.5f) * _bobAmplitude * 0.6f,
                    Mathf.Sin(time * _bobSpeed) * _bobAmplitude,
                    0f);
                _panRoot.localPosition = _panBasePosition + offset;
                float sway = Mathf.Sin(time * _washSwaySpeed) * _washSwayDegrees * _washBlend;
                _panRoot.localRotation = _panBaseRotation * Quaternion.Euler(0f, 0f, sway);
            }

            if (_shovelRoot != null && _shovelRoot.gameObject.activeSelf)
            {
                var offset = new Vector3(
                    Mathf.Cos(time * _bobSpeed * 0.5f) * _bobAmplitude * 0.5f,
                    Mathf.Sin(time * _bobSpeed) * _bobAmplitude,
                    0f);
                _shovelRoot.localPosition = _shovelBasePosition + offset;
                _shovelRoot.localRotation = _shovelBaseRotation;
            }
        }
    }
}
