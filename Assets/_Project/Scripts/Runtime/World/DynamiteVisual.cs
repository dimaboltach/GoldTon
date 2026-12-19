using UnityEngine;

namespace GoldTon.World
{
    /// <summary>Visual-only dynamite charge placed by another co-op player: disappears by itself when the fuse burns out.</summary>
    public sealed class DynamiteVisual : MonoBehaviour
    {
        private float _remaining;

        public void Configure(float seconds)
        {
            _remaining = Mathf.Max(0.05f, seconds);
        }

        private void Update()
        {
            _remaining -= Time.deltaTime;
            if (_remaining <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }
}
