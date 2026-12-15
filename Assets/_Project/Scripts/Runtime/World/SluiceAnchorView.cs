using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// One of the three marked sluice pads. Holds a soft blue highlight shown in build mode.
    /// </summary>
    public sealed class SluiceAnchorView : MonoBehaviour
    {
        [SerializeField] private GameObject _highlight;

        public bool IsOccupied { get; private set; }

        public void Configure(GameObject highlight)
        {
            _highlight = highlight;
        }

        public void Initialize()
        {
            IsOccupied = false;
            SetHighlighted(false);
        }

        public void SetOccupied(bool isOccupied)
        {
            IsOccupied = isOccupied;
        }

        public void SetHighlighted(bool isHighlighted)
        {
            if (_highlight != null)
            {
                _highlight.SetActive(isHighlighted);
            }
        }
    }
}
