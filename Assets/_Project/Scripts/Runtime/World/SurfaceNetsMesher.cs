using System.Collections.Generic;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>One section mesh: shared vertices and triangle lists per rock material (submesh = material - 1).</summary>
    public sealed class SectionMeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(512);
        public readonly List<Vector2> Uvs = new List<Vector2>(512);
        public readonly List<int>[] Submeshes = CreateSubmeshes();

        // Snow overlay geometry: only faces whose air side is open to the sky (outer mountain surface, never cave
        // interiors/tunnel walls). Separate vertices slightly offset along the face normal to avoid z-fighting.
        public readonly List<Vector3> SnowVertices = new List<Vector3>(256);
        public readonly List<int> SnowTriangles = new List<int>(384);

        public bool HasSnow => SnowTriangles.Count > 0;

        private static List<int>[] CreateSubmeshes()
        {
            // Submeshes 0..8 = rock materials 1..9, submesh 9 = surface turf skin (grass on top of the outer shell).
            var lists = new List<int>[RockCatalog.Count];
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i] = new List<int>(256);
            }

            return lists;
        }

        public bool IsEmpty
        {
            get
            {
                for (int i = 0; i < Submeshes.Length; i++)
                {
                    if (Submeshes[i].Count > 0)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }

    /// <summary>
    /// Surface Nets mesher: turns the voxel mountain into an organic faceted surface (no cubes!).
    /// One vertex per mixed cube (average of edge crossings + deterministic jitter for a chiselled rock look),
    /// one flat-shaded quad per sign-changing lattice edge, grouped into submeshes by the material of the solid voxel.
    /// Works per section (8 x 8 x 8 voxels) with a one-voxel border, so rebuilt sections match their neighbours seamlessly.
    /// </summary>
    public static class SurfaceNetsMesher
    {
        private const int S = MountainGrid.SectionSize;
        private const int C = S + 2; // cube indices x0-1 .. x0+S

        /// <summary>
        /// Metres per texture repeat. A section is 8 voxels = 4 m, so every projection axis shifts by exactly
        /// two repeats between neighbouring sections and the rock texture stays seamless across section borders.
        /// </summary>
        public const float TextureTileMeters = 2.0f;

        /// <summary>
        /// Sections whose meshes depend on the changed voxels [minVoxel..maxVoxel]. A voxel belongs to the cubes
        /// v-1 and v, and a section owns cubes [s*8-1 .. s*8+8]; neighbours on both sides must be rebuilt too,
        /// otherwise a dig at a section border leaves stale faces hanging in the hole.
        /// </summary>
        public static void SectionSpanForVoxels(int minVoxel, int maxVoxel, int sectionCount, out int first, out int last)
        {
            first = Mathf.Clamp(Mathf.FloorToInt((minVoxel - 2) / (float)S), 0, sectionCount - 1);
            last = Mathf.Clamp(Mathf.FloorToInt((maxVoxel + 1) / (float)S), 0, sectionCount - 1);
        }

        // Reused scratch buffer for cube positions: avoids allocating a 1000-element array on every rebuilt section
        // (the mesher runs on the main thread every time the player digs).
        private static readonly Vector3[] ScratchPositions = new Vector3[C * C * C];

        public static SectionMeshData Build(MountainGrid grid, int sectionX, int sectionY, int sectionZ)
        {
            return BuildInto(grid, sectionX, sectionY, sectionZ, new SectionMeshData());
        }

        /// <summary>Rebuilds a section into an existing data object (clears and reuses its lists: zero GC churn while digging).</summary>
        public static SectionMeshData BuildInto(MountainGrid grid, int sectionX, int sectionY, int sectionZ, SectionMeshData data)
        {
            int x0 = sectionX * S;
            int y0 = sectionY * S;
            int z0 = sectionZ * S;
            data.Vertices.Clear();
            data.Uvs.Clear();
            for (int i = 0; i < data.Submeshes.Length; i++)
            {
                data.Submeshes[i].Clear();
            }

            data.SnowVertices.Clear();
            data.SnowTriangles.Clear();

            Vector3[] positions = ScratchPositions;
            for (int ci = 0; ci < C; ci++)
            {
                for (int cj = 0; cj < C; cj++)
                {
                    for (int ck = 0; ck < C; ck++)
                    {
                        if (TryCubeVertex(grid, x0 - 1 + ci, y0 - 1 + cj, z0 - 1 + ck, x0, y0, z0, out Vector3 local))
                        {
                            int cell = ci + (C * (cj + (C * ck)));
                            positions[cell] = local;
                        }
                    }
                }
            }

            // X edges: between samples (i,j,k) and (i+1,j,k); the four cubes sharing the edge are (i, j-1..j, k-1..k).
            for (int i = x0 - 1; i <= x0 + S; i++)
            {
                for (int j = y0; j <= y0 + S; j++)
                {
                    for (int k = z0; k <= z0 + S; k++)
                    {
                        bool s0 = grid.IsSolid(i, j, k);
                        if (s0 == grid.IsSolid(i + 1, j, k))
                        {
                            continue;
                        }

                        int material = s0 ? (int)grid.GetMaterial(i, j, k) : (int)grid.GetMaterial(i + 1, j, k);
                        if (material <= 0)
                        {
                            continue;
                        }

                        // Cube indices relative to the cache: (ci, cj, ck) = (i-(x0-1), j-(y0-1), k-(z0-1)).
                        int ci = i - (x0 - 1);
                        int cjLow = j - y0;
                        int ckLow = k - z0;
                        Vector3 p0 = CubeAt(positions, ci, cjLow, ckLow);
                        Vector3 p1 = CubeAt(positions, ci, cjLow + 1, ckLow);
                        Vector3 p2 = CubeAt(positions, ci, cjLow + 1, ckLow + 1);
                        Vector3 p3 = CubeAt(positions, ci, cjLow, ckLow + 1);
                        int effMat = FaceMaterial(grid, s0 ? i : i + 1, j, k, material, s0 ? Vector3.right : Vector3.left);
                        bool snow = IsOpenToSky(grid, s0 ? i + 1 : i, j, k);
                        AddQuad(data, p0, p1, p2, p3, s0 ? Vector3.right : Vector3.left, effMat, snow);
                    }
                }
            }

            // Y edges: between (i,j,k) and (i,j+1,k); cubes (i-1..i, j, k-1..k).
            for (int j = y0 - 1; j <= y0 + S; j++)
            {
                for (int i = x0; i <= x0 + S; i++)
                {
                    for (int k = z0; k <= z0 + S; k++)
                    {
                        bool s0 = grid.IsSolid(i, j, k);
                        if (s0 == grid.IsSolid(i, j + 1, k))
                        {
                            continue;
                        }

                        int material = s0 ? (int)grid.GetMaterial(i, j, k) : (int)grid.GetMaterial(i, j + 1, k);
                        if (material <= 0)
                        {
                            continue;
                        }

                        int cj = j - (y0 - 1);
                        Vector3 p0 = CubeAt(positions, i - 1 - (x0 - 1), cj, k - 1 - (z0 - 1));
                        Vector3 p1 = CubeAt(positions, i - (x0 - 1), cj, k - 1 - (z0 - 1));
                        Vector3 p2 = CubeAt(positions, i - (x0 - 1), cj, k - (z0 - 1));
                        Vector3 p3 = CubeAt(positions, i - 1 - (x0 - 1), cj, k - (z0 - 1));
                        int effMat = FaceMaterial(grid, i, s0 ? j : j + 1, k, material, s0 ? Vector3.up : Vector3.down);
                        bool snow = IsOpenToSky(grid, i, s0 ? j + 1 : j, k);
                        AddQuad(data, p0, p1, p2, p3, s0 ? Vector3.up : Vector3.down, effMat, snow);
                    }
                }
            }

            // Z edges: between (i,j,k) and (i,j,k+1); cubes (i-1..i, j-1..j, k).
            for (int k = z0 - 1; k <= z0 + S; k++)
            {
                for (int i = x0; i <= x0 + S; i++)
                {
                    for (int j = y0; j <= y0 + S; j++)
                    {
                        bool s0 = grid.IsSolid(i, j, k);
                        if (s0 == grid.IsSolid(i, j, k + 1))
                        {
                            continue;
                        }

                        int material = s0 ? (int)grid.GetMaterial(i, j, k) : (int)grid.GetMaterial(i, j, k + 1);
                        if (material <= 0)
                        {
                            continue;
                        }

                        int ck = k - (z0 - 1);
                        int iLow = i - 1 - (x0 - 1);
                        int jLow = j - 1 - (y0 - 1);
                        int iHigh = i - (x0 - 1);
                        int jHigh = j - (y0 - 1);
                        Vector3 p0 = CubeAt(positions, iLow, jLow, ck);
                        Vector3 p1 = CubeAt(positions, iHigh, jLow, ck);
                        Vector3 p2 = CubeAt(positions, iHigh, jHigh, ck);
                        Vector3 p3 = CubeAt(positions, iLow, jHigh, ck);
                        int effMat = FaceMaterial(grid, i, j, s0 ? k : k + 1, material, s0 ? Vector3.forward : Vector3.back);
                        bool snow = IsOpenToSky(grid, i, j, s0 ? k + 1 : k);
                        AddQuad(data, p0, p1, p2, p3, s0 ? Vector3.forward : Vector3.back, effMat, snow);
                    }
                }
            }

            return data;
        }

        /// <summary>
        /// Presentation skin for the outer shell (feedback 17.12.2026: the mountain looked like a bare brown heap):
        /// upward-facing faces of the topmost soft rock layer (soil / sandstone / clay, depth < 0.6 m) turn into turf —
        /// a separate "grass" submesh (index RockCatalog.Count - 1) — broken by noise patches, altitude and bare spots.
        /// Steep side faces and everything deeper keep the real rock/soil material, so digging immediately exposes
        /// ordinary strata again. Ore veins, crystals and the Heart are never skinned.
        /// </summary>
        private static int FaceMaterial(MountainGrid grid, int vx, int vy, int vz, int rockMaterial, Vector3 desiredNormal)
        {
            if (rockMaterial <= 0 || rockMaterial > (int)RockMaterial.Clay)
            {
                return rockMaterial;
            }

            // Two topmost voxel layers (depths ~0.25 m and ~0.75 m of the 0.5 m grid) form the visual shell.
            if (grid.GetVoxelDepthMeters(vx, vy, vz) > 1.15f)
            {
                return rockMaterial;
            }

            // Coherent two-zone mountain look (feedback 17.12.2026): a lush green turf belt climbs the lower slopes
            // up to an irregular boundary (~14-16 m, wobbling with large low-frequency noise), above it the summit is
            // bare grey craggy rock (granite / shale patches and strata bands) — no per-voxel confetti. Steep step
            // faces in the green belt show plain dark soil under the turf, rock cliffs above show grey strata.
            Vector3 center = MountainGrid.VoxelCenter(vx, vy, vz);
            // Gradual alpine transition scaled for the ~68 m massif: a broad green turf belt climbs the lower slopes
            // (with seed-animated bays up to ~36 m), then a mixed rocky belt resolves into bare granite / shale
            // crags and grassy islands high on the mountain.
            float broad = MountainGrid.SurfaceNoise((center.x * 0.026f) + 4.3f, (center.z * 0.026f) + 1.7f, grid.Seed + 77);
            float mid = MountainGrid.SurfaceNoise((center.x * 0.075f) + 11.1f, (center.z * 0.075f) + 5.3f, grid.Seed + 78);
            float fine = MountainGrid.SurfaceNoise((center.x * 0.15f) + 9.1f, (center.z * 0.15f) + 6.2f, grid.Seed + 79);
            float grassLine = 25.0f + ((broad - 0.5f) * 24.0f) + ((mid - 0.5f) * 9.0f);
            float zone = center.y - grassLine;
            bool grassy;
            if (zone < -8.0f)
            {
                grassy = true;
            }
            else if (zone > 11.0f)
            {
                grassy = false;
            }
            else
            {
                float blend = Mathf.InverseLerp(-8.0f, 11.0f, zone);
                float patch = (mid * 0.55f) + (fine * 0.45f);
                float rockChance = (blend * 0.9f) + ((patch - 0.5f) * 1.15f) + (desiredNormal.y >= 0.5f ? -0.10f : 0.10f);
                grassy = rockChance < 0.5f;
            }

            if (grassy)
            {
                // Turf covers both ledges and step risers: flat-shaded facets read as a lush green slope.
                return RockCatalog.Count; // turf skin submesh
            }

            if (desiredNormal.y >= 0.5f)
            {
                float band = MountainGrid.SurfaceNoise((center.x * 0.05f) + 2.1f, (center.z * 0.05f) + 7.9f, grid.Seed + 81);
                return (band > 0.44f || center.y > 54.0f) ? (int)RockMaterial.Granite : (int)RockMaterial.Shale;
            }

            float strata = MountainGrid.SurfaceNoise((center.y * 0.32f) + 3.3f, ((center.x + center.z) * 0.035f) + 8.1f, grid.Seed + 83);
            return strata > 0.48f ? (int)RockMaterial.Granite : (int)RockMaterial.Shale;
        }

        private static Vector3 CubeAt(Vector3[] positions, int ci, int cj, int ck)
        {
            return positions[ci + (C * (cj + (C * ck)))];
        }

        private static bool TryCubeVertex(MountainGrid grid, int i, int j, int k, int sectionX0, int sectionY0, int sectionZ0, out Vector3 local)
        {
            local = Vector3.zero;
            int mask = 0;
            for (int bit = 0; bit < 8; bit++)
            {
                int dx = bit & 1;
                int dy = (bit >> 1) & 1;
                int dz = (bit >> 2) & 1;
                if (grid.IsSolid(i + dx, j + dy, k + dz))
                {
                    mask |= 1 << bit;
                }
            }

            if (mask == 0 || mask == 0xFF)
            {
                return false;
            }

            // Average all sign-changing edge midpoints of the cube.
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                int bit = 1 << axis;
                for (int corner = 0; corner < 8; corner++)
                {
                    if ((corner & bit) != 0)
                    {
                        continue;
                    }

                    int other = corner | bit;
                    if (((mask >> corner) & 1) == ((mask >> other) & 1))
                    {
                        continue;
                    }

                    Vector3 a = new Vector3(i + (corner & 1), j + ((corner >> 1) & 1), k + ((corner >> 2) & 1));
                    Vector3 b = new Vector3(i + (other & 1), j + ((other >> 1) & 1), k + ((other >> 2) & 1));
                    sum += (a + b) * 0.5f;
                    count++;
                }
            }

            Vector3 vertex = sum / Mathf.Max(1, count);
            // Deterministic chisel jitter keeps the surface irregular instead of grid-aligned.
            float jx = (MountainGrid.Hash01(i, j, k, 901) - 0.5f) * 0.30f;
            float jy = (MountainGrid.Hash01(i, j, k, 902) - 0.5f) * 0.30f;
            float jz = (MountainGrid.Hash01(i, j, k, 903) - 0.5f) * 0.30f;
            // Cube index (i, j, k) covers voxels i..i+1; positions are returned relative to the section origin.
            local = new Vector3(
                (vertex.x + jx - sectionX0) * MountainGrid.VoxelSize,
                (vertex.y + jy - sectionY0) * MountainGrid.VoxelSize,
                (vertex.z + jz - sectionZ0) * MountainGrid.VoxelSize);
            return true;
        }

        /// <summary>
        /// True when the air voxel has no solid voxel above it in its column (open to the sky). Outer mountain faces
        /// qualify; cave/tunnel air has mountain rock overhead, so interior walls never receive snow.
        /// </summary>
        private static bool IsOpenToSky(MountainGrid grid, int x, int y, int z)
        {
            for (int yy = y + 1; yy < MountainGrid.NY; yy++)
            {
                if (grid.IsSolid(x, yy, z))
                {
                    return false;
                }
            }

            return true;
        }

        private static void AddQuad(SectionMeshData data, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredNormal, int material, bool snow = false)
        {
            Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0);
            int baseIndex = data.Vertices.Count;
            data.Vertices.Add(p0);
            data.Vertices.Add(p1);
            data.Vertices.Add(p2);
            data.Vertices.Add(p3);
            // Planar projection along the dominant axis of the face normal, in metres / tile size.
            float ax = Mathf.Abs(desiredNormal.x);
            float ay = Mathf.Abs(desiredNormal.y);
            float az = Mathf.Abs(desiredNormal.z);
            data.Uvs.Add(ProjectUv(p0, ax, ay, az));
            data.Uvs.Add(ProjectUv(p1, ax, ay, az));
            data.Uvs.Add(ProjectUv(p2, ax, ay, az));
            data.Uvs.Add(ProjectUv(p3, ax, ay, az));
            bool flip = Vector3.Dot(normal, desiredNormal) < 0f;
            List<int> triangles = data.Submeshes[material - 1];
            if (flip)
            {
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 1);
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 3);
                triangles.Add(baseIndex + 2);
            }
            else
            {
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 1);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 3);
            }

            if (snow)
            {
                Vector3 offset = desiredNormal.normalized * 0.045f;
                int snowBase = data.SnowVertices.Count;
                data.SnowVertices.Add(p0 + offset);
                data.SnowVertices.Add(p1 + offset);
                data.SnowVertices.Add(p2 + offset);
                data.SnowVertices.Add(p3 + offset);
                if (flip)
                {
                    data.SnowTriangles.Add(snowBase);
                    data.SnowTriangles.Add(snowBase + 2);
                    data.SnowTriangles.Add(snowBase + 1);
                    data.SnowTriangles.Add(snowBase);
                    data.SnowTriangles.Add(snowBase + 3);
                    data.SnowTriangles.Add(snowBase + 2);
                }
                else
                {
                    data.SnowTriangles.Add(snowBase);
                    data.SnowTriangles.Add(snowBase + 1);
                    data.SnowTriangles.Add(snowBase + 2);
                    data.SnowTriangles.Add(snowBase);
                    data.SnowTriangles.Add(snowBase + 2);
                    data.SnowTriangles.Add(snowBase + 3);
                }
            }
        }

        private static Vector2 ProjectUv(Vector3 p, float ax, float ay, float az)
        {
            float inv = 1f / TextureTileMeters;
            if (ay >= ax && ay >= az)
            {
                return new Vector2(p.x * inv, p.z * inv);
            }

            if (ax >= az)
            {
                return new Vector2(p.z * inv, p.y * inv);
            }

            return new Vector2(p.x * inv, p.y * inv);
        }

        /// <summary>Small irregular low-poly rock chunk for falling debris (12-vertex icosahedron, 20 flat faces).</summary>
        public static Mesh CreateDebrisRockMesh(int variant, float radius)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] corners =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            for (int i = 0; i < corners.Length; i++)
            {
                float scale = (0.72f + (0.5f * MountainGrid.Hash01(i, variant, 17, 55))) * radius;
                Vector3 dir = corners[i].normalized;
                corners[i] = new Vector3(dir.x * scale, dir.y * scale * 0.82f, dir.z * scale);
            }

            var vertices = new Vector3[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = corners[faces[i]];
                triangles[i] = i;
            }

            var mesh = new Mesh { name = "DebrisRock_" + variant };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
