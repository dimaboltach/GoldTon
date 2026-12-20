using GoldTon.Network;
using UnityEngine;

namespace GoldTon.Player
{
    /// <summary>
    /// First-person view models: one hand-held model per tool slot (bare hands, pickaxe, jackhammer, dynamite,
    /// diamond drill, plasma cutter) attached to a shoulder pivot. Only the selected tool is visible.
    /// <see cref="TriggerSwing"/> plays a tool-specific motion when a strike lands: a wide overhead arc for the pick,
    /// a short heavy jolt for the jackhammer / drill / cutter.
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
        // Indexed by ToolId: Hands, Pick, Jackhammer, Dynamite, Drill, Cutter.
        [SerializeField] private GameObject[] _toolModels = new GameObject[ToolCatalog.ToolCount];
        [SerializeField] private float _bobAmplitude = 0.006f;
        [SerializeField] private float _bobSpeed = 1.8f;

        private static readonly SwingStyle PickSwing = new SwingStyle(68f, -22f, 0.14f, 0.07f, 0.24f);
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
        private Material _sleeveMaterial;
        private Material _cuffMaterial;
        private bool _handsMaterialsCached;
        private int _appliedUniformColor = -1;
        private bool _pourPoseActive;

        /// <summary>True while the hands play the ore-handoff scooping animation at the crusher (v2.29).</summary>
        public bool IsPourPoseActive => _pourPoseActive;

        /// <summary>0..1 scoop/dump phase of the handoff animation, also checked by tests.</summary>
        public float PourPose { get; private set; }

        /// <summary>Runtime instance of the first-person sleeve material (recoloured from LocalLook.UniformColor).</summary>
        public Material SleeveMaterial => _sleeveMaterial;

        /// <summary>Runtime instance of the first-person cuff material (lighter uniform accent).</summary>
        public Material CuffMaterial => _cuffMaterial;

        /// <summary>Uniform colour index currently applied to the first-person sleeves (-1 before first apply).</summary>
        public int AppliedUniformColor => _appliedUniformColor;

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

            CacheHandMaterials();
            ApplyFirstPersonLook(true);
        }

        private void OnDestroy()
        {
            if (_sleeveMaterial != null)
            {
                Destroy(_sleeveMaterial);
            }

            if (_cuffMaterial != null)
            {
                Destroy(_cuffMaterial);
            }
        }

        /// <summary>
        /// v2.25/v2.24 follow-up: the bare-hands viewmodel had its own copies of the blue «Jacket» and yellow
        /// «Helmet» materials, so changing the uniform colour in the character screen only affected the remote avatar
        /// and left the first-person sleeve yellow/blue. Clone these two renderer materials at runtime (never mutating
        /// the shared world materials) and repaint them from the local look.
        /// </summary>
        private void CacheHandMaterials()
        {
            if (_handsMaterialsCached || _toolModels == null || _toolModels.Length <= (int)ToolId.Hands)
            {
                return;
            }

            GameObject hands = _toolModels[(int)ToolId.Hands];
            if (hands == null)
            {
                return;
            }

            _handsMaterialsCached = true;
            Renderer[] renderers = hands.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                string partName = renderer.gameObject.name;
                if (partName == "SleeveR" || partName == "SleeveL")
                {
                    if (_sleeveMaterial == null)
                    {
                        _sleeveMaterial = new Material(renderer.sharedMaterial) { name = "ViewSleeve_Runtime" };
                    }

                    renderer.sharedMaterial = _sleeveMaterial;
                }
                else if (partName == "CuffR" || partName == "CuffL")
                {
                    if (_cuffMaterial == null)
                    {
                        _cuffMaterial = new Material(renderer.sharedMaterial) { name = "ViewCuff_Runtime" };
                    }

                    renderer.sharedMaterial = _cuffMaterial;
                }
            }
        }

        private void ApplyFirstPersonLook(bool force)
        {
            if (_session == null)
            {
                return;
            }

            CacheHandMaterials();
            CharacterLook look = _session.LocalLook.Sanitized();
            int colorIndex = look.UniformColor;
            if (!force && colorIndex == _appliedUniformColor)
            {
                return;
            }

            Color uniform = CharacterLookCatalog.UniformColors[Mathf.Clamp(colorIndex, 0, CharacterLookCatalog.UniformColorCount - 1)];
            Color accent = CharacterLookCatalog.GetUniformAccent(uniform);
            SetMaterialColor(_sleeveMaterial, uniform);
            SetMaterialColor(_cuffMaterial, accent);
            _appliedUniformColor = colorIndex;
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        private static SwingStyle StyleFor(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PickSwing;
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
            if (!_pourPoseActive)
            {
                ShowOnlyModel((int)tool);
            }

            _swingRemaining = 0f;
        }

        private void ShowOnlyModel(int index)
        {
            if (_toolModels == null)
            {
                return;
            }

            for (int i = 0; i < _toolModels.Length; i++)
            {
                if (_toolModels[i] != null)
                {
                    _toolModels[i].SetActive(i == index);
                }
            }
        }

        /// <summary>
        /// v2.29: while the backpack is being handed to the crusher the selected tool is swapped for the bare hands,
        /// which make a visible scoop-and-toss motion toward the hopper; when the pour ends the selected tool returns.
        /// </summary>
        private void RefreshPourViewState()
        {
            bool pouring = _session != null && _session.IsPouringCrusher && !_session.IsMenuOpen;
            if (pouring == _pourPoseActive)
            {
                return;
            }

            _pourPoseActive = pouring;
            PourPose = 0f;
            _swingRemaining = 0f;
            ShowOnlyModel(pouring ? (int)ToolId.Hands : (int)_selectedTool);
        }

        private void Update()
        {
            if (_pickPivot == null)
            {
                return;
            }

            ApplyFirstPersonLook(false);
            RefreshPourViewState();
            float dt = Time.deltaTime;
            if (_swingRemaining > 0f)
            {
                _swingRemaining = Mathf.Max(0f, _swingRemaining - dt);
            }

            if (_pourPoseActive)
            {
                float progress = _session != null ? Mathf.Clamp01(_session.CrusherPourProgress) : 0f;
                float wave = progress * Mathf.PI * 2f * 3f; // three visible scoop-and-toss motions per pour
                float scoop = 0.5f - (0.5f * Mathf.Cos(wave));
                float toss = Mathf.Sin(wave);
                PourPose = scoop;
                var pourOffset = new Vector3(
                    -0.045f + (0.03f * toss),
                    -0.035f + (0.075f * scoop),
                    0.11f + (0.07f * toss));
                _pickPivot.localPosition = _basePosition + pourOffset;
                _pickPivot.localRotation = _baseRotation * Quaternion.Euler(20f + (26f * scoop), 16f * toss, 12f * toss);
                return;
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
