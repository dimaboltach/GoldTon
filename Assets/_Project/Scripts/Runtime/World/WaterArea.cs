using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Horizontal rectangle of the river surface. Distance is measured in XZ.
    /// </summary>
    public readonly struct WaterArea
    {
        public WaterArea(Vector2 center, Vector2 size)
        {
            Min = center - (size * 0.5f);
            Max = center + (size * 0.5f);
        }

        public Vector2 Min { get; }

        public Vector2 Max { get; }

        public float HorizontalDistance(Vector3 position)
        {
            var point = new Vector2(position.x, position.z);
            var clamped = new Vector2(
                Mathf.Clamp(point.x, Min.x, Max.x),
                Mathf.Clamp(point.y, Min.y, Max.y));
            return Vector2.Distance(point, clamped);
        }

        public bool ContainsXz(Vector3 position)
        {
            return position.x >= Min.x && position.x <= Max.x && position.z >= Min.y && position.z <= Max.y;
        }

        public bool IsNear(Vector3 position, float maxDistanceMeters)
        {
            return HorizontalDistance(position) <= maxDistanceMeters;
        }
    }
}
