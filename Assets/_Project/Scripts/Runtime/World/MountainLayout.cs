using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Authored positions of the 8 findings (artifacts) and 8 gold nuggets of the mountain.
    /// Cave floors are derived from the cave layout of <see cref="MountainGrid"/>, so they follow the caves when the
    /// mountain grows.
    /// </summary>
    public static class MountainLayout
    {
        public const int ArtifactCount = 8;
        public const int NuggetCount = 8;

        // Five findings on the floors of the hidden caves (two in the heart chamber, one in each other cave).
        private static readonly (int CaveIndex, float Dx, float Dz)[] CaveArtifacts =
        {
            (4, -1.7f, 0.2f),
            (4, 1.6f, -0.4f),
            (1, 0.6f, -0.2f),
            (2, -0.5f, 0.3f),
            (3, 0.4f, -0.3f)
        };

        // Three findings lie openly on the mountain slopes (x, z); their height follows the original surface.
        private static readonly Vector2[] SurfaceArtifactXZ =
        {
            new Vector2(15.0f, 4.0f),
            new Vector2(-14.0f, 14.0f),
            new Vector2(1.0f, 25.0f)
        };

        // Three nuggets on the meadow around the foot of the mountain, five inside the caves.
        private static readonly Vector2[] MeadowNuggetXZ =
        {
            new Vector2(-9.5f, -17.5f),
            new Vector2(7.5f, -18.0f),
            new Vector2(27.0f, 5.5f)
        };

        private static readonly (int CaveIndex, float Dx, float Dz)[] CaveNuggets =
        {
            (4, -0.9f, 0.7f),
            (4, 0.9f, -0.6f),
            (1, 1.0f, -0.6f),
            (2, -0.8f, 0.5f),
            (3, 0.6f, 0.4f)
        };

        public static readonly long[] NuggetGoldDg = { 60L, 80L, 100L, 120L, 100L, 120L, 150L, 200L };

        private static CaveInfo FindCave(MountainGrid grid, int caveIndex)
        {
            if (grid == null)
            {
                return null;
            }

            for (int i = 0; i < grid.Caves.Length; i++)
            {
                if (grid.Caves[i].Index == caveIndex)
                {
                    return grid.Caves[i];
                }
            }

            return null;
        }

        /// <summary>Point just above the floor of a cave at the given horizontal offset from its centre.</summary>
        private static Vector3 CaveFloorPosition(MountainGrid grid, int caveIndex, float dx, float dz)
        {
            CaveInfo cave = FindCave(grid, caveIndex);
            if (cave == null)
            {
                return new Vector3(dx, 1.35f, 8f + dz);
            }

            float floorY;
            if (caveIndex == 4)
            {
                floorY = MountainGrid.ChamberFloorY;
            }
            else
            {
                float radiusSq = cave.Radius * cave.Radius;
                floorY = cave.Center.y - Mathf.Sqrt(Mathf.Max(0.05f, radiusSq - (dx * dx) - (dz * dz)));
            }

            return new Vector3(cave.Center.x + dx, floorY + 0.35f, cave.Center.z + dz);
        }

        public static Vector3[] GetArtifactPositions(MountainGrid grid)
        {
            var positions = new Vector3[ArtifactCount];
            for (int i = 0; i < CaveArtifacts.Length; i++)
            {
                var c = CaveArtifacts[i];
                positions[i] = CaveFloorPosition(grid, c.CaveIndex, c.Dx, c.Dz);
            }

            for (int i = 0; i < SurfaceArtifactXZ.Length; i++)
            {
                Vector2 xz = SurfaceArtifactXZ[i];
                float surfaceY = grid != null ? grid.GetSurfaceY(xz.x, xz.y) : 2f;
                positions[CaveArtifacts.Length + i] = new Vector3(xz.x, Mathf.Max(0.4f, surfaceY + 0.35f), xz.y);
            }

            return positions;
        }

        public static Vector3[] GetNuggetPositions(MountainGrid grid)
        {
            var positions = new Vector3[NuggetCount];
            int index = 0;
            for (int i = 0; i < MeadowNuggetXZ.Length; i++)
            {
                Vector2 xz = MeadowNuggetXZ[i];
                positions[index++] = new Vector3(xz.x, 0.22f, xz.y);
            }

            for (int i = 0; i < CaveNuggets.Length; i++)
            {
                var c = CaveNuggets[i];
                Vector3 floor = CaveFloorPosition(grid, c.CaveIndex, c.Dx, c.Dz);
                floor.y -= 0.05f;
                positions[index++] = floor;
            }

            return positions;
        }
    }
}
