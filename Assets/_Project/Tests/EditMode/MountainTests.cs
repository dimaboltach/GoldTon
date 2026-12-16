using System;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    public sealed class MountainTests
    {
        [Test]
        public void Mountain_Generation_IsDeterministic_WithStrataVeinsCavesAndHeart()
        {
            var first = new MountainGrid();
            var second = new MountainGrid();
            Assert.That(first.InitialGoldDg, Is.EqualTo(second.InitialGoldDg), "Generation must be deterministic.");
            Assert.That(first.CountSolid(), Is.EqualTo(second.CountSolid()));

            int solid = first.CountSolid();
            Debug.Log($"[Mountain] solid={solid} goldDg={first.InitialGoldDg} ({first.InitialGoldDg / 10f} g) counts: soil={first.CountMaterial(RockMaterial.Soil)} sandstone={first.CountMaterial(RockMaterial.Sandstone)} clay={first.CountMaterial(RockMaterial.Clay)} shale={first.CountMaterial(RockMaterial.Shale)} granite={first.CountMaterial(RockMaterial.Granite)} basalt={first.CountMaterial(RockMaterial.Basalt)} vein={first.CountMaterial(RockMaterial.GoldVein)} crystal={first.CountMaterial(RockMaterial.Crystal)} heart={first.CountMaterial(RockMaterial.HeartGold)}");
            Assert.That(solid, Is.GreaterThan(8000), "The mountain must be huge (tens of thousands of voxels).");
            Assert.That(first.CountMaterial(RockMaterial.Soil), Is.GreaterThan(100));
            Assert.That(first.CountMaterial(RockMaterial.Sandstone), Is.GreaterThan(200));
            Assert.That(first.CountMaterial(RockMaterial.Clay), Is.GreaterThan(200));
            Assert.That(first.CountMaterial(RockMaterial.Shale), Is.GreaterThan(200));
            Assert.That(first.CountMaterial(RockMaterial.Granite), Is.GreaterThan(200));
            Assert.That(first.CountMaterial(RockMaterial.Basalt), Is.GreaterThan(100));
            Assert.That(first.CountMaterial(RockMaterial.GoldVein), Is.GreaterThan(30), "Ore veins must be present.");
            Assert.That(first.CountMaterial(RockMaterial.Crystal), Is.GreaterThan(20), "Crystal geodes must be present.");
            Assert.That(first.CountMaterial(RockMaterial.HeartGold), Is.GreaterThan(3), "The Heart of the mountain must exist.");
            Assert.That(first.InitialGoldDg, Is.GreaterThan(1000000L), "The mountain holds plenty of gold for upgrades.");

            // The summit is high above the meadow and solid; the heart chamber is hollow air with the heart core inside.
            float summit = first.GetSurfaceY(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z);
            Assert.That(summit, Is.GreaterThan(14f), "The mountain should be at least ~15 m tall.");
            MountainGrid.WorldToVoxel(new Vector3(0f, summit - 1f, 8f), out int sx, out int sy, out int sz);
            Assert.That(first.IsSolid(sx, sy, sz), Is.True, "The summit column is solid rock.");
            MountainGrid.WorldToVoxel(new Vector3(1.75f, 2.25f, 8.25f), out int ax, out int ay, out int az);
            Assert.That(first.GetMaterial(ax, ay, az), Is.EqualTo(RockMaterial.Air), "The heart chamber must be hollow.");
            Assert.That(first.GetCaveIndexAt(ax, ay, az), Is.EqualTo(4), "The chamber air is tagged as the heart cave.");
            Assert.That(first.GetMaterial(26, 7, 26), Is.EqualTo(RockMaterial.HeartGold), "The heart core sits at the centre of the chamber.");
            Assert.That(first.GetMaterial(25, 2, 25), Is.EqualTo(RockMaterial.GoldVein), "A vein pedestal stands under the heart.");
        }

        [Test]
        public void Mountain_DigSphere_RemovesVoxels_YieldsGold_AndTracksDepth()
        {
            var grid = new MountainGrid();
            long goldBefore = grid.InitialGoldDg;
            int solidBefore = grid.CountSolid();
            float summit = grid.GetSurfaceY(0f, 8f);
            Vector3 strike = new Vector3(0f, summit - 0.2f, 8f);
            DigResult result = grid.DigSphere(strike, 0.45f, 3.0f);
            Assert.That(result.RemovedVoxels, Is.GreaterThan(0));
            Assert.That(result.GoldDg, Is.GreaterThan(0L), "Even topsoil carries traces of gold.");
            Assert.That(result.FirstMaterial, Is.GreaterThan(0));
            Assert.That(grid.CountSolid(), Is.EqualTo(solidBefore - result.RemovedVoxels - result.CollapsedVoxels), "Dug voxels plus any rock that collapsed off the slope.");
            Assert.That(grid.DeepestDepthMeters, Is.GreaterThan(0f));
            Assert.That(grid.BlocksBroken, Is.EqualTo(result.RemovedVoxels));
            Assert.That(grid.ComputeRemainingGoldDg(), Is.LessThan(goldBefore));

            // A second, lower strike goes deeper and sets a new depth record.
            float depthBefore = grid.DeepestDepthMeters;
            DigResult deeper = grid.DigSphere(strike + Vector3.down * 1.2f, 0.6f, 6.0f);
            Assert.That(deeper.RemovedVoxels, Is.GreaterThan(0));
            Assert.That(grid.DeepestDepthMeters, Is.GreaterThan(depthBefore));
            Assert.That(grid.DeepestMaterial, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void Mountain_Dig_OpensCave_And_BreaksHeart()
        {
            var grid = new MountainGrid();
            CaveInfo cave = grid.Caves[0];
            // Dig right above the ceiling of cave 1: the broken voxel touches the cave air.
            Vector3 above = cave.Center + Vector3.up * (cave.Radius + 0.25f);
            DigResult result = grid.DigSphere(above, 0.4f, 30f);
            Assert.That(result.RemovedVoxels, Is.GreaterThan(0));
            Assert.That((result.NewlyOpenedCaveMask & (1 << cave.Index)) != 0, Is.True, "Breaking into a cave opens it.");
            Assert.That((grid.OpenedCaveMask & (1 << cave.Index)) != 0, Is.True);

            DigResult heart = grid.DigSphere(MountainGrid.HeartCenter, 0.5f, 30f);
            Assert.That(heart.HeartVoxels, Is.GreaterThan(0));
            Assert.That(heart.HeartBroken, Is.True);
            Assert.That(grid.HeartBroken, Is.True);
            Assert.That(heart.GoldDg, Is.GreaterThanOrEqualTo(4000L), "Heart gold is worth a fortune.");
        }

        [Test]
        public void Mountain_SoftRockSettles_AndUnsupportedRockCollapses()
        {
            var grid = new MountainGrid();
            // Soft settlement: a soil voxel suspended above air falls down one layer onto a rock spire connected to the ground.
            for (int y = 0; y <= 20; y++)
            {
                grid.SetVoxel(10, y, 10, RockMaterial.Shale);
            }

            grid.SetVoxel(10, 21, 10, RockMaterial.Air);
            grid.SetVoxel(10, 22, 10, RockMaterial.Soil);
            grid.SetVoxel(10, 23, 10, RockMaterial.Air);
            DigResult settled = grid.Settle();
            Assert.That(grid.GetMaterial(10, 21, 10), Is.EqualTo(RockMaterial.Soil), "Loose soil falls into the hole below.");
            Assert.That(grid.GetMaterial(10, 22, 10), Is.EqualTo(RockMaterial.Air));
            Assert.That(settled.DirtyMin.x, Is.LessThan(int.MaxValue));

            // Structural collapse: isolate a cube of rock from the ground and let the mountain settle.
            int cx = 12, cz = 26;
            int top = 0;
            for (int y = MountainGrid.NY - 1; y >= 0; y--)
            {
                if (grid.IsSolid(cx, y, cz))
                {
                    top = y;
                    break;
                }
            }

            Assert.That(top, Is.GreaterThan(3));
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    grid.SetVoxel(cx + dx, top, cz + dz, RockMaterial.Air);
                    if (dx != 0 || dz != 0)
                    {
                        grid.SetVoxel(cx + dx, top - 1, cz + dz, RockMaterial.Air);
                    }
                }
            }

            grid.SetVoxel(cx, top - 1, cz, RockMaterial.Air);
            grid.SetVoxel(cx, top, cz, RockMaterial.Granite);
            Assert.That(grid.IsSolid(cx, top, cz), Is.True);
            DigResult collapsed = grid.Settle();
            Assert.That(collapsed.CollapsedVoxels, Is.GreaterThanOrEqualTo(1), "Rock cut off from the ground must collapse.");
            Assert.That(grid.IsSolid(cx, top, cz), Is.False, "The isolated rock fell off.");
            Assert.That(collapsed.CollapseCenter, Is.Not.EqualTo(Vector3.zero));
        }

        [Test]
        public void Mountain_Snapshot_RoundTrip_AndMalformedRejection()
        {
            var grid = new MountainGrid();
            grid.DigSphere(new Vector3(0f, grid.GetSurfaceY(0f, 8f) - 0.5f, 8f), 0.5f, 8f);
            grid.DigSphere(MountainGrid.HeartCenter, 0.45f, 30f);
            byte[] data = grid.EncodeMaterials();
            Assert.That(data.Length, Is.GreaterThan(100));

            var restored = new MountainGrid();
            Assert.That(restored.ComputeRemainingGoldDg(), Is.Not.EqualTo(grid.ComputeRemainingGoldDg()));
            Assert.That(
                restored.ApplySnapshot(data, grid.OpenedCaveMask, grid.HeartBroken, grid.BlocksBroken, grid.VeinVoxelsBroken, grid.CrystalVoxelsBroken, grid.DeepestDepthMeters, grid.DeepestMaterial),
                Is.True);
            Assert.That(restored.ComputeRemainingGoldDg(), Is.EqualTo(grid.ComputeRemainingGoldDg()));
            Assert.That(restored.BlocksBroken, Is.EqualTo(grid.BlocksBroken));
            Assert.That(restored.HeartBroken, Is.EqualTo(grid.HeartBroken));
            Assert.That(restored.DeepestDepthMeters, Is.EqualTo(grid.DeepestDepthMeters));
            Assert.That(restored.OpenedCaveMask, Is.EqualTo(grid.OpenedCaveMask));
            Assert.That(restored.CountSolid(), Is.EqualTo(grid.CountSolid()));

            // Malformed data is rejected and the grid keeps its state.
            long before = restored.ComputeRemainingGoldDg();
            Assert.That(restored.ApplySnapshot(new byte[] { 1, 2, 3 }, 0, false, 0, 0, 0, 0f, -1), Is.False);
            Assert.That(restored.ApplySnapshot(new byte[] { 1, 0 }, 0, false, 0, 0, 0, 0f, -1), Is.False, "Zero run length is invalid.");
            Assert.That(restored.ApplySnapshot(new byte[] { 1, 1 }, 0, false, 0, 0, 0, 0f, -1), Is.False, "A too short snapshot is invalid.");
            Assert.That(restored.ComputeRemainingGoldDg(), Is.EqualTo(before));
        }

        [Test]
        public void SurfaceNetsMesher_BuildsOrganicSections_NotCubes()
        {
            var grid = new MountainGrid();
            int sections = 0;
            int totalQuads = 0;
            int materialsUsed = 0;
            var used = new bool[RockCatalog.Count - 1];
            for (int sy = 0; sy < MountainGrid.SectionsY; sy++)
            {
                for (int sz = 0; sz < MountainGrid.SectionsZ; sz++)
                {
                    for (int sx = 0; sx < MountainGrid.SectionsX; sx++)
                    {
                        SectionMeshData data = SurfaceNetsMesher.Build(grid, sx, sy, sz);
                        if (data.IsEmpty)
                        {
                            continue;
                        }

                        sections++;
                        Assert.That(data.Vertices.Count % 4, Is.EqualTo(0), "Surface Nets emits one flat-shaded vertex set per quad.");
                        for (int m = 0; m < data.Submeshes.Length; m++)
                        {
                            int count = data.Submeshes[m].Count;
                            Assert.That(count % 6, Is.EqualTo(0));
                            totalQuads += count / 6;
                            if (count > 0)
                            {
                                used[m] = true;
                            }
                        }

                        // Section-local coordinates: within the section box plus a one-voxel border.
                        float limit = (MountainGrid.SectionSize + 1) * MountainGrid.VoxelSize + 0.2f;
                        foreach (Vector3 vertex in data.Vertices)
                        {
                            Assert.That(vertex.x, Is.InRange(-0.6f, limit));
                            Assert.That(vertex.y, Is.InRange(-0.6f, limit));
                            Assert.That(vertex.z, Is.InRange(-0.6f, limit));
                        }
                    }
                }
            }

            for (int m = 0; m < used.Length; m++)
            {
                if (used[m]) materialsUsed++;
            }

            Debug.Log($"[SurfaceNets] sections={sections} quads={totalQuads} materialsUsed={materialsUsed}");
            Assert.That(sections, Is.GreaterThan(20), "The mountain must span many sections.");
            Assert.That(totalQuads, Is.GreaterThan(1500), "The mountain surface must be detailed.");
            Assert.That(materialsUsed, Is.GreaterThanOrEqualTo(7), "The outer surface shows most strata by material.");

            // Debris chunks are irregular low-poly rocks, not cubes.
            Mesh rock = SurfaceNetsMesher.CreateDebrisRockMesh(0, 0.24f);
            Assert.That(rock.vertexCount, Is.EqualTo(60));
            Assert.That(rock.triangles.Length, Is.EqualTo(60));
            Assert.That(rock.bounds.size.x, Is.GreaterThan(0.2f));
        }
    }
}
