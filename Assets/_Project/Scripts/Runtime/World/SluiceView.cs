using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Visual binding of the sluice: installed trough, removal highlight and blue/red placement ghost.
    /// </summary>
    public sealed class SluiceView : MonoBehaviour
    {
        [SerializeField] private GameObject _installedRoot;
        [SerializeField] private GameObject _ghostRoot;
        [SerializeField] private Renderer[] _installedRenderers = System.Array.Empty<Renderer>();
        [SerializeField] private Material[] _normalMaterials = System.Array.Empty<Material>();
        [SerializeField] private Renderer[] _ghostRenderers = System.Array.Empty<Renderer>();
        [SerializeField] private Material _removalMaterial;
        [SerializeField] private Material _ghostFreeMaterial;
        [SerializeField] private Material _ghostBlockedMaterial;

        private bool _isHighlightedForRemoval;

        public bool IsInstalled { get; private set; }

        public void Configure(
            GameObject installedRoot,
            GameObject ghostRoot,
            Renderer[] installedRenderers,
            Material[] normalMaterials,
            Renderer[] ghostRenderers,
            Material removalMaterial,
            Material ghostFreeMaterial,
            Material ghostBlockedMaterial)
        {
            _installedRoot = installedRoot;
            _ghostRoot = ghostRoot;
            _installedRenderers = installedRenderers ?? System.Array.Empty<Renderer>();
            _normalMaterials = normalMaterials ?? System.Array.Empty<Material>();
            _ghostRenderers = ghostRenderers ?? System.Array.Empty<Renderer>();
            _removalMaterial = removalMaterial;
            _ghostFreeMaterial = ghostFreeMaterial;
            _ghostBlockedMaterial = ghostBlockedMaterial;
        }

        public void Initialize()
        {
            IsInstalled = false;
            _isHighlightedForRemoval = false;
            if (_installedRoot != null)
            {
                _installedRoot.SetActive(false);
            }

            if (_ghostRoot != null)
            {
                _ghostRoot.SetActive(false);
            }
        }

        public void PlaceAt(Transform pad)
        {
            transform.SetPositionAndRotation(pad.position, pad.rotation);
            IsInstalled = true;
            SetRemovalHighlight(false);
            if (_ghostRoot != null)
            {
                _ghostRoot.SetActive(false);
            }

            if (_installedRoot != null)
            {
                _installedRoot.SetActive(true);
            }
        }

        public void Remove()
        {
            IsInstalled = false;
            SetRemovalHighlight(false);
            if (_installedRoot != null)
            {
                _installedRoot.SetActive(false);
            }

            if (_ghostRoot != null)
            {
                _ghostRoot.SetActive(false);
            }
        }

        public void SetRemovalHighlight(bool isHighlighted)
        {
            _isHighlightedForRemoval = isHighlighted;
            if (!IsInstalled || _installedRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _installedRenderers.Length; i++)
            {
                Renderer target = _installedRenderers[i];
                if (target == null)
                {
                    continue;
                }

                if (isHighlighted)
                {
                    target.sharedMaterial = _removalMaterial;
                }
                else
                {
                    Material normal = i < _normalMaterials.Length ? _normalMaterials[i] : null;
                    if (normal != null)
                    {
                        target.sharedMaterial = normal;
                    }
                }
            }
        }

        public void ShowGhost(Transform pad, bool canPlace)
        {
            transform.SetPositionAndRotation(pad.position, pad.rotation);
            if (_installedRoot != null && !IsInstalled)
            {
                _installedRoot.SetActive(false);
            }

            if (_ghostRoot != null)
            {
                _ghostRoot.SetActive(true);
            }

            Material ghostMaterial = canPlace ? _ghostFreeMaterial : _ghostBlockedMaterial;
            if (_ghostRenderers == null || ghostMaterial == null)
            {
                return;
            }

            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                if (_ghostRenderers[i] != null)
                {
                    _ghostRenderers[i].sharedMaterial = ghostMaterial;
                }
            }
        }

        public void HideGhost()
        {
            if (_ghostRoot != null)
            {
                _ghostRoot.SetActive(false);
            }
        }

        public bool IsRemovalHighlighted => _isHighlightedForRemoval;
    }
}
