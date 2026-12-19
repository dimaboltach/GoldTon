using UnityEngine;

namespace GoldTon.World
{
    /// <summary>Collectible finding (old miner's token). Picked up with bare hands: +50 XP and counts toward 8/8.</summary>
    public sealed class ArtifactView : MonoBehaviour
    {
        [SerializeField] private int _index;
        [SerializeField] private Material _highlightMaterial;

        private Renderer[] _renderers;
        private Material[][] _baseMaterials;
        private bool _isHighlighted;

        public int Index => _index;

        public bool IsCollected { get; private set; }

        public bool IsHighlighted => _isHighlighted;

        public void Configure(int index, Material highlightMaterial)
        {
            _index = index;
            _highlightMaterial = highlightMaterial;
        }

        public void Initialize()
        {
            IsCollected = false;
        }

        public void RestoreCollected(bool collected)
        {
            IsCollected = collected;
            gameObject.SetActive(!collected);
        }

        public bool TryCollect()
        {
            if (IsCollected)
            {
                return false;
            }

            IsCollected = true;
            gameObject.SetActive(false);
            return true;
        }

        public void SetHighlighted(bool highlighted)
        {
            if (_isHighlighted == highlighted)
            {
                return;
            }

            _isHighlighted = highlighted;
            if (_renderers == null)
            {
                _renderers = GetComponentsInChildren<Renderer>(true);
                _baseMaterials = new Material[_renderers.Length][];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    _baseMaterials[i] = _renderers[i].sharedMaterials;
                }
            }

            if (_highlightMaterial == null)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null || _baseMaterials[i] == null)
                {
                    continue;
                }

                if (highlighted)
                {
                    var materials = new Material[_baseMaterials[i].Length];
                    for (int m = 0; m < materials.Length; m++)
                    {
                        materials[m] = _highlightMaterial;
                    }

                    _renderers[i].sharedMaterials = materials;
                }
                else
                {
                    _renderers[i].sharedMaterials = _baseMaterials[i];
                }
            }
        }
    }
}
