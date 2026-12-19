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
            (4, -2.2f, -1.2f),
            (4, 2.2f, -1.2f),
            (5, -2.6f, 1.4f),
            (1, 0.6f, -0.2f),
            (1, -1.1f, 0.6f),
            (2, -0.5f, 0.3f),
            (2, 1.2f, -0.9f),
            (3, 0.4f, -0.3f)
        };

        private static readonly (int CaveIndex, float Dx, float Dz)[] CaveNuggets =
        {
            (4, 0.0f, 2.5f),
            (4, 2.0f, 1.6f),
            (5, 2.4f, -1.8f),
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

        /// <summary>
        /// Top surface of the highest solid voxel directly under the given cave column (the real voxel floor, not the
        /// analytic sphere bottom): pickups rest ON the cave floor instead of hovering above the stepped voxels.
        /// </summary>
        private static Vector3 CaveFloorPosition(MountainGrid grid, int caveIndex, float dx, float dz)
        {
            CaveInfo cave = FindCave(grid, caveIndex);
            if (cave == null)
            {
                return new Vector3(dx, 1.01f, 8f + dz);
            }

            float x = cave.Center.x + dx;
            float z = cave.Center.z + dz;
            float radiusSq = cave.Radius * cave.Radius;
            float analytic = caveIndex == 4
                ? MountainGrid.ChamberFloorY
                : caveIndex == 5
                    ? MountainGrid.HallFloorY
                    : cave.Center.y - Mathf.Sqrt(Mathf.Max(0.05f, radiusSq - (dx * dx) - (dz * dz)));
            // Start a bit above the analytic sphere bottom (inside the cave air — never inside the Heart core) and
            // scan down to the highest solid voxel directly below: its top is the real stepped cave floor.
            MountainGrid.WorldToVoxel(new Vector3(x, analytic + 0.9f, z), out int vx, out int startY, out int vz);
            startY = Mathf.Clamp(startY, 0, MountainGrid.NY - 1);
            for (int y = startY; y >= 0; y--)
            {
                if (grid.IsSolid(vx, y, vz))
                {
                    float floorTop = MountainGrid.VoxelBaseY(y + 1);
                    return new Vector3(x, floorTop + 0.01f, z);
                }
            }

            return new Vector3(x, analytic + 0.01f, z);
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
                positions[i] = CaveFloorPosition(grid, c.CaveIndex, c.Dx, c.Dz);
            }

            return positions;
        }
    }
}
