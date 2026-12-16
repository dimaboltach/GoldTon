using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Authored positions of the 8 findings (artifacts) and 8 gold nuggets of the mountain. All of them are hidden
    /// inside the caves and the Heart chamber; cave floors are derived from the cave layout of <see cref="MountainGrid"/>,
    /// so they follow the caves when the mountain grows.
    /// </summary>
    public static class MountainLayout
    {
        public const int ArtifactCount = 8;
        public const int NuggetCount = 8;

        // Every finding and every nugget lies INSIDE the mountain, on the floors of the hidden caves and the Heart
        // chamber (feedback 16.12.2026: pickups must not lie openly on the meadow or the slopes). Offsets are
        // horizontal metres from the cave centre; the floor height is derived from the cave sphere.
        private static readonly (int CaveIndex, float Dx, float Dz)[] CaveArtifacts =
        {
            (4, -1.7f, 0.2f),
            (4, 1.6f, -0.4f),
            (4, 0.1f, 1.9f),
            (1, 0.6f, -0.2f),
            (1, -1.1f, 0.6f),
            (2, -0.5f, 0.3f),
            (2, 1.2f, -0.9f),
            (3, 0.4f, -0.3f)
        };

        private static readonly (int CaveIndex, float Dx, float Dz)[] CaveNuggets =
        {
            (4, -0.9f, 0.7f),
            (4, 0.9f, -0.6f),
            (4, -0.4f, -1.6f),
            (1, 1.0f, -0.6f),
            (1, -0.9f, -0.8f),
            (2, -0.8f, 0.5f),
            (2, 0.6f, 1.3f),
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

            return positions;
        }

        public static Vector3[] GetNuggetPositions(MountainGrid grid)
        {
            var positions = new Vector3[NuggetCount];
            for (int i = 0; i < CaveNuggets.Length; i++)
            {
                var c = CaveNuggets[i];
                Vector3 floor = CaveFloorPosition(grid, c.CaveIndex, c.Dx, c.Dz);
                floor.y -= 0.05f;
                positions[i] = floor;
            }

            return positions;
        }
    }
}
