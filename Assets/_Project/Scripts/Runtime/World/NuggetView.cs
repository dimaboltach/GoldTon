using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Pickable surface nugget. Gold is credited when the player picks it up.
    /// </summary>
    public sealed class NuggetView : MonoBehaviour
    {
        [SerializeField] private long _goldDg = 25L;

        public long GoldDg => _goldDg;

        public bool IsCollected { get; private set; }

        public void Configure(long goldDg)
        {
            _goldDg = goldDg;
        }

        public void Initialize()
        {
            IsCollected = false;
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
    }
}
