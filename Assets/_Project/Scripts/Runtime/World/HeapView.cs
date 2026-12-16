using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Scene view of one loose heap (GDD 6.3). The heap data (portion gold values) lives in HeapStore;
    /// the view only shows a dome whose size follows the number of stored portions and carries a collider for aiming.
    /// </summary>
    public sealed class HeapView : MonoBehaviour
    {
        [SerializeField] private Transform _visual;
        [SerializeField] private float _minScale = 0.62f;
        [SerializeField] private float _maxScale = 1.15f;

        private int _portions;

        public int Portions => _portions;

        public void Configure(Transform visual)
        {
            _visual = visual;
        }

        public void SetAmount(int portions, int maxPortions)
        {
            _portions = Mathf.Max(1, portions);
            if (_visual == null)
            {
                return;
            }

            float t = Mathf.Clamp01((_portions - 1f) / Mathf.Max(1f, maxPortions - 1f));
            float horizontal = Mathf.Lerp(0.66f, _maxScale, t);
            float vertical = Mathf.Lerp(_minScale, 1.1f, t);
            _visual.localScale = new Vector3(horizontal, vertical, horizontal);
        }
    }
}
