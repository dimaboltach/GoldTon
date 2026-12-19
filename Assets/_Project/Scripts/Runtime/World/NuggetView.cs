using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Pickable surface nugget. Gold is credited when the player picks it up.
    /// </summary>
    public sealed class NuggetView : MonoBehaviour
    {
        [SerializeField] private long _goldDg = 25L;
        [SerializeField] private Material _highlightMaterial;

        private Renderer[] _renderers;
        private Material[][] _baseMaterials;
        private bool _isHighlighted;

        public long GoldDg => _goldDg;

        public bool IsCollected { get; private set; }

        public bool IsHighlighted => _isHighlighted;

        public void Configure(long goldDg)
        {
            _goldDg = goldDg;
        }

        public void ConfigureHighlight(Material highlightMaterial)
        {
            _highlightMaterial = highlightMaterial;
        }

        public void Initialize()
        {
            IsCollected = false;
        }

        /// <summary>Restores the collected state from a save.</summary>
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

        /// <summary>Highlights the nugget through terrain for the "Золотой глаз" crown (F).</summary>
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

            if (_highlightMaterial == null || _renderers.Length == 0)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null)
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
