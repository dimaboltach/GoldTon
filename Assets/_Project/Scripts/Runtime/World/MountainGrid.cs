using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>Rock types of the mountain. Values are stored in the voxel array and in save snapshots.</summary>
    public enum RockMaterial : byte
    {
        Air = 0,
        Soil = 1,
        Sandstone = 2,
        Clay = 3,
        Shale = 4,
        Granite = 5,
        Basalt = 6,
        GoldVein = 7,
        Crystal = 8,
        HeartGold = 9
    }

    public readonly struct RockSpec
    {
        public RockSpec(string name, float hardness, int goldMinDg, int goldMaxDg)
        {
            Name = name;
            Hardness = hardness;
            GoldMinDg = goldMinDg;
            GoldMaxDg = goldMaxDg;
        }

        public string Name { get; }

        /// <summary>Relative resistance: tool power / hardness scales the carved radius (and never below a chip).</summary>
        public float Hardness { get; }

        public int GoldMinDg { get; }

        public int GoldMaxDg { get; }
    }

    public static class RockCatalog
    {
        public const int Count = 10;

        private static readonly RockSpec[] Specs =
        {
            // Gold per voxel (dg; 10 dg = 1 g): loose surface strata pay pennies, deep rock and veins pay well,
            // the Heart is the jackpot. The enlarged mountain holds plenty of gold for all upgrades and free play.
            new RockSpec("Воздух", 0f, 0, 0),
            new RockSpec("Почва", 1.0f, 1, 2),
            new RockSpec("Песчаник", 1.6f, 2, 3),
            new RockSpec("Глина", 2.2f, 3, 6),
            new RockSpec("Сланец", 3.2f, 7, 11),
            new RockSpec("Гранит", 5.0f, 12, 20),
            new RockSpec("Базальт", 7.0f, 24, 36),
            new RockSpec("Золотая жила", 4.5f, 60, 130),
            new RockSpec("Кристалл", 5.5f, 90, 180),
            new RockSpec("Сердце горы", 11.0f, 800, 800)
        };

        public static RockSpec Get(RockMaterial material)
        {
            return Specs[(int)material];
        }

        public static string NameOf(int material)
        {
            return material >= 0 && material < Specs.Length ? Specs[material].Name : "Порода";
        }

        /// <summary>Granular rock that flows down into open cells (loose topsoil).</summary>
        public static bool IsSoft(RockMaterial material)
        {
            return material == RockMaterial.Soil;
        }

        public static bool IsOre(RockMaterial material)
        {
            return material == RockMaterial.GoldVein || material == RockMaterial.Crystal || material == RockMaterial.HeartGold;
        }
    }

    public sealed class CaveInfo
    {
        public int Index;
        public string Name;
        public Vector3 Center;
        public float Radius;
    }

    /// <summary>Outcome of one dig / explosion applied to the mountain.</summary>
    public sealed class DigResult
    {
        public int RemovedVoxels;
        public int FirstMaterial = -1;
        public int SoilVoxels;
        public int RockVoxels;
        public int VeinVoxels;
        public long GoldDg;
        public int CrystalVoxels;
        public int HeartVoxels;
        public bool HeartBroken;
        public int NewlyOpenedCaveMask;
        public int CollapsedVoxels;
        public long CollapsedGoldDg;
        public Vector3 CollapseCenter;
        public float DeepestDepthMeters;
        public bool NewDepthRecord;
        public int DeepestMaterial = -1;
        public Vector3Int DirtyMin = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
        public Vector3Int DirtyMax = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);

        public bool AnyChange => RemovedVoxels > 0 || CollapsedVoxels > 0;
    }

    /// <summary>
    /// Deterministic (per seed) voxel mountain (160 x 220 x 160 voxels of 0.5 m = 80 x 110 x 80 m cell, with the
    /// lower 40 m below the meadow so the player can tunnel under the massif as well; v2.30).
    /// Generation is seed-driven: the silhouette, shoulder ridges, gold veins, crystal geodes and the three hidden
    /// caves all change with the seed, while the Heart chamber and the deep «Кристальный зал» stay anchored beneath
    /// the summit. Pure data + rules: strata, sphere digging with hardness scaling, soft rock settling, structural
    /// collapse, a hidden underground crystal hall and a compact compressed RLE snapshot for saves / co-op.
    /// </summary>
    public sealed class MountainGrid
    {
        public const int DefaultSeed = 7401;
        public const int NX = 160;
        public const int UndergroundVoxels = 80;
        public const int NY = 220;
        /// <summary>v2.30: columns whose original top is just the flat meadow cap (≤ 0.75 m) are outside the real
        /// mountain foot and cannot be dug; the massif itself can be mined all the way down to its bedrock.</summary>
        public const float MinMountainSurfaceY = 0.75f;
        public const int NZ = 160;
        public const int SectionSize = 8;
        public const float VoxelSize = 0.5f;
        public static readonly Vector3 Origin = new Vector3(-40f, -UndergroundVoxels * VoxelSize, -18f);
        public static readonly Vector3 MountainCenter = new Vector3(0f, 0f, 22f);
        public const float BaseRadius = 35.0f;
        public const float MaxHeight = 68f;
        public static readonly Vector3 HeartCenter = new Vector3(0f, 6.2f, 22f);
        public const float HeartRadius = 1.3f;
        public const float ChamberFloorY = 2.0f;

        // Deep «Кристальный зал» (v2.28): a huge crystal hall hidden below the meadow under the Heart chamber.
        public const float HallRadius = 8.6f;
        public const float HallFloorY = -16.0f;
        public const float HallDomeBaseY = -6.0f;
        public const float HallCeilingY = -1.0f;
        public const int GeodeCountMin = 16;
        public const int GeodeCountMax = 20;

        public const int SectionsX = (NX + SectionSize - 1) / SectionSize;
        public const int SectionsY = (NY + SectionSize - 1) / SectionSize;
        public const int SectionsZ = (NZ + SectionSize - 1) / SectionSize;

        private static readonly Vector3 ChamberCenter = new Vector3(0f, 5.0f, 22f);
        private static readonly byte[] SnapshotMagic = { (byte)'G', (byte)'T', (byte)'R', (byte)'1' };

        private readonly struct CaveShape
        {
            public CaveShape(int caveIndex, Vector3 a, Vector3 b, float radiusA, float radiusB)
            {
                CaveIndex = caveIndex;
                A = a;
                B = b;
                Ra = radiusA;
                Rb = radiusB;
            }

            public int CaveIndex { get; }
            public Vector3 A { get; }
            public Vector3 B { get; }
            public float Ra { get; }
            public float Rb { get; }

            /// <summary>The one spherical hall shape (its floor / dome / ceiling are clamped analytically).</summary>
            public bool IsHallSphere => CaveIndex == 5 && (A - B).sqrMagnitude < 0.0001f;
        }

        private readonly byte[] _materials = new byte[NX * NY * NZ];
        private readonly byte[] _caveMask = new byte[NX * NY * NZ];
        private readonly float[] _surfaceY = new float[NX * NZ];
        private readonly int[] _visit;
        private readonly int[] _queue = new int[NX * NY * NZ];

        public MountainGrid(int seed = DefaultSeed)
        {
            Seed = seed;
            _visit = new int[NX * NY * NZ];

            // Caves 1-3 shift and vary in size from seed to seed; the Heart chamber and the deep crystal hall under
            // it stay fixed landmarks so the story and the underground treasure chamber are always reachable.
            float c1x = MountainCenter.x + 4.8f + SeededRange(seed, 1, -2.4f, 2.4f);
            float c1y = 36.2f + SeededRange(seed, 2, -1.4f, 1.6f);
            float c1z = MountainCenter.z + 2.2f + SeededRange(seed, 3, -2.2f, 2.2f);
            float c1r = 4.6f + SeededRange(seed, 4, -0.2f, 0.35f);

            float c2x = MountainCenter.x + 13.6f + SeededRange(seed, 5, -2.0f, 2.0f);
            float c2y = 16.0f + SeededRange(seed, 6, -1.2f, 1.4f);
            float c2z = MountainCenter.z + 2.4f + SeededRange(seed, 7, -2.0f, 2.0f);
            float c2r = 5.1f + SeededRange(seed, 8, -0.25f, 0.35f);

            float c3x = MountainCenter.x - 13.4f + SeededRange(seed, 9, -2.2f, 2.2f);
            float c3y = 22.0f + SeededRange(seed, 10, -1.3f, 1.4f);
            float c3z = MountainCenter.z + 1.6f + SeededRange(seed, 11, -2.2f, 2.2f);
            float c3r = 5.0f + SeededRange(seed, 12, -0.25f, 0.35f);

            Caves = new[]
            {
                new CaveInfo { Index = 1, Name = "Верхняя пещера", Center = new Vector3(c1x, c1y, c1z), Radius = c1r },
                new CaveInfo { Index = 2, Name = "Нижний грот", Center = new Vector3(c2x, c2y, c2z), Radius = c2r },
                new CaveInfo { Index = 3, Name = "Старая выработка", Center = new Vector3(c3x, c3y, c3z), Radius = c3r },
                new CaveInfo { Index = 4, Name = "Сердце горы", Center = ChamberCenter, Radius = 4.8f },
                new CaveInfo { Index = 5, Name = "Кристальный зал", Center = new Vector3(0f, -9.0f, 22f), Radius = HallRadius }
            };
            Generate();
        }

        public int Seed { get; }

        public CaveInfo[] Caves { get; }

        public int OpenedCaveMask { get; private set; }

        public bool HeartBroken { get; private set; }

        public int BlocksBroken { get; private set; }

        public int VeinVoxelsBroken { get; private set; }

        public int CrystalVoxelsBroken { get; private set; }

        public float DeepestDepthMeters { get; private set; }

        public int DeepestMaterial { get; private set; } = -1;

        public long InitialGoldDg { get; private set; }

        public int[] InitialCounts { get; private set; } = new int[RockCatalog.Count];

        /// <summary>Number of crystal geodes generated for this seed (diagnostics / randomization tests).</summary>
        public int GeodeCount { get; private set; }

        /// <summary>Fresh unpredictable seed for a new game (saves persist the seed so a loaded mountain is identical).</summary>
        public static int RollNewSeed(int avoid = 0)
        {
            unchecked
            {
                int seed = (Guid.NewGuid().GetHashCode() & 0x3FFFFFFF) + 1000;
                if (seed == avoid || seed == DefaultSeed)
                {
                    seed += 7919;
                }

                return seed;
            }
        }

        private static float SeededRange(int seed, int tag, float min, float max)
        {
            return Mathf.Lerp(min, max, Hash01(seed, tag, 7919, 104729));
        }

        public static int Index(int x, int y, int z)
        {
            return x + (NX * (z + (NZ * y)));
        }

        public static float VoxelBaseY(int y)
        {
            return Origin.y + (y * VoxelSize);
        }

        public static Vector3 VoxelCenter(int x, int y, int z)
        {
            return new Vector3(
                Origin.x + ((x + 0.5f) * VoxelSize),
                Origin.y + ((y + 0.5f) * VoxelSize),
                Origin.z + ((z + 0.5f) * VoxelSize));
        }

        public static bool InBounds(int x, int y, int z)
        {
            return x >= 0 && x < NX && y >= 0 && y < NY && z >= 0 && z < NZ;
        }

        public static void WorldToVoxel(Vector3 world, out int x, out int y, out int z)
        {
            x = Mathf.FloorToInt((world.x - Origin.x) / VoxelSize);
            y = Mathf.FloorToInt((world.y - Origin.y) / VoxelSize);
            z = Mathf.FloorToInt((world.z - Origin.z) / VoxelSize);
        }

        public RockMaterial GetMaterial(int x, int y, int z)
        {
            return InBounds(x, y, z) ? (RockMaterial)_materials[Index(x, y, z)] : RockMaterial.Air;
        }

        public bool IsSolid(int x, int y, int z)
        {
            return InBounds(x, y, z) && _materials[Index(x, y, z)] != 0;
        }

        public bool IsSolidWorld(Vector3 world)
        {
            WorldToVoxel(world, out int x, out int y, out int z);
            return IsSolid(x, y, z);
        }

        /// <summary>v2.30: whether the column belongs to the real mountain massif (as opposed to the flat meadow
        /// apron around it). Flat ground columns are protected from digging.</summary>
        public bool IsMountainFootprint(float worldX, float worldZ)
        {
            return GetSurfaceY(worldX, worldZ) > MinMountainSurfaceY;
        }

        /// <summary>Original top surface height of the column (world y; 0 on the flat ground cap outside the foot).</summary>
        public float GetSurfaceY(float worldX, float worldZ)
        {
            int x = Mathf.FloorToInt((worldX - Origin.x) / VoxelSize);
            int z = Mathf.FloorToInt((worldZ - Origin.z) / VoxelSize);
            if (x < 0 || x >= NX || z < 0 || z >= NZ)
            {
                return 0f;
            }

            return _surfaceY[x + (NX * z)];
        }

        public int GetCaveIndexAt(int x, int y, int z)
        {
            return InBounds(x, y, z) ? _caveMask[Index(x, y, z)] : 0;
        }

        /// <summary>Deterministic gold content (dg) of a solid voxel.</summary>
        public long VoxelGoldDg(int x, int y, int z)
        {
            RockMaterial material = GetMaterial(x, y, z);
            if (material == RockMaterial.Air)
            {
                return 0L;
            }

            RockSpec spec = RockCatalog.Get(material);
            if (spec.GoldMaxDg <= spec.GoldMinDg)
            {
                return spec.GoldMinDg;
            }

            float frac = Hash01(x, y, z, Seed + 131);
            int value = spec.GoldMinDg + Mathf.FloorToInt(frac * (spec.GoldMaxDg - spec.GoldMinDg + 1));
            return Mathf.Clamp(value, spec.GoldMinDg, spec.GoldMaxDg);
        }

        public int CountMaterial(RockMaterial material)
        {
            byte value = (byte)material;
            int count = 0;
            for (int i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] == value)
                {
                    count++;
                }
            }

            return count;
        }

        public int CountSolid()
        {
            int count = 0;
            for (int i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] != 0)
                {
                    count++;
                }
            }

            return count;
        }

        public long ComputeRemainingGoldDg()
        {
            long total = 0L;
            for (int y = 0; y < NY; y++)
            {
                for (int z = 0; z < NZ; z++)
                {
                    for (int x = 0; x < NX; x++)
                    {
                        if (_materials[Index(x, y, z)] != 0)
                        {
                            total += VoxelGoldDg(x, y, z);
                        }
                    }
                }
            }

            return total;
        }

        /// <summary>Depth (metres) over which the strata reach their maximum extra hardness.</summary>
        public const float DepthHardnessSpanMeters = 26f;
        /// <summary>Extra hardness factor at full depth: rock 26+ m below the original surface is 1.9x tougher.</summary>
        public const float DepthHardnessBonus = 0.9f;

        /// <summary>Hardness multiplier by depth below the original surface: soft skin at the top, tough rock deep down.</summary>
        public static float DepthHardnessMultiplier(float depthMeters)
        {
            return 1f + (Mathf.Clamp01(Mathf.Max(0f, depthMeters) / DepthHardnessSpanMeters) * DepthHardnessBonus);
        }

        /// <summary>
        /// Effective hardness of a rock type at a given depth. Only the strata (soil..basalt) harden with depth;
        /// ore veins, crystals and the Heart keep their own tuned hardness so the tool niches stay intact.
        /// </summary>
        public static float EffectiveHardness(RockMaterial material, float depthMeters)
        {
            float baseHardness = Mathf.Max(0.2f, RockCatalog.Get(material).Hardness);
            if (material >= RockMaterial.GoldVein)
            {
                return baseHardness;
            }

            return baseHardness * DepthHardnessMultiplier(depthMeters);
        }

        /// <summary>Depth of a voxel below the original surface (metres).</summary>
        public float GetVoxelDepthMeters(int x, int y, int z)
        {
            if (x < 0 || x >= NX || z < 0 || z >= NZ)
            {
                return 0f;
            }

            float worldY = Origin.y + ((y + 0.5f) * VoxelSize);
            return _surfaceY[x + (NX * z)] - worldY;
        }

        /// <summary>Effective hardness of the voxel at (x, y, z), including its depth below the original surface.</summary>
        public float GetEffectiveHardness(int x, int y, int z)
        {
            RockMaterial material = GetMaterial(x, y, z);
            if (material == RockMaterial.Air)
            {
                return 0f;
            }

            return EffectiveHardness(material, GetVoxelDepthMeters(x, y, z));
        }

        // Outer two voxel rings and the bottom two layers form unbreakable bedrock so a tunnel can never open into
        // the void under the meadow slabs outside the grid.
        private const int BedrockMargin = 2;

        private static bool IsBedrock(int x, int y, int z)
        {
            return x < BedrockMargin || x >= NX - BedrockMargin || z < BedrockMargin || z >= NZ - BedrockMargin
                || y < BedrockMargin || y >= NY - 1;
        }

        /// <summary>
        /// Carves the mountain at a world point with the given tool. Each voxel is removed when the distance fits
        /// radius * clamp(power * toolEffectiveness / effectiveHardness, 0.22, 1.3), where effectiveHardness grows
        /// with depth below the surface. A voxel that is too hard for the tool at all is not even chipped: the strike
        /// does nothing and the HUD explains that the rock needs a stronger pick or a different tool.
        /// Tool effectiveness depends on the rock type (jackhammer for hard rock, drill for veins/crystals, etc.).
        /// Removed soft rock lets the soil above settle down, and rock cut off from the ground collapses.
        /// </summary>
        public DigResult DigSphere(Vector3 center, float radius, float power, ToolId tool = ToolId.Pick)
        {
            var result = new DigResult();
            // v2.30: the flat meadow / yard apron outside the mountain foot is unbreakable — digging there was
            // pointless and could only leave holes at the edge of the map. Mining under the massif still reaches
            // the new 40 m underground depth (y = -40 .. 70 m).
            if (!IsMountainFootprint(center.x, center.z))
            {
                return result;
            }

            float safeRadius = Mathf.Max(0.15f, radius);
            float safePower = Mathf.Max(0.1f, power);

            // 1. The nearest breakable solid voxel always breaks (tactile feedback even for a weak hit on rock the
            //    tool can handle). Voxels too hard for the tool at this depth are skipped entirely.
            int nearest = -1;
            float nearestDist = float.MaxValue;
            int cx = 0, cy = 0, cz = 0;
            for (float dx = -1.1f; dx <= 1.1f; dx += VoxelSize)
            {
                for (float dy = -1.1f; dy <= 1.1f; dy += VoxelSize)
                {
                    for (float dz = -1.1f; dz <= 1.1f; dz += VoxelSize)
                    {
                        WorldToVoxel(center + new Vector3(dx, dy, dz), out int vx, out int vy, out int vz);
                        if (!IsSolid(vx, vy, vz) || IsBedrock(vx, vy, vz))
                        {
                            continue;
                        }

                        if (!CanToolBreak((RockMaterial)_materials[Index(vx, vy, vz)], safePower, tool, GetVoxelDepthMeters(vx, vy, vz)))
                        {
                            continue;
                        }

                        Vector3 voxelCenter = VoxelCenter(vx, vy, vz);
                        float dist = (voxelCenter - center).sqrMagnitude;
                        if (dist < nearestDist)
                        {
                            nearestDist = dist;
                            nearest = Index(vx, vy, vz);
                            cx = vx;
                            cy = vy;
                            cz = vz;
                        }
                    }
                }
            }

            if (nearest >= 0)
            {
                RemoveVoxel(cx, cy, cz, result, true);
            }

            // 2. Carve the sphere: per-voxel hardness scales how far the strike reaches.
            float reach = safeRadius * 1.35f;
            WorldToVoxel(center - new Vector3(reach, reach, reach), out int minX, out int minY, out int minZ);
            WorldToVoxel(center + new Vector3(reach, reach, reach), out int maxX, out int maxY, out int maxZ);
            minX = Mathf.Max(BedrockMargin, minX); minY = Mathf.Max(BedrockMargin, minY); minZ = Mathf.Max(BedrockMargin, minZ);
            maxX = Mathf.Min(NX - 1 - BedrockMargin, maxX); maxY = Mathf.Min(NY - 2, maxY); maxZ = Mathf.Min(NZ - 1 - BedrockMargin, maxZ);
            int carveMinX = minX, carveMaxX = maxX, carveMinZ = minZ, carveMaxZ = maxZ;
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        int idx = Index(x, y, z);
                        if (_materials[idx] == 0)
                        {
                            continue;
                        }

                        RockMaterial material = (RockMaterial)_materials[idx];
                        float hardness = EffectiveHardness(material, GetVoxelDepthMeters(x, y, z));
                        float toolPower = safePower * ToolCatalog.Effectiveness(tool, material);
                        if (toolPower / hardness < ToolCatalog.MinPowerToBreak)
                        {
                            continue;
                        }

                        float factor = Mathf.Clamp(toolPower / hardness, 0.22f, 1.3f);
                        float effective = safeRadius * factor;
                        float dist = (VoxelCenter(x, y, z) - center).magnitude;
                        if (dist <= effective)
                        {
                            RemoveVoxel(x, y, z, result, true);
                        }
                    }
                }
            }

            if (!result.AnyChange)
            {
                return result;
            }

            // 3. Soft rock (soil) crumbles down into the holes it can reach.
            SettleSoftRock(carveMinX - 2, carveMaxX + 2, carveMinZ - 2, carveMaxZ + 2, result);
            // 4. Rock no longer connected to the ground collapses off the mountain.
            // v2.31: only the local box around the dig is checked (a whole-grid flood fill on every strike was the
            // cause of the digging micro-freezes); the global pass is kept for Settle() / tests only.
            CollapseUnsupportedLocal(ref result);
            if (result.CollapsedVoxels > 0)
            {
                CollapseBounds(result, out int colMinX, out int colMinZ, out int colMaxX, out int colMaxZ);
                SettleSoftRock(colMinX - 2, colMaxX + 2, colMinZ - 2, colMaxZ + 2, result);
            }

            return result;
        }

        private static bool CanToolBreak(RockMaterial material, float power, ToolId tool, float depthMeters)
        {
            float hardness = EffectiveHardness(material, depthMeters);
            return power * ToolCatalog.Effectiveness(tool, material) / hardness >= ToolCatalog.MinPowerToBreak;
        }

        /// <summary>Whether the tool can break the rock type at the given depth at all (same rule as DigSphere).</summary>
        public static bool CanBreakAt(RockMaterial material, float depthMeters, float power, ToolId tool)
        {
            return power * ToolCatalog.Effectiveness(tool, material) / EffectiveHardness(material, depthMeters) >= ToolCatalog.MinPowerToBreak;
        }

        /// <summary>Direct voxel edit for editor tooling and tests (keeps the cave mask in sync for air).</summary>
        public void SetVoxel(int x, int y, int z, RockMaterial material)
        {
            if (!InBounds(x, y, z))
            {
                return;
            }

            int idx = Index(x, y, z);
            _materials[idx] = (byte)material;
            if (material == RockMaterial.Air)
            {
                _caveMask[idx] = 0;
            }
        }

        /// <summary>Runs the soft-rock settling and the structural collapse passes across the whole mountain.</summary>
        public DigResult Settle()
        {
            var result = new DigResult();
            SettleSoftRock(0, NX - 1, 0, NZ - 1, result);
            CollapseUnsupported(ref result);
            if (result.CollapsedVoxels > 0)
            {
                SettleSoftRock(0, NX - 1, 0, NZ - 1, result);
            }

            return result;
        }

        private static void CollapseBounds(DigResult result, out int minX, out int minZ, out int maxX, out int maxZ)
        {
            minX = 0; maxX = NX - 1; minZ = 0; maxZ = NZ - 1;
            if (result.CollapseCenter != Vector3.zero)
            {
                minX = Mathf.Clamp(Mathf.FloorToInt((result.CollapseCenter.x - Origin.x) / VoxelSize) - 8, 0, NX - 1);
                maxX = Mathf.Clamp(Mathf.FloorToInt((result.CollapseCenter.x - Origin.x) / VoxelSize) + 8, 0, NX - 1);
                minZ = Mathf.Clamp(Mathf.FloorToInt((result.CollapseCenter.z - Origin.z) / VoxelSize) - 8, 0, NZ - 1);
                maxZ = Mathf.Clamp(Mathf.FloorToInt((result.CollapseCenter.z - Origin.z) / VoxelSize) + 8, 0, NZ - 1);
            }
        }

        private void ExpandDirty(DigResult result, int x, int y, int z)
        {
            if (x < result.DirtyMin.x) result.DirtyMin.x = x;
            if (y < result.DirtyMin.y) result.DirtyMin.y = y;
            if (z < result.DirtyMin.z) result.DirtyMin.z = z;
            if (x > result.DirtyMax.x) result.DirtyMax.x = x;
            if (y > result.DirtyMax.y) result.DirtyMax.y = y;
            if (z > result.DirtyMax.z) result.DirtyMax.z = z;
        }

        private long RemoveVoxel(int x, int y, int z, DigResult result, bool countDepth)
        {
            int idx = Index(x, y, z);
            byte raw = _materials[idx];
            if (raw == 0)
            {
                return 0L;
            }

            RockMaterial material = (RockMaterial)raw;
            long goldDg = VoxelGoldDg(x, y, z);
            _materials[idx] = 0;
            Vector3 world = VoxelCenter(x, y, z);

            result.RemovedVoxels++;
            result.GoldDg += goldDg;
            if (result.FirstMaterial < 0)
            {
                result.FirstMaterial = (int)material;
            }

            switch (material)
            {
                case RockMaterial.Soil:
                case RockMaterial.Sandstone:
                    result.SoilVoxels++;
                    break;
                case RockMaterial.GoldVein:
                    result.RockVoxels++;
                    result.VeinVoxels++;
                    break;
                case RockMaterial.Crystal:
                    result.RockVoxels++;
                    result.CrystalVoxels++;
                    break;
                case RockMaterial.HeartGold:
                    result.RockVoxels++;
                    result.HeartVoxels++;
                    result.HeartBroken = true;
                    HeartBroken = true;
                    break;
                default:
                    result.RockVoxels++;
                    break;
            }

            BlocksBroken++;
            if (material == RockMaterial.GoldVein) VeinVoxelsBroken++;
            if (material == RockMaterial.Crystal) CrystalVoxelsBroken++;

            if (countDepth)
            {
                int col = x + (NX * z);
                float depth = _surfaceY[col] - world.y;
                if (depth > DeepestDepthMeters)
                {
                    DeepestDepthMeters = depth;
                    DeepestMaterial = (int)material;
                    result.DeepestDepthMeters = depth;
                    result.NewDepthRecord = true;
                    result.DeepestMaterial = (int)material;
                }
            }

            // Does this break into a cave cavity?
            CheckCaveNeighbour(x, y, z, result);
            ExpandDirty(result, x, y, z);
            return goldDg;
        }

        private void CheckCaveNeighbour(int x, int y, int z, DigResult result)
        {
            for (int side = 0; side < 6; side++)
            {
                int nx = x + (side == 0 ? 1 : side == 1 ? -1 : 0);
                int ny = y + (side == 2 ? 1 : side == 3 ? -1 : 0);
                int nz = z + (side == 4 ? 1 : side == 5 ? -1 : 0);
                if (!InBounds(nx, ny, nz))
                {
                    continue;
                }

                int cave = _caveMask[Index(nx, ny, nz)];
                if (cave > 0 && (OpenedCaveMask & (1 << cave)) == 0)
                {
                    OpenedCaveMask |= 1 << cave;
                    result.NewlyOpenedCaveMask |= 1 << cave;
                }
            }
        }

        private void SettleSoftRock(int minX, int maxX, int minZ, int maxZ, DigResult result)
        {
            minX = Mathf.Max(1, minX);
            maxX = Mathf.Min(NX - 2, maxX);
            minZ = Mathf.Max(1, minZ);
            maxZ = Mathf.Min(NZ - 2, maxZ);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    bool changed = true;
                    int guard = 0;
                    while (changed && guard++ < NY * 2)
                    {
                        changed = false;
                        for (int y = 1; y < NY - 1; y++)
                        {
                            int idx = Index(x, y, z);
                            byte material = _materials[idx];
                            if (material == 0)
                            {
                                continue;
                            }

                            if (!RockCatalog.IsSoft((RockMaterial)material))
                            {
                                continue;
                            }

                            int below = Index(x, y - 1, z);
                            if (_materials[below] != 0)
                            {
                                continue;
                            }

                            _materials[below] = material;
                            _caveMask[below] = 0;
                            _materials[idx] = 0;
                            ExpandDirty(result, x, y - 1, z);
                            ExpandDirty(result, x, y, z);
                            changed = true;
                        }
                    }
                }
            }
        }

        /// <summary>How many voxels the last digging collapse check visited (diagnostics: must stay small, not the whole grid).</summary>
        public int LastCollapseCheckedVoxels { get; private set; }

        /// <summary>Local structural collapse: solid voxels inside a margin box around the changed region that cannot
        /// reach the box boundary (the rest of the mountain / bedrock) are detached rock and collapse. Keeps digging
        /// fast: only a small box is scanned instead of all ~5.6 million voxels.</summary>
        private void CollapseUnsupportedLocal(ref DigResult result)
        {
            if (result.DirtyMin.x > result.DirtyMax.x)
            {
                LastCollapseCheckedVoxels = 0;
                return;
            }

            const int margin = 8;
            int boxMinX = Mathf.Max(1, result.DirtyMin.x - margin);
            int boxMaxX = Mathf.Min(NX - 2, result.DirtyMax.x + margin);
            int boxMinY = Mathf.Max(1, result.DirtyMin.y - margin);
            int boxMaxY = Mathf.Min(NY - 2, result.DirtyMax.y + margin);
            int boxMinZ = Mathf.Max(1, result.DirtyMin.z - margin);
            int boxMaxZ = Mathf.Min(NZ - 2, result.DirtyMax.z + margin);
            int stamp = ++_stamp;
            int head = 0;
            int tail = 0;
            int visited = 0;

            void Seed(int x, int y, int z)
            {
                int idx = x + (NX * (z + (NZ * y)));
                if (_materials[idx] != 0 && _visit[idx] != stamp)
                {
                    _visit[idx] = stamp;
                    _queue[tail++] = idx;
                    visited++;
                }
            }

            void TryEnqueueInBox(int x, int y, int z)
            {
                if (x < boxMinX || x > boxMaxX || y < boxMinY || y > boxMaxY || z < boxMinZ || z > boxMaxZ)
                {
                    return;
                }

                int idx = x + (NX * (z + (NZ * y)));
                if (_materials[idx] != 0 && _visit[idx] != stamp)
                {
                    _visit[idx] = stamp;
                    _queue[tail++] = idx;
                    visited++;
                }
            }

            // Every solid voxel on the box boundary is treated as connected to the rest of the mountain.
            for (int y = boxMinY; y <= boxMaxY; y++)
            {
                for (int z = boxMinZ; z <= boxMaxZ; z++)
                {
                    Seed(boxMinX, y, z);
                    Seed(boxMaxX, y, z);
                }

                for (int x = boxMinX; x <= boxMaxX; x++)
                {
                    Seed(x, y, boxMinZ);
                    Seed(x, y, boxMaxZ);
                }
            }

            for (int z = boxMinZ; z <= boxMaxZ; z++)
            {
                for (int x = boxMinX; x <= boxMaxX; x++)
                {
                    Seed(x, boxMinY, z);
                    Seed(x, boxMaxY, z);
                }
            }

            // Flood fill inside the box only.
            while (head < tail)
            {
                int idx = _queue[head++];
                int x = idx % NX;
                int rem = idx / NX;
                int z = rem % NZ;
                int y = rem / NZ;
                TryEnqueueInBox(x + 1, y, z);
                TryEnqueueInBox(x - 1, y, z);
                TryEnqueueInBox(x, y + 1, z);
                TryEnqueueInBox(x, y - 1, z);
                TryEnqueueInBox(x, y, z + 1);
                TryEnqueueInBox(x, y, z - 1);
            }

            Vector3 sum = Vector3.zero;
            for (int y = boxMinY; y <= boxMaxY; y++)
            {
                for (int z = boxMinZ; z <= boxMaxZ; z++)
                {
                    for (int x = boxMinX; x <= boxMaxX; x++)
                    {
                        int idx = x + (NX * (z + (NZ * y)));
                        byte material = _materials[idx];
                        if (material == 0 || _visit[idx] == stamp)
                        {
                            continue;
                        }

                        if (material == (byte)RockMaterial.HeartGold || IsBedrock(x, y, z))
                        {
                            continue;
                        }

                        long goldDg = VoxelGoldDg(x, y, z);
                        _materials[idx] = 0;
                        _caveMask[idx] = 0;
                        result.CollapsedVoxels++;
                        result.CollapsedGoldDg += goldDg;
                        result.GoldDg += goldDg;
                        sum += VoxelCenter(x, y, z);
                        ExpandDirty(result, x, y, z);
                        visited++;
                    }
                }
            }

            LastCollapseCheckedVoxels = visited;
            if (result.CollapsedVoxels > 0)
            {
                result.CollapseCenter = sum / result.CollapsedVoxels;
            }
        }

        private void CollapseUnsupported(ref DigResult result)
        {
            LastCollapseCheckedVoxels = NX * NY * NZ;
            int stamp = ++_stamp;
            int head = 0;
            int tail = 0;
            for (int z = 0; z < NZ; z++)
            {
                for (int x = 0; x < NX; x++)
                {
                    int idx = Index(x, 0, z);
                    if (_materials[idx] != 0 && _visit[idx] != stamp)
                    {
                        _visit[idx] = stamp;
                        _queue[tail++] = idx;
                    }
                }
            }

            while (head < tail)
            {
                int idx = _queue[head++];
                int x = idx % NX;
                int z = (idx / NX) % NZ;
                int y = idx / (NX * NZ);
                if (x + 1 < NX) TryEnqueue(Index(x + 1, y, z), stamp, ref tail);
                if (x - 1 >= 0) TryEnqueue(Index(x - 1, y, z), stamp, ref tail);
                if (y + 1 < NY) TryEnqueue(Index(x, y + 1, z), stamp, ref tail);
                if (y - 1 >= 0) TryEnqueue(Index(x, y - 1, z), stamp, ref tail);
                if (z + 1 < NZ) TryEnqueue(Index(x, y, z + 1), stamp, ref tail);
                if (z - 1 >= 0) TryEnqueue(Index(x, y, z - 1), stamp, ref tail);
            }

            Vector3 sum = Vector3.zero;
            for (int y = 1; y < NY; y++)
            {
                for (int z = 1; z < NZ - 1; z++)
                {
                    for (int x = 1; x < NX - 1; x++)
                    {
                        int idx = Index(x, y, z);
                        byte material = _materials[idx];
                        if (material == 0 || _visit[idx] == stamp)
                        {
                            continue;
                        }

                        if (material == (byte)RockMaterial.HeartGold)
                        {
                            // The Heart of the mountain never crumbles on its own.
                            continue;
                        }

                        if (IsBedrock(x, y, z))
                        {
                            continue;
                        }

                        long goldDg = VoxelGoldDg(x, y, z);
                        _materials[idx] = 0;
                        result.CollapsedVoxels++;
                        result.CollapsedGoldDg += goldDg;
                        result.GoldDg += goldDg;
                        sum += VoxelCenter(x, y, z);
                        ExpandDirty(result, x, y, z);
                    }
                }
            }

            if (result.CollapsedVoxels > 0)
            {
                result.CollapseCenter = sum / result.CollapsedVoxels;
            }
        }

        private int _stamp;

        private void TryEnqueue(int idx, int stamp, ref int tail)
        {
            if (_materials[idx] != 0 && _visit[idx] != stamp)
            {
                _visit[idx] = stamp;
                _queue[tail++] = idx;
            }
        }

        // ------------------------------------------------------------------ Snapshot (compressed RLE)

        /// <summary>
        /// Compact snapshot of the voxel materials: run-length pairs [value, run length 1..255] compressed with
        /// Deflate and prefixed with the GTR1 magic. Snapshot bytes are persisted in saves and sent to co-op peers.
        /// </summary>
        public byte[] EncodeMaterials()
        {
            var rle = new List<byte>(_materials.Length / 8);
            int i = 0;
            while (i < _materials.Length)
            {
                byte value = _materials[i];
                int run = 1;
                while (i + run < _materials.Length && _materials[i + run] == value && run < 255)
                {
                    run++;
                }

                rle.Add(value);
                rle.Add((byte)run);
                i += run;
            }

            using (var output = new MemoryStream())
            {
                output.Write(SnapshotMagic, 0, SnapshotMagic.Length);
                using (var deflate = new DeflateStream(output, System.IO.Compression.CompressionLevel.Fastest, true))
                {
                    byte[] raw = rle.ToArray();
                    deflate.Write(raw, 0, raw.Length);
                }

                return output.ToArray();
            }
        }

        /// <summary>Applies a snapshot; returns false when the data is malformed (the fresh mountain stays).</summary>
        public bool ApplySnapshot(byte[] snapshot, int openedCaveMask, bool heartBroken, int blocksBroken, int veinVoxels, int crystalVoxels, float deepestDepth, int deepestMaterial)
        {
            if (snapshot == null || snapshot.Length < 2)
            {
                return false;
            }

            byte[] rle = snapshot;
            if (snapshot.Length >= SnapshotMagic.Length && snapshot[0] == SnapshotMagic[0] && snapshot[1] == SnapshotMagic[1])
            {
                bool magic = true;
                for (int m = 0; m < SnapshotMagic.Length; m++)
                {
                    if (snapshot[m] != SnapshotMagic[m])
                    {
                        magic = false;
                        break;
                    }
                }

                if (!magic)
                {
                    return false;
                }

                try
                {
                    using (var input = new MemoryStream(snapshot, SnapshotMagic.Length, snapshot.Length - SnapshotMagic.Length))
                    using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                    using (var output = new MemoryStream())
                    {
                        deflate.CopyTo(output);
                        rle = output.ToArray();
                    }
                }
                catch (Exception)
                {
                    return false;
                }
            }

            if (rle.Length == 0 || (rle.Length % 2) != 0)
            {
                return false;
            }

            var decoded = new byte[_materials.Length];
            int position = 0;
            for (int i = 0; i < rle.Length; i += 2)
            {
                byte value = rle[i];
                int run = rle[i + 1];
                if (run == 0 || value >= RockCatalog.Count || position + run > decoded.Length)
                {
                    return false;
                }

                for (int k = 0; k < run; k++)
                {
                    decoded[position++] = value;
                }
            }

            if (position != decoded.Length)
            {
                return false;
            }

            Array.Copy(decoded, _materials, _materials.Length);
            OpenedCaveMask = openedCaveMask;
            HeartBroken = heartBroken;
            BlocksBroken = Math.Max(0, blocksBroken);
            VeinVoxelsBroken = Math.Max(0, veinVoxels);
            CrystalVoxelsBroken = Math.Max(0, crystalVoxels);
            DeepestDepthMeters = Math.Max(0f, deepestDepth);
            DeepestMaterial = deepestMaterial;
            return true;
        }

        // ------------------------------------------------------------------ Generation

        private static bool InsideHall(Vector3 world)
        {
            float dx = world.x - MountainCenter.x;
            float dz = world.z - MountainCenter.z;
            float hdSq = (dx * dx) + (dz * dz);
            if (hdSq > HallRadius * HallRadius || world.y < HallFloorY || world.y > HallCeilingY)
            {
                return false;
            }

            if (world.y <= HallDomeBaseY)
            {
                return true;
            }

            float vy = world.y - HallDomeBaseY;
            return hdSq + (vy * vy) <= HallRadius * HallRadius;
        }

        private static bool InsideOuterHall(Vector3 world, float expand)
        {
            float r = HallRadius + expand;
            float dx = world.x - MountainCenter.x;
            float dz = world.z - MountainCenter.z;
            float hdSq = (dx * dx) + (dz * dz);
            if (hdSq > r * r || world.y < HallFloorY || world.y > HallCeilingY + expand)
            {
                return false;
            }

            if (world.y > HallCeilingY)
            {
                return true;
            }

            if (world.y <= HallDomeBaseY)
            {
                return true;
            }

            float vy = world.y - HallDomeBaseY;
            return hdSq + (vy * vy) <= r * r;
        }

        private void Generate()
        {
            var c1 = Caves[0].Center;
            var c2 = Caves[1].Center;
            var c3 = Caves[2].Center;
            var shapes = new List<CaveShape>
            {
                // The deep crystal hall under the Heart chamber (index 5, special clamped cylinder + dome).
                new CaveShape(5, new Vector3(0f, HallDomeBaseY, 22f), new Vector3(0f, HallDomeBaseY, 22f), HallRadius, HallRadius),
                // The heart chamber and the hidden caves; tunnels connect cave 1 with cave 3, cave 2 with the chamber,
                // and an ancient winding shaft leads from the lower grotto down into the crystal hall.
                new CaveShape(4, ChamberCenter, ChamberCenter, 4.8f, 4.8f),
                new CaveShape(1, c1, c1, Caves[0].Radius, Caves[0].Radius),
                new CaveShape(1, c1, c3, 1.5f, 1.5f),
                new CaveShape(2, c2, c2, Caves[1].Radius, Caves[1].Radius),
                new CaveShape(2, c2, new Vector3(3.7f, 6.9f, 22.6f), 1.45f, 1.45f),
                new CaveShape(3, c3, c3, Caves[2].Radius, Caves[2].Radius),
                new CaveShape(5, new Vector3(c2.x, c2.y - 4.2f, c2.z), new Vector3(12.4f, 7.4f, 24.8f), 1.35f, 1.35f),
                new CaveShape(5, new Vector3(12.4f, 7.4f, 24.8f), new Vector3(8.5f, 1.4f, 23.5f), 1.35f, 1.35f),
                new CaveShape(5, new Vector3(8.5f, 1.4f, 23.5f), new Vector3(5.4f, -4.2f, 22.7f), 1.4f, 1.4f)
            };

            // ------------------------------------------------------------------ 1) Seeded silhouette
            var heights = new float[NX * NZ];
            float phaseA = SeededRange(Seed, 51, 0f, Mathf.PI * 2f);
            float phaseB = SeededRange(Seed, 52, 0f, Mathf.PI * 2f);
            float peakExponent = 1.06f + SeededRange(Seed, 53, 0f, 0.16f);
            float mainPeakOffsetX = SeededRange(Seed, 54, -1.8f, 1.8f);
            float mainPeakOffsetZ = SeededRange(Seed, 55, -1.8f, 1.8f);

            var shoulderX = new float[4];
            var shoulderZ = new float[4];
            var shoulderR = new float[4];
            var shoulderH = new float[4];
            float[] shoulderBaseAngles = { 3.48f, -0.15f, 1.72f, -1.25f };
            for (int s = 0; s < 4; s++)
            {
                float angle = shoulderBaseAngles[s] + SeededRange(Seed, 60 + s, -0.45f, 0.45f);
                float dist = 12.8f + SeededRange(Seed, 70 + s, -1.8f, 2.2f);
                shoulderX[s] = MountainCenter.x + (Mathf.Cos(angle) * dist);
                shoulderZ[s] = MountainCenter.z + (Mathf.Sin(angle) * dist);
                shoulderR[s] = 10.8f + SeededRange(Seed, 80 + s, -1.2f, 2.3f);
                shoulderH[s] = MaxHeight * (0.72f - (s * 0.045f) + SeededRange(Seed, 90 + s, -0.05f, 0.05f));
            }

            for (int z = 0; z < NZ; z++)
            {
                for (int x = 0; x < NX; x++)
                {
                    float wx = Origin.x + ((x + 0.5f) * VoxelSize);
                    float wz = Origin.z + ((z + 0.5f) * VoxelSize);
                    float dx = wx - MountainCenter.x;
                    float dz = wz - MountainCenter.z;
                    float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
                    // Star-shaped, seed-animated footprint: different phases / bays / spurs every new game.
                    float theta = Mathf.Atan2(dz, dx);
                    float footprint = BaseRadius * (0.93f + (0.10f * Noise2(wx * 0.055f, wz * 0.055f, Seed + 5))
                        + (0.06f * Mathf.Cos((3f * theta) + phaseA)) + (0.038f * Mathf.Cos((5f * theta) + phaseB)));
                    float radius = Mathf.Min(37.4f, footprint);
                    // Slightly off-centre main summit (seed-driven).
                    float peakX = wx - (MountainCenter.x + mainPeakOffsetX);
                    float peakZ = wz - (MountainCenter.z + mainPeakOffsetZ);
                    float peakDist = Mathf.Sqrt((peakX * peakX) + (peakZ * peakZ));
                    float t = 1f - (peakDist / radius);
                    float h = 0f;
                    bool insideMargin = x >= 3 && x <= NX - 4 && z >= 3 && z <= NZ - 4;
                    if (t > 0f && insideMargin)
                    {
                        float main = MaxHeight * Mathf.Pow(t, peakExponent);
                        // Buttress ridges & gullies on the mid/lower slopes; fade out toward the summit.
                        float rimBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.84f - t) / 0.34f));
                        float ridge = Noise2((Mathf.Cos(theta) * 1.9f) + 3.1f + (Seed * 0.013f), (Mathf.Sin(theta) * 1.9f) + 7.7f, Seed + 41);
                        main *= 1f + (((ridge - 0.47f) * 2f) * 0.17f * rimBlend);
                        main += (Noise2(wx * 0.11f, wz * 0.11f, Seed + 9) - 0.5f) * 9.2f * t;
                        main += (Noise2(wx * 0.28f, wz * 0.28f, Seed + 11) - 0.5f) * 3.2f * t;
                        // Stepped rock benches: rocky ledges instead of a smooth heap.
                        float bench = Mathf.Sin((main * 0.42f) + (Noise2(wx * 0.07f, wz * 0.08f, Seed + 51) * 3.4f));
                        main += bench * 1.75f * t * rimBlend;
                        h = Mathf.Max(0f, main);
                        for (int s = 0; s < 4; s++)
                        {
                            h = Mathf.Max(h, ShoulderHeight(wx, wz, shoulderX[s], shoulderZ[s], shoulderR[s], shoulderH[s], Seed + 61 + (s * 6)));
                        }
                    }

                    h = insideMargin ? Mathf.Clamp(h, 0f, 69.0f) : 0f;
                    heights[x + (NX * z)] = h;
                }
            }

            // ------------------------------------------------------------------ 2) Strata, veins, underground base
            float veinWidth = 0.032f + SeededRange(Seed, 111, 0f, 0.008f);
            float veinWidth2 = 0.020f + SeededRange(Seed, 112, 0f, 0.007f);
            for (int z = 0; z < NZ; z++)
            {
                for (int x = 0; x < NX; x++)
                {
                    int col = x + (NX * z);
                    // Every column of the grid is solid down to the bedrock bottom and at least up to meadow level
                    // (y = 0), so the player can dig under the whole massif and never fall into an empty void.
                    float surface = Mathf.Max(0f, heights[col]);
                    float wx = Origin.x + ((x + 0.5f) * VoxelSize);
                    float wz = Origin.z + ((z + 0.5f) * VoxelSize);
                    float topY = 0f;
                    for (int y = 0; y < NY; y++)
                    {
                        float wy = Origin.y + ((y + 0.5f) * VoxelSize);
                        if (wy > surface + 0.0001f)
                        {
                            break;
                        }

                        float depthBelow = surface - wy;
                        float wobble = ((Noise2(wx * 0.33f, wz * 0.33f, Seed + 21) - 0.5f) * 2.6f)
                            + ((Noise3(wx * 0.25f, wy * 0.25f, wz * 0.25f, Seed + 23) - 0.5f) * 2.0f);
                        float d = depthBelow + wobble;
                        RockMaterial material;
                        if (d < 1.2f) material = RockMaterial.Soil;
                        else if (d < 4.4f) material = RockMaterial.Sandstone;
                        else if (d < 8.4f) material = RockMaterial.Clay;
                        else if (d < 13.0f) material = RockMaterial.Shale;
                        else if (d < 19.0f) material = RockMaterial.Granite;
                        else material = RockMaterial.Basalt;

                        // Ore veins: thin noisy sheets in the deeper strata, plus a decent chance in clay.
                        if (depthBelow > 1.0f && material >= RockMaterial.Clay)
                        {
                            float veinNoise = Noise3(wx * 0.20f, wy * 0.26f, wz * 0.20f, Seed + 31);
                            if (Mathf.Abs(veinNoise - 0.5f) < veinWidth)
                            {
                                material = RockMaterial.GoldVein;
                            }
                            else if (depthBelow > 3.0f && material >= RockMaterial.Shale)
                            {
                                float veinNoise2 = Noise3((wx * 0.14f) + 11f, (wy * 0.33f) + 3f, wz * 0.14f, Seed + 37);
                                if (Mathf.Abs(veinNoise2 - 0.55f) < veinWidth2)
                                {
                                    material = RockMaterial.GoldVein;
                                }
                            }
                        }

                        _materials[Index(x, y, z)] = (byte)material;
                        topY = wy + (VoxelSize * 0.5f);
                    }

                    _surfaceY[col] = Mathf.Max(0f, topY);
                }
            }

            // Seed-driven rich vein pockets: big rounded gold clusters deep in the rock.
            int veinPockets = 24 + (int)(Hash01(Seed, 701, 3, 9) * 9f);
            int placedPockets = 0;
            for (int attempt = 0; attempt < veinPockets * 20 && placedPockets < veinPockets; attempt++)
            {
                float ang = Hash01(Seed, 710 + attempt, 1, 5) * Mathf.PI * 2f;
                float rr = Mathf.Sqrt(Hash01(Seed, 710 + attempt, 2, 6)) * BaseRadius * 0.76f;
                float px = (float)Mathf.Cos(ang) * rr;
                float pz = MountainCenter.z + ((float)Mathf.Sin(ang) * rr);
                float colSurface = SurfaceAt(heights, px, pz);
                if (colSurface < 16f)
                {
                    continue;
                }

                float depth = Mathf.Lerp(7f, Mathf.Min(34f, colSurface - 6f), Hash01(Seed, 710 + attempt, 3, 7));
                float py = colSurface - depth;
                if (py < HallCeilingY + 6f && Mathf.Abs(px) < 12f && Mathf.Abs(pz - MountainCenter.z) < 12f)
                {
                    continue;
                }

                float rx = Mathf.Lerp(1.7f, 3.1f, Hash01(Seed, 710 + attempt, 4, 8));
                float ry = Mathf.Lerp(1.4f, 2.8f, Hash01(Seed, 710 + attempt, 5, 9));
                float rz = Mathf.Lerp(1.7f, 3.1f, Hash01(Seed, 710 + attempt, 6, 10));
                StampVeinPocket(new Vector3(px + MountainCenter.x, py, pz), rx, ry, rz);
                placedPockets++;
            }

            // ------------------------------------------------------------------ 3) Seed-driven crystal geodes
            int targetGeodes = GeodeCountMin + (int)(Hash01(Seed, 801, 4, 12) * (GeodeCountMax - GeodeCountMin + 1));
            targetGeodes = Mathf.Clamp(targetGeodes, GeodeCountMin, GeodeCountMax);
            int geodesPlaced = 0;
            for (int attempt = 0; attempt < 1400 && geodesPlaced < targetGeodes; attempt++)
            {
                float ang = Hash01(Seed, 810 + attempt, 1, 3) * Mathf.PI * 2f;
                float rr = Mathf.Sqrt(Hash01(Seed, 810 + attempt, 2, 4)) * BaseRadius * 0.80f;
                float gx = MountainCenter.x + ((float)Mathf.Cos(ang) * rr);
                float gz = MountainCenter.z + ((float)Mathf.Sin(ang) * rr);
                float radius = Mathf.Lerp(1.9f, 3.0f, Hash01(Seed, 810 + attempt, 3, 5));
                // The whole crystal sphere must stay deep below the slope on every side (not just under its centre).
                float edgeMinSurface = MinSurfaceAround(heights, gx, gz, radius + 0.5f);
                float maxCenterY = edgeMinSurface - radius - 4.4f;
                float minCenterY = HallFloorY + 1.5f + radius;
                if (maxCenterY <= minCenterY)
                {
                    continue;
                }

                float gy = Mathf.Lerp(minCenterY, maxCenterY, Hash01(Seed, 810 + attempt, 4, 6));
                Vector3 center = new Vector3(gx, gy, gz);
                // Keep geodes clear of the cave chambers and tunnels: caves stay natural rock cavities (crystal
                // outcrops inside caves come only from the crystal hall) and cave-ceiling tests stay seed-independent.
                bool nearCave = false;
                for (int s = 0; s < shapes.Count; s++)
                {
                    CaveShape shape = shapes[s];
                    float clearance = Mathf.Max(shape.Ra, shape.Rb) + radius + 2.4f;
                    if (DistanceToShape(center, shape) < clearance)
                    {
                        nearCave = true;
                        break;
                    }
                }

                if (nearCave)
                {
                    continue;
                }

                StampGeode(center, radius);
                geodesPlaced++;
            }

            GeodeCount = geodesPlaced;

            // ------------------------------------------------------------------ 4) Caves, tunnels, crystal hall
            for (int s = 0; s < shapes.Count; s++)
            {
                CarveShape(shapes[s]);
            }

            // Crystal shell lining the crystal hall walls / ceiling and a few gold-vein outcrops.
            int hMinX = Mathf.Max(0, Mathf.FloorToInt((MountainCenter.x - (HallRadius + 2.6f) - Origin.x) / VoxelSize));
            int hMaxX = Mathf.Min(NX - 1, Mathf.FloorToInt((MountainCenter.x + (HallRadius + 2.6f) - Origin.x) / VoxelSize));
            int hMinZ = Mathf.Max(0, Mathf.FloorToInt((MountainCenter.z - (HallRadius + 2.6f) - Origin.z) / VoxelSize));
            int hMaxZ = Mathf.Min(NZ - 1, Mathf.FloorToInt((MountainCenter.z + (HallRadius + 2.6f) - Origin.z) / VoxelSize));
            int hMinY = Mathf.Max(0, Mathf.FloorToInt((HallFloorY - Origin.y) / VoxelSize));
            int hMaxY = Mathf.Min(NY - 1, Mathf.FloorToInt((HallCeilingY + 2.2f - Origin.y) / VoxelSize));
            for (int y = hMinY; y <= hMaxY; y++)
            {
                for (int z = hMinZ; z <= hMaxZ; z++)
                {
                    for (int x = hMinX; x <= hMaxX; x++)
                    {
                        int idx = Index(x, y, z);
                        byte current = _materials[idx];
                        if (current == 0 || current == (byte)RockMaterial.HeartGold || current == (byte)RockMaterial.GoldVein || current == (byte)RockMaterial.Crystal)
                        {
                            continue;
                        }

                        Vector3 w = VoxelCenter(x, y, z);
                        if (w.y < HallFloorY + 0.45f || !InsideOuterHall(w, 2.3f))
                        {
                            continue;
                        }

                        float n = Noise3(w.x * 0.21f, w.y * 0.21f, w.z * 0.21f, Seed + 91);
                        if (n > 0.47f)
                        {
                            _materials[idx] = (byte)RockMaterial.Crystal;
                        }
                        else if (n < 0.11f)
                        {
                            _materials[idx] = (byte)RockMaterial.GoldVein;
                        }
                    }
                }
            }

            // Six faceted crystal pillars rise from the hall floor (seeded rotation / heights).
            float pillarRotation = SeededRange(Seed, 131, 0f, Mathf.PI / 3f);
            for (int k = 0; k < 6; k++)
            {
                float ang = pillarRotation + (k * Mathf.PI / 3f);
                float pr = 5.75f + SeededRange(Seed, 140 + k, -0.25f, 0.25f);
                float px = MountainCenter.x + (Mathf.Cos(ang) * pr);
                float pz = MountainCenter.z + (Mathf.Sin(ang) * pr);
                float ph = 5.2f + SeededRange(Seed, 150 + k, 0f, 1.8f);
                StampPillar(px, pz, ph, 0.82f + SeededRange(Seed, 160 + k, -0.08f, 0.16f));
            }

            // ------------------------------------------------------------------ 5) Heart of the mountain
            int pedestalMinX = Mathf.FloorToInt((MountainCenter.x - 1.2f - Origin.x) / VoxelSize);
            int pedestalMaxX = Mathf.FloorToInt((MountainCenter.x + 1.2f - Origin.x) / VoxelSize);
            int pedestalMinZ = Mathf.FloorToInt((MountainCenter.z - 1.2f - Origin.z) / VoxelSize);
            int pedestalMaxZ = Mathf.FloorToInt((MountainCenter.z + 1.2f - Origin.z) / VoxelSize);
            int heartMinY = Mathf.FloorToInt((ChamberFloorY - 0.1f - Origin.y) / VoxelSize);
            int heartMaxY = Mathf.FloorToInt((HeartCenter.y + HeartRadius + VoxelSize - Origin.y) / VoxelSize);
            for (int y = Mathf.Max(0, heartMinY); y <= Mathf.Min(NY - 1, heartMaxY); y++)
            {
                for (int z = Mathf.Max(0, pedestalMinZ); z <= Mathf.Min(NZ - 1, pedestalMaxZ); z++)
                {
                    for (int x = Mathf.Max(0, pedestalMinX); x <= Mathf.Min(NX - 1, pedestalMaxX); x++)
                    {
                        Vector3 world = VoxelCenter(x, y, z);
                        float horizontal = new Vector2(world.x - MountainCenter.x, world.z - MountainCenter.z).magnitude;
                        int idx = Index(x, y, z);
                        if (horizontal <= 0.55f && world.y >= ChamberFloorY - 0.05f && world.y <= HeartCenter.y - 0.9f)
                        {
                            _materials[idx] = (byte)RockMaterial.GoldVein;
                            _caveMask[idx] = 0;
                        }

                        if ((world - HeartCenter).sqrMagnitude <= HeartRadius * HeartRadius)
                        {
                            _materials[idx] = (byte)RockMaterial.HeartGold;
                            _caveMask[idx] = 0;
                        }
                    }
                }
            }

            // ------------------------------------------------------------------ 6) Stats for balance tests / HUD
            long totalGold = 0L;
            int[] counts = new int[RockCatalog.Count];
            for (int y = 0; y < NY; y++)
            {
                for (int z = 0; z < NZ; z++)
                {
                    for (int x = 0; x < NX; x++)
                    {
                        byte value = _materials[Index(x, y, z)];
                        if (value == 0)
                        {
                            continue;
                        }

                        counts[value]++;
                        totalGold += VoxelGoldDg(x, y, z);
                    }
                }
            }

            InitialCounts = counts;
            InitialGoldDg = totalGold;
        }

        private float SurfaceAt(float[] heights, float worldX, float worldZ)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((worldX - Origin.x) / VoxelSize), 0, NX - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((worldZ - Origin.z) / VoxelSize), 0, NZ - 1);
            return Mathf.Max(0f, heights[x + (NX * z)]);
        }

        private float MinSurfaceAround(float[] heights, float worldX, float worldZ, float radius)
        {
            float min = SurfaceAt(heights, worldX, worldZ);
            for (int ring = 0; ring < 2; ring++)
            {
                float r = radius * (ring == 0 ? 0.6f : 1f);
                for (int k = 0; k < 8; k++)
                {
                    float ang = (k * Mathf.PI) / 4f;
                    float s = SurfaceAt(heights, worldX + (Mathf.Cos(ang) * r), worldZ + (Mathf.Sin(ang) * r));
                    if (s < min) min = s;
                }
            }

            return min;
        }

        private void StampVeinPocket(Vector3 center, float rx, float ry, float rz)
        {
            int minX = Mathf.Max(BedrockMargin, Mathf.FloorToInt((center.x - rx - Origin.x) / VoxelSize));
            int maxX = Mathf.Min(NX - 1 - BedrockMargin, Mathf.FloorToInt((center.x + rx - Origin.x) / VoxelSize));
            int minY = Mathf.Max(BedrockMargin, Mathf.FloorToInt((center.y - ry - Origin.y) / VoxelSize));
            int maxY = Mathf.Min(NY - 2, Mathf.FloorToInt((center.y + ry - Origin.y) / VoxelSize));
            int minZ = Mathf.Max(BedrockMargin, Mathf.FloorToInt((center.z - rz - Origin.z) / VoxelSize));
            int maxZ = Mathf.Min(NZ - 1 - BedrockMargin, Mathf.FloorToInt((center.z + rz - Origin.z) / VoxelSize));
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        int idx = Index(x, y, z);
                        byte current = _materials[idx];
                        if (current < (byte)RockMaterial.Clay || current > (byte)RockMaterial.GoldVein)
                        {
                            continue;
                        }

                        Vector3 w = VoxelCenter(x, y, z);
                        float dx = (w.x - center.x) / rx;
                        float dy = (w.y - center.y) / ry;
                        float dz = (w.z - center.z) / rz;
                        float distSq = (dx * dx) + (dy * dy) + (dz * dz);
                        float wobble = (Noise3(w.x * 0.35f, w.y * 0.35f, w.z * 0.35f, Seed + 121) - 0.5f) * 0.55f;
                        if (distSq <= 1f + wobble)
                        {
                            _materials[idx] = (byte)RockMaterial.GoldVein;
                        }
                    }
                }
            }
        }

        private void StampGeode(Vector3 center, float radius)
        {
            int minX = Mathf.Max(BedrockMargin, Mathf.FloorToInt((center.x - radius - VoxelSize - Origin.x) / VoxelSize));
            int maxX = Mathf.Min(NX - 1 - BedrockMargin, Mathf.FloorToInt((center.x + radius + VoxelSize - Origin.x) / VoxelSize));
            int minY = Mathf.Max(BedrockMargin, Mathf.FloorToInt((center.y - radius - VoxelSize - Origin.y) / VoxelSize));
            int maxY = Mathf.Min(NY - 2, Mathf.FloorToInt((center.y + radius + VoxelSize - Origin.y) / VoxelSize));
            int minZ = Mathf.Max(BedrockMargin, Mathf.FloorToInt((center.z - radius - VoxelSize - Origin.z) / VoxelSize));
            int maxZ = Mathf.Min(NZ - 1 - BedrockMargin, Mathf.FloorToInt((center.z + radius + VoxelSize - Origin.z) / VoxelSize));
            float radiusSq = radius * radius;
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        int idx = Index(x, y, z);
                        if (_materials[idx] == 0)
                        {
                            continue;
                        }

                        Vector3 w = VoxelCenter(x, y, z);
                        if ((w - center).sqrMagnitude <= radiusSq)
                        {
                            _materials[idx] = (byte)RockMaterial.Crystal;
                        }
                    }
                }
            }
        }

        private void StampPillar(float px, float pz, float height, float radius)
        {
            float floorTop = HallFloorY;
            int minX = Mathf.Max(BedrockMargin, Mathf.FloorToInt((px - radius - VoxelSize - Origin.x) / VoxelSize));
            int maxX = Mathf.Min(NX - 1 - BedrockMargin, Mathf.FloorToInt((px + radius + VoxelSize - Origin.x) / VoxelSize));
            int minZ = Mathf.Max(BedrockMargin, Mathf.FloorToInt((pz - radius - VoxelSize - Origin.z) / VoxelSize));
            int maxZ = Mathf.Min(NZ - 1 - BedrockMargin, Mathf.FloorToInt((pz + radius + VoxelSize - Origin.z) / VoxelSize));
            int minY = Mathf.Max(BedrockMargin, Mathf.FloorToInt((floorTop - Origin.y) / VoxelSize));
            int maxY = Mathf.Min(NY - 2, Mathf.FloorToInt((floorTop + height - Origin.y) / VoxelSize));
            for (int y = minY; y <= maxY; y++)
            {
                float wy = Origin.y + ((y + 0.5f) * VoxelSize);
                float localH = wy - floorTop;
                if (localH < 0f || localH > height)
                {
                    continue;
                }

                // Taper the pillar toward the ceiling with a slightly noisy crystal silhouette.
                float taper = 1f - (0.28f * Mathf.Clamp01(localH / Mathf.Max(1f, height)));
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        float wx = Origin.x + ((x + 0.5f) * VoxelSize);
                        float wz = Origin.z + ((z + 0.5f) * VoxelSize);
                        float dx = wx - px;
                        float dz = wz - pz;
                        float wobble = (Noise2(wx * 0.8f, wz * 0.8f, Seed + 171) - 0.5f) * 0.22f;
                        float rr = (radius * taper) + wobble;
                        if ((dx * dx) + (dz * dz) <= rr * rr)
                        {
                            int idx = Index(x, y, z);
                            if (_materials[idx] == 0)
                            {
                                _materials[idx] = (byte)RockMaterial.Crystal;
                                _caveMask[idx] = 0;
                            }
                        }
                    }
                }
            }
        }

        private void CarveVoxel(int idx, int caveIndex)
        {
            _materials[idx] = 0;
            _caveMask[idx] = (byte)caveIndex;
        }

        private void CarveShape(CaveShape shape)
        {
            float reach = Mathf.Max(shape.Ra, shape.Rb) + (VoxelSize * 1.5f);
            Vector3 min = Vector3.Min(shape.A, shape.B) - new Vector3(reach, reach, reach);
            Vector3 max = Vector3.Max(shape.A, shape.B) + new Vector3(reach, reach, reach);
            if (shape.IsHallSphere)
            {
                WorldToVoxel(new Vector3(MountainCenter.x - HallRadius - VoxelSize, HallFloorY - VoxelSize, MountainCenter.z - HallRadius - VoxelSize), out int hMinX, out int hMinY, out int hMinZ);
                WorldToVoxel(new Vector3(MountainCenter.x + HallRadius + VoxelSize, HallCeilingY + VoxelSize, MountainCenter.z + HallRadius + VoxelSize), out int hMaxX, out int hMaxY, out int hMaxZ);
                CarveHallRegion(hMinX, hMaxX, hMinY, hMaxY, hMinZ, hMaxZ);
                return;
            }

            WorldToVoxel(min, out int minX, out int minY, out int minZ);
            WorldToVoxel(max, out int maxX, out int maxY, out int maxZ);
            minX = Mathf.Max(0, minX); minY = Mathf.Max(0, minY); minZ = Mathf.Max(0, minZ);
            maxX = Mathf.Min(NX - 1, maxX); maxY = Mathf.Min(NY - 1, maxY); maxZ = Mathf.Min(NZ - 1, maxZ);
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        int idx = Index(x, y, z);
                        if (_materials[idx] == 0)
                        {
                            continue;
                        }

                        Vector3 world = VoxelCenter(x, y, z);
                        if (shape.CaveIndex == 4 && world.y < ChamberFloorY)
                        {
                            continue;
                        }

                        if (DistanceToShape(world, shape) <= shape.Ra)
                        {
                            CarveVoxel(idx, shape.CaveIndex);
                        }
                    }
                }
            }
        }

        private void CarveHallRegion(int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
        {
            minX = Mathf.Max(0, minX); minY = Mathf.Max(0, minY); minZ = Mathf.Max(0, minZ);
            maxX = Mathf.Min(NX - 1, maxX); maxY = Mathf.Min(NY - 1, maxY); maxZ = Mathf.Min(NZ - 1, maxZ);
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        int idx = Index(x, y, z);
                        if (_materials[idx] == 0)
                        {
                            continue;
                        }

                        if (InsideHall(VoxelCenter(x, y, z)))
                        {
                            CarveVoxel(idx, 5);
                        }
                    }
                }
            }
        }

        /// <summary>One secondary rocky horn of the massif: a noisy, slightly star-shaped cone in its own footprint.</summary>
        private static float ShoulderHeight(float wx, float wz, float sx, float sz, float r, float height, int seed)
        {
            float dx = wx - sx;
            float dz = wz - sz;
            float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
            float theta = Mathf.Atan2(dz, dx);
            float rad = r * (0.90f + (0.12f * Noise2((wx * 0.06f) + 17f, (wz * 0.06f) + 5f, seed)) + (0.08f * Mathf.Cos((3f * theta) + (seed * 0.7f))));
            float tt = 1f - (dist / rad);
            if (tt <= 0f)
            {
                return 0f;
            }

            float hs = height * Mathf.Pow(tt, 1.35f);
            hs += (Noise2(wx * 0.16f, wz * 0.16f, seed + 3) - 0.5f) * 6.4f * tt;
            hs += Mathf.Sin((hs * 0.52f) + (Noise2(wx * 0.09f, wz * 0.09f, seed + 5) * 3.0f)) * 1.25f * tt;
            return Mathf.Max(0f, hs);
        }

        /// <summary>Deterministic 2D value noise (0..1) shared with the mesher for the surface turf mask.</summary>
        public static float SurfaceNoise(float x, float z, int seed)
        {
            return Noise2(x, z, seed);
        }

        private static float DistanceToShape(Vector3 point, CaveShape shape)
        {
            Vector3 ab = shape.B - shape.A;
            float lengthSq = ab.sqrMagnitude;
            float t = lengthSq > 0.0001f ? Mathf.Clamp01(Vector3.Dot(point - shape.A, ab) / lengthSq) : 0f;
            Vector3 closest = shape.A + (ab * t);
            return Vector3.Distance(point, closest);
        }

        // ------------------------------------------------------------------ Deterministic noise

        public static float Hash01(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= (uint)x * 0x9E3779B1u;
                h = (h << 13) | (h >> 19);
                h *= 0x85EBCA6Bu;
                h ^= (uint)y * 0xC2B2AE35u;
                h = (h << 13) | (h >> 19);
                h *= 0x27D4EB2Fu;
                h ^= (uint)z * 0x165667B1u;
                h = (h << 13) | (h >> 19);
                h *= 0x85EBCA6Bu;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        private static float Noise2(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int zi = Mathf.FloorToInt(z);
            float fx = x - xi;
            float fz = z - zi;
            float u = fx * fx * (3f - (2f * fx));
            float v = fz * fz * (3f - (2f * fz));
            float a = Hash01(xi, 0, zi, seed);
            float b = Hash01(xi + 1, 0, zi, seed);
            float c = Hash01(xi, 0, zi + 1, seed);
            float d = Hash01(xi + 1, 0, zi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Noise3(float x, float y, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            int zi = Mathf.FloorToInt(z);
            float fx = x - xi;
            float fy = y - yi;
            float fz = z - zi;
            float u = fx * fx * (3f - (2f * fx));
            float v = fy * fy * (3f - (2f * fy));
            float w = fz * fz * (3f - (2f * fz));
            float c000 = Hash01(xi, yi, zi, seed);
            float c100 = Hash01(xi + 1, yi, zi, seed);
            float c010 = Hash01(xi, yi + 1, zi, seed);
            float c110 = Hash01(xi + 1, yi + 1, zi, seed);
            float c001 = Hash01(xi, yi, zi + 1, seed);
            float c101 = Hash01(xi + 1, yi, zi + 1, seed);
            float c011 = Hash01(xi, yi + 1, zi + 1, seed);
            float c111 = Hash01(xi + 1, yi + 1, zi + 1, seed);
            float x00 = Mathf.Lerp(c000, c100, u);
            float x10 = Mathf.Lerp(c010, c110, u);
            float x01 = Mathf.Lerp(c001, c101, u);
            float x11 = Mathf.Lerp(c011, c111, u);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, v), Mathf.Lerp(x01, x11, v), w);
        }
    }
}
