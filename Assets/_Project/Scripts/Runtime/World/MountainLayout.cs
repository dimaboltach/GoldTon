using UnityEngine;

namespace GoldTon.World
{
    /// <summary>Authored positions of the 8 findings (artifacts) and 8 gold nuggets of the mountain.</summary>
    public static class MountainLayout
    {
        public const int ArtifactCount = 8;
        public const int NuggetCount = 8;

        // 5 findings on the floors of the hidden caves (incl. two in the heart chamber).
        private static readonly Vector3[] CaveArtifactPositions =
        {
            new Vector3(-1.7f, 1.35f, 8.2f),
            new Vector3(1.6f, 1.35f, 7.6f),
            new Vector3(1.8f, 8.85f, 10.4f),
            new Vector3(5.2f, 2.85f, 10.6f),
            new Vector3(-5.6f, 4.35f, 8.6f)
        };

        // 3 findings lie openly on the mountain slopes (x, z); their height follows the original surface.
        private static readonly Vector2[] SurfaceArtifactXZ =
        {
            new Vector2(8.5f, 4.0f),
            new Vector2(-8.0f, 10.5f),
            new Vector2(1.0f, 16.5f)
        };

        public static readonly Vector3[] NuggetPositions =
        {
            new Vector3(-4.2f, 0.22f, -3.6f),
            new Vector3(5.0f, 0.22f, -3.0f),
            new Vector3(11.2f, 0.22f, 5.2f),
            new Vector3(-11.4f, 0.22f, 8.6f),
            new Vector3(5.8f, 2.75f, 11.0f),
            new Vector3(-5.0f, 4.25f, 8.9f),
            new Vector3(-0.9f, 1.3f, 8.7f),
            new Vector3(0.9f, 1.3f, 7.4f)
        };

        public static readonly long[] NuggetGoldDg = { 60L, 80L, 100L, 120L, 100L, 120L, 150L, 200L };

        public static Vector3[] GetArtifactPositions(MountainGrid grid)
        {
            var positions = new Vector3[ArtifactCount];
            for (int i = 0; i < CaveArtifactPositions.Length; i++)
            {
                positions[i] = CaveArtifactPositions[i];
            }

            for (int i = 0; i < SurfaceArtifactXZ.Length; i++)
            {
                Vector2 xz = SurfaceArtifactXZ[i];
                float surfaceY = grid != null ? grid.GetSurfaceY(xz.x, xz.y) : 2f;
                positions[CaveArtifactPositions.Length + i] = new Vector3(xz.x, Mathf.Max(0.4f, surfaceY + 0.35f), xz.y);
            }

            return positions;
        }
    }
}
