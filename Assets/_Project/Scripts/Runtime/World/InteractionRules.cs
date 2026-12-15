using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Pure range checks for stage 1 interactions (GDD 4.6, 5, 13.2).
    /// </summary>
    public static class InteractionRules
    {
        public static float HorizontalDistance(Vector3 from, Vector3 to)
        {
            float dx = to.x - from.x;
            float dz = to.z - from.z;
            return Mathf.Sqrt((dx * dx) + (dz * dz));
        }

        public static bool IsWithinRange(float distanceMeters, float rangeMeters)
        {
            return distanceMeters <= rangeMeters;
        }

        public static bool CanPickupNugget(Vector3 playerPosition, Vector3 nuggetPosition, float pickupRadiusMeters)
        {
            return HorizontalDistance(playerPosition, nuggetPosition) <= pickupRadiusMeters;
        }

        public static bool IsNearWater(WaterArea waterArea, Vector3 playerPosition, float waterRangeMeters)
        {
            return waterArea.IsNear(playerPosition, waterRangeMeters);
        }
    }
}
