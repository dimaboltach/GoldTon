using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Placeable wooden ladder (4 m). Its root sits at the base on the wall, local up is the climb direction and
    /// local forward (transform.forward) is the outward normal away from the wall. FirstPersonWalker climbs it by
    /// walking into it; ladders have no colliders, so they never block digging raycasts or movement.
    /// </summary>
    public sealed class LadderView : MonoBehaviour
    {
        [SerializeField] private float _height = 4f;
        [SerializeField] private float _width = 0.62f;

        public float Height => _height;
        public float Width => _width;
        public Vector3 BasePosition => transform.position;
        public Vector3 OutwardNormal => transform.forward;
        public Vector3 TopPosition => transform.position + (Vector3.up * _height);

        public void Configure(float height, float width)
        {
            _height = Mathf.Max(1f, height);
            _width = Mathf.Max(0.3f, width);
        }

        /// <summary>World point in the ladder's local space (x across, y up from the base, z outward from the wall).</summary>
        public Vector3 ToLocal(Vector3 worldPoint)
        {
            return transform.InverseTransformPoint(worldPoint);
        }

        /// <summary>True when the feet point is inside the climb volume in front of the rungs.</summary>
        public bool Contains(Vector3 worldFeet, float lateralMargin = 0.38f, float frontMargin = 0.95f)
        {
            Vector3 local = ToLocal(worldFeet);
            return local.y >= -0.25f
                && local.y <= _height + 0.45f
                && local.z >= -0.25f
                && local.z <= frontMargin
                && Mathf.Abs(local.x) <= (_width * 0.5f) + lateralMargin;
        }
    }
}
