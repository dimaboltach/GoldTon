using System;
using System.Collections.Generic;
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
            // the Heart is the jackpot. Totals ~31 kg of gold in the mountain against ~9.4 kg for all 55 upgrades.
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
    /// Deterministic voxel mountain (104 x 76 x 104 voxels of 0.5 m = 52 x 38 x 52 m).
    /// Pure data + rules: generation of the shape, strata, ore veins, crystal geodes, caves and the Heart;
    /// sphere digging with hardness scaling, soft rock settling (soil/sandstone crumbles down into holes),
    /// structural collapse (rock disconnected from the ground falls off) and a compact RLE snapshot for saves.
    /// </summary>
    public sealed class MountainGrid
    {
        public const int DefaultSeed = 7401;
        public const int NX = 104;
        public const int NY = 76;
        public const int NZ = 104;
        public const int SectionSize = 8;
        public const float VoxelSize = 0.5f;
        public static readonly Vector3 Origin = new Vector3(-26f, 0f, -18f);
        public static readonly Vector3 MountainCenter = new Vector3(0f, 0f, 8f);
        public const float BaseRadius = 23.0f;
        public const float MaxHeight = 34.5f;
        public static readonly Vector3 HeartCenter = new Vector3(0f, 3.6f, 8f);
        public const float HeartRadius = 1.15f;
        public const float ChamberFloorY = 1.0f;

        public const int SectionsX = (NX + SectionSize - 1) / SectionSize;
        public const int SectionsY = (NY + SectionSize - 1) / SectionSize;
        public const int SectionsZ = (NZ + SectionSize - 1) / SectionSize;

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
            Caves = new[]
            {
                new CaveInfo { Index = 1, Name = "Верхняя пещера", Center = new Vector3(3.5f, 19.5f, 11.5f), Radius = 3.4f },
                new CaveInfo { Index = 2, Name = "Нижний грот", Center = new Vector3(9.5f, 9.0f, 13.0f), Radius = 3.8f },
                new CaveInfo { Index = 3, Name = "Старая выработка", Center = new Vector3(-10.0f, 13.0f, 9.5f), Radius = 3.6f },
                new CaveInfo { Index = 4, Name = "Сердце горы", Center = new Vector3(0f, 3.0f, 8.0f), Radius = 3.2f }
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

        public static int Index(int x, int y, int z)
        {
            return x + (NX * (z + (NZ * y)));
        }

        public static Vector3 VoxelCenter(int x, int y, int z)
        {
            return new Vector3(Origin.x + ((x + 0.5f) * VoxelSize), (y + 0.5f) * VoxelSize, Origin.z + ((z + 0.5f) * VoxelSize));
        }

        public static bool InBounds(int x, int y, int z)
        {
            return x >= 0 && x < NX && y >= 0 && y < NY && z >= 0 && z < NZ;
        }

        public static void WorldToVoxel(Vector3 world, out int x, out int y, out int z)
        {
            x = Mathf.FloorToInt((world.x - Origin.x) / VoxelSize);
            y = Mathf.FloorToInt(world.y / VoxelSize);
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

        /// <summary>Original top surface height of the column (world y, 0 when there is no rock there).</summary>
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

            return _surfaceY[x + (NX * z)] - ((y + 0.5f) * VoxelSize);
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
                        if (!IsSolid(vx, vy, vz))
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
            minX = Mathf.Max(0, minX); minY = Mathf.Max(0, minY); minZ = Mathf.Max(0, minZ);
            maxX = Mathf.Min(NX - 1, maxX); maxY = Mathf.Min(NY - 1, maxY); maxZ = Mathf.Min(NZ - 1, maxZ);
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

            // 3. Soft rock (soil / sandstone) crumbles down into the holes it can reach.
            SettleSoftRock(carveMinX - 2, carveMaxX + 2, carveMinZ - 2, carveMaxZ + 2, result);
            // 4. Rock no longer connected to the ground collapses off the mountain.
            CollapseUnsupported(ref result);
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

        private void CollapseUnsupported(ref DigResult result)
        {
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

        // ------------------------------------------------------------------ Snapshot (RLE)

        /// <summary>Run-length encoding of the voxel materials: pairs [value, run length 1..255].</summary>
        public byte[] EncodeMaterials()
        {
            var data = new List<byte>(_materials.Length / 4);
            int i = 0;
            while (i < _materials.Length)
            {
                byte value = _materials[i];
                int run = 1;
                while (i + run < _materials.Length && _materials[i + run] == value && run < 255)
                {
                    run++;
                }

                data.Add(value);
                data.Add((byte)run);
                i += run;
            }

            return data.ToArray();
        }

        /// <summary>Applies an RLE snapshot; returns false when the data is malformed (the fresh mountain stays).</summary>
        public bool ApplySnapshot(byte[] rle, int openedCaveMask, bool heartBroken, int blocksBroken, int veinVoxels, int crystalVoxels, float deepestDepth, int deepestMaterial)
        {
            if (rle == null || rle.Length == 0 || (rle.Length % 2) != 0)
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

        private void Generate()
        {
            var shapes = new List<CaveShape>
            {
                // The heart chamber and the hidden caves; tunnels connect cave 1 with cave 3 and cave 2 with the chamber.
                new CaveShape(4, new Vector3(0f, 3.0f, 8f), new Vector3(0f, 3.0f, 8f), 3.2f, 3.2f),
                new CaveShape(1, new Vector3(3.5f, 19.5f, 11.5f), new Vector3(3.5f, 19.5f, 11.5f), 3.4f, 3.4f),
                new CaveShape(1, new Vector3(3.5f, 19.5f, 11.5f), new Vector3(-10.0f, 13.0f, 9.5f), 1.3f, 1.3f),
                new CaveShape(2, new Vector3(9.5f, 9.0f, 13.0f), new Vector3(9.5f, 9.0f, 13.0f), 3.8f, 3.8f),
                new CaveShape(2, new Vector3(9.5f, 9.0f, 13.0f), new Vector3(2.6f, 3.9f, 9.0f), 1.15f, 1.15f),
                new CaveShape(3, new Vector3(-10.0f, 13.0f, 9.5f), new Vector3(-10.0f, 13.0f, 9.5f), 3.6f, 3.6f)
            };
            // Ten crystal geodes scattered through the big mountain (some sit on cave walls as crystal outcrops).
            Vector3[] geodes =
            {
                new Vector3(6.0f, 16.0f, 12.0f),
                new Vector3(12.0f, 6.5f, 13.0f),
                new Vector3(-10.5f, 8.5f, 8.5f),
                new Vector3(-5.5f, 9.0f, 3.0f),
                new Vector3(8.5f, 13.0f, 4.0f),
                new Vector3(4.5f, 3.2f, -1.5f),
                new Vector3(-14.5f, 5.0f, 8.5f),
                new Vector3(1.5f, 23.0f, 9.0f),
                new Vector3(15.0f, 3.4f, 7.0f),
                new Vector3(-3.0f, 7.0f, 19.0f)
            };
            float[] geodeRadii = { 1.6f, 1.9f, 1.8f, 2.2f, 2.1f, 2.0f, 1.8f, 1.5f, 1.7f, 1.9f };

            var heights = new float[NX * NZ];
            for (int z = 0; z < NZ; z++)
            {
                for (int x = 0; x < NX; x++)
                {
                    float wx = Origin.x + ((x + 0.5f) * VoxelSize);
                    float wz = Origin.z + ((z + 0.5f) * VoxelSize);
                    float dx = wx - MountainCenter.x;
                    float dz = wz - MountainCenter.z;
                    float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
                    // Shape overhaul (feedback 17.12.2026: «гора выглядит как куча»): instead of a smooth round cone
                    // the massif now has a star-shaped footprint with spurs and bays, a steep main summit, radial
                    // buttress ridges and gullies on the mid slopes, horizontal rock benches (terraces) and four
                    // jagged secondary shoulders. Near the very summit the height is unchanged so the hidden caves,
                    // geodes and the Heart stay buried; the base stays inside the same ~23-25 m footprint.
                    float theta = Mathf.Atan2(dz, dx);
                    float footprint = BaseRadius * (0.97f + (0.10f * Noise2(wx * 0.055f, wz * 0.055f, Seed + 5))
                        + (0.055f * Mathf.Cos((3f * theta) + 0.8f)) + (0.035f * Mathf.Cos((5f * theta) + 2.1f)));
                    float radius = Mathf.Min(24.3f, footprint);
                    float t = 1f - (dist / radius);
                    float h = 0f;
                    if (t > 0f)
                    {
                        float main = MaxHeight * Mathf.Pow(t, 1.0f);
                        // Buttress ridges & gullies on the mid/lower slopes; fade out toward the summit.
                        float rimBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.84f - t) / 0.34f));
                        float ridge = Noise2((Mathf.Cos(theta) * 1.9f) + 3.1f, (Mathf.Sin(theta) * 1.9f) + 7.7f, Seed + 41);
                        main *= 1f + (((ridge - 0.47f) * 2f) * 0.17f * rimBlend);
                        main += (Noise2(wx * 0.11f, wz * 0.11f, Seed + 9) - 0.5f) * 4.6f * t;
                        main += (Noise2(wx * 0.28f, wz * 0.28f, Seed + 11) - 0.5f) * 1.6f * t;
                        // Stepped rock benches: rocky ledges instead of a smooth heap.
                        float bench = Mathf.Sin((main * 0.66f) + (Noise2(wx * 0.07f, wz * 0.08f, Seed + 51) * 3.4f));
                        main += bench * 1.05f * t * rimBlend;
                        h = Mathf.Max(0f, main);
                        h = Mathf.Max(h, ShoulderHeight(wx, wz, MountainCenter.x - 11.8f, MountainCenter.z - 3.0f, 11.2f, MaxHeight * 0.72f, Seed + 61));
                        h = Mathf.Max(h, ShoulderHeight(wx, wz, MountainCenter.x + 10.9f, MountainCenter.z + 2.2f, 10.6f, MaxHeight * 0.68f, Seed + 67));
                        h = Mathf.Max(h, ShoulderHeight(wx, wz, MountainCenter.x - 1.6f, MountainCenter.z + 11.4f, 10.4f, MaxHeight * 0.64f, Seed + 71));
                        h = Mathf.Max(h, ShoulderHeight(wx, wz, MountainCenter.x + 3.8f, MountainCenter.z - 10.6f, 9.2f, MaxHeight * 0.56f, Seed + 73));
                    }

                    bool insideMargin = x >= 3 && x <= NX - 4 && z >= 3 && z <= NZ - 4;
                    h = insideMargin ? Mathf.Clamp(h, 0f, 36.0f) : 0f;
                    heights[x + (NX * z)] = h;
                }
            }

            for (int z = 0; z < NZ; z++)
            {
                for (int x = 0; x < NX; x++)
                {
                    float surface = heights[x + (NX * z)];
                    if (surface <= 0.1f)
                    {
                        continue;
                    }

                    float wx = Origin.x + ((x + 0.5f) * VoxelSize);
                    float wz = Origin.z + ((z + 0.5f) * VoxelSize);
                    float topY = 0f;
                    for (int y = 0; y < NY; y++)
                    {
                        float wy = (y + 0.5f) * VoxelSize;
                        if (wy > surface)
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
                            if (Mathf.Abs(veinNoise - 0.5f) < 0.034f)
                            {
                                material = RockMaterial.GoldVein;
                            }
                            else if (depthBelow > 3.0f && material >= RockMaterial.Shale)
                            {
                                float veinNoise2 = Noise3((wx * 0.14f) + 11f, (wy * 0.33f) + 3f, wz * 0.14f, Seed + 37);
                                if (Mathf.Abs(veinNoise2 - 0.55f) < 0.022f)
                                {
                                    material = RockMaterial.GoldVein;
                                }
                            }
                        }

                        _materials[Index(x, y, z)] = (byte)material;
                        topY = wy + (VoxelSize * 0.5f);
                    }

                    _surfaceY[x + (NX * z)] = topY;
                }
            }

            // Crystal geodes before the caves are carved: geodes that overlap a cavity stay as crystal outcrops on its walls.
            for (int g = 0; g < geodes.Length; g++)
            {
                Vector3 center = geodes[g];
                float radius = geodeRadii[g];
                WorldToVoxel(center - Vector3.one * (radius + VoxelSize), out int minX, out int minY, out int minZ);
                WorldToVoxel(center + Vector3.one * (radius + VoxelSize), out int maxX, out int maxY, out int maxZ);
                for (int y = Mathf.Max(0, minY); y <= Mathf.Min(NY - 1, maxY); y++)
                {
                    for (int z = Mathf.Max(0, minZ); z <= Mathf.Min(NZ - 1, maxZ); z++)
                    {
                        for (int x = Mathf.Max(0, minX); x <= Mathf.Min(NX - 1, maxX); x++)
                        {
                            int idx = Index(x, y, z);
                            if (_materials[idx] == 0)
                            {
                                continue;
                            }

                            if ((VoxelCenter(x, y, z) - center).sqrMagnitude <= radius * radius)
                            {
                                _materials[idx] = (byte)RockMaterial.Crystal;
                            }
                        }
                    }
                }
            }

            // Carve the caves and tunnels.
            for (int y = 0; y < NY; y++)
            {
                for (int z = 0; z < NZ; z++)
                {
                    for (int x = 0; x < NX; x++)
                    {
                        int idx = Index(x, y, z);
                        if (_materials[idx] == 0)
                        {
                            continue;
                        }

                        Vector3 world = VoxelCenter(x, y, z);
                        for (int s = 0; s < shapes.Count; s++)
                        {
                            CaveShape shape = shapes[s];
                            // Keep the heart chamber floor solid: it never carves below ChamberFloorY.
                            if (shape.CaveIndex == 4 && world.y < ChamberFloorY)
                            {
                                continue;
                            }

                            if (DistanceToShape(world, shape) <= shape.Ra)
                            {
                                _materials[idx] = 0;
                                _caveMask[idx] = (byte)shape.CaveIndex;
                                break;
                            }
                        }
                    }
                }
            }

            // The Heart of the mountain: a golden core on a vein pedestal in the middle of the heart chamber.
            for (int y = 0; y < NY; y++)
            {
                for (int z = 0; z < NZ; z++)
                {
                    for (int x = 0; x < NX; x++)
                    {
                        Vector3 world = VoxelCenter(x, y, z);
                        float horizontal = new Vector2(world.x - MountainCenter.x, world.z - MountainCenter.z).magnitude;
                        int idx = Index(x, y, z);
                        if (horizontal <= 0.72f && world.y >= 0.4f && world.y <= 3.0f)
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

            // Stats for balance tests and HUD counters.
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
            hs += (Noise2(wx * 0.16f, wz * 0.16f, seed + 3) - 0.5f) * 3.2f * tt;
            hs += Mathf.Sin((hs * 0.8f) + (Noise2(wx * 0.09f, wz * 0.09f, seed + 5) * 3.0f)) * 0.7f * tt;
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
