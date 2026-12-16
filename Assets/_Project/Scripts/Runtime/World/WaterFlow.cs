using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Cheap river animation (GDD 15.5): scrolls the water ripple texture along the river and gently
    /// sways the foam strips at the shores. No planar reflections or fluid simulation.
    /// </summary>
    public sealed class WaterFlow : MonoBehaviour
    {
        [SerializeField] private Renderer _waterRenderer;
        [SerializeField] private Transform _foamSouth;
        [SerializeField] private Transform _foamNorth;
        [SerializeField] private Vector2 _flowPerSecond = new Vector2(0.045f, 0.012f);
        [SerializeField] private float _foamSway = 0.22f;
        [SerializeField] private float _foamSpeed = 0.55f;

        private Material _waterMaterial;
        private Vector3 _foamSouthBase;
        private Vector3 _foamNorthBase;
        private float _swayPhase;

        public void Configure(Renderer waterRenderer, Transform foamSouth, Transform foamNorth)
        {
            _waterRenderer = waterRenderer;
            _foamSouth = foamSouth;
            _foamNorth = foamNorth;
        }

        private void Awake()
        {
            if (_waterRenderer != null)
            {
                // Runtime material instance so the shared asset stays untouched.
                _waterMaterial = _waterRenderer.material;
            }

            if (_foamSouth != null)
            {
                _foamSouthBase = _foamSouth.localPosition;
            }

            if (_foamNorth != null)
            {
                _foamNorthBase = _foamNorth.localPosition;
            }

            _swayPhase = 1.7f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _swayPhase += dt * _foamSpeed;
            if (_waterMaterial != null)
            {
                Vector2 offset = _waterMaterial.GetTextureOffset("_BaseMap");
                offset += _flowPerSecond * dt;
                offset.x = Mathf.Repeat(offset.x, 1f);
                offset.y = Mathf.Repeat(offset.y, 1f);
                _waterMaterial.SetTextureOffset("_BaseMap", offset);
                _waterMaterial.SetTextureOffset("_MainTex", offset);
            }

            if (_foamSouth != null)
            {
                _foamSouth.localPosition = _foamSouthBase + new Vector3(Mathf.Sin(_swayPhase) * _foamSway, 0f, Mathf.Sin(_swayPhase * 1.7f) * 0.03f);
            }

            if (_foamNorth != null)
            {
                _foamNorth.localPosition = _foamNorthBase + new Vector3(Mathf.Sin(_swayPhase + 2.1f) * _foamSway, 0f, Mathf.Sin((_swayPhase * 1.3f) + 0.6f) * 0.03f);
            }
        }
    }
}
