using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Scene marker for the river footprint. Used for the "near water <= 3 m" pan rule and water walking speed.
    /// </summary>
    public sealed class WaterZone : MonoBehaviour
    {
        [SerializeField] private float _centerX = 3f;
        [SerializeField] private float _centerZ = 7f;
        [SerializeField] private float _sizeX = 30f;
        [SerializeField] private float _sizeZ = 9f;

        public WaterArea Area => new WaterArea(new Vector2(_centerX, _centerZ), new Vector2(_sizeX, _sizeZ));

        public void Configure(float centerX, float centerZ, float sizeX, float sizeZ)
        {
            _centerX = centerX;
            _centerZ = centerZ;
            _sizeX = sizeX;
            _sizeZ = sizeZ;
        }
    }
}
