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
            Assert.That(first.InitialGoldDg, Is.InRange(12000000L, 130000000L), "The huge mountain (80 x 110 x 80 m cell, with 40 m of underground rock in v2.30) holds plenty of gold for all upgrades and hours of digging.");

            // The summit is high above the meadow and solid; the heart chamber is hollow air with the heart core inside.
            float summit = first.GetSurfaceY(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z);
            Assert.That(summit, Is.GreaterThan(14f), "The mountain should be at least ~15 m tall.");
            float centerZ = MountainGrid.MountainCenter.z;
            MountainGrid.WorldToVoxel(new Vector3(MountainGrid.MountainCenter.x, summit - 1f, centerZ), out int sx, out int sy, out int sz);
            Assert.That(first.IsSolid(sx, sy, sz), Is.True, "The summit column is solid rock.");
            Assert.That(summit, Is.GreaterThan(52f), "The mountain is twice as tall now: ~68 m.");
            Assert.That(summit, Is.LessThanOrEqualTo(70f));
            MountainGrid.WorldToVoxel(new Vector3(1.75f, 6.5f, centerZ + 0.25f), out int ax, out int ay, out int az);
            Assert.That(first.GetMaterial(ax, ay, az), Is.EqualTo(RockMaterial.Air), "The heart chamber must be hollow.");
            Assert.That(first.GetCaveIndexAt(ax, ay, az), Is.EqualTo(4), "The chamber air is tagged as the heart cave.");
            MountainGrid.WorldToVoxel(MountainGrid.HeartCenter, out int hx, out int hy, out int hz);
            Assert.That(first.GetMaterial(hx, hy, hz), Is.EqualTo(RockMaterial.HeartGold), "The heart core sits at the centre of the chamber.");
            MountainGrid.WorldToVoxel(new Vector3(MountainGrid.MountainCenter.x, 3.25f, centerZ), out int px, out int py, out int pz);
            Assert.That(first.GetMaterial(px, py, pz), Is.EqualTo(RockMaterial.GoldVein), "A vein pedestal stands under the heart.");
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
            Assert.That(heart.GoldDg, Is.GreaterThanOrEqualTo(800L), "Heart gold is worth a fortune (800 dg = 80 g per voxel, ~3.8 kg total).");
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

            // Structural collapse: an isolated cube of rock floating in the air is cut off from the ground and falls.
            int cx = MountainGrid.NX / 2, cz = MountainGrid.NZ / 2;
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
            int isoY = Mathf.Min(MountainGrid.NY - 4, top + 4);
            grid.SetVoxel(cx, isoY, cz, RockMaterial.Granite);
            grid.SetVoxel(cx + 1, isoY, cz, RockMaterial.GoldVein);
            grid.SetVoxel(cx, isoY + 1, cz, RockMaterial.Shale);
            Assert.That(grid.IsSolid(cx, isoY, cz), Is.True);
            DigResult collapsed = grid.Settle();
            Assert.That(collapsed.CollapsedVoxels, Is.GreaterThanOrEqualTo(3), "Rock cut off from the ground must collapse.");
            Assert.That(grid.IsSolid(cx, isoY, cz), Is.False, "The isolated rock fell off.");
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
            var used = new bool[RockCatalog.Count]; // 9 rock submeshes + 1 turf-skin submesh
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
                        Assert.That(data.Uvs.Count, Is.EqualTo(data.Vertices.Count), "Every vertex gets a texture coordinate.");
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

        [Test]
        public void SectionSpanForVoxels_CoversNeighbourSectionsAtBorders()
        {
            // A voxel belongs to the cubes v-1 and v; a section owns cubes [s*8-1 .. s*8+8].
            // Old bug: digging near a section border left the neighbour section stale, opening see-through cracks.
            SurfaceNetsMesher.SectionSpanForVoxels(0, 0, MountainGrid.SectionsX, out int first, out int last);
            Assert.That(first, Is.EqualTo(0));
            Assert.That(last, Is.EqualTo(0));

            SurfaceNetsMesher.SectionSpanForVoxels(7, 7, MountainGrid.SectionsX, out first, out last);
            Assert.That(new[] { first, last }, Is.EqualTo(new[] { 0, 1 }), "Voxel 7 is a border voxel of section 1 (cube 7).");

            SurfaceNetsMesher.SectionSpanForVoxels(8, 8, MountainGrid.SectionsX, out first, out last);
            Assert.That(new[] { first, last }, Is.EqualTo(new[] { 0, 1 }), "Voxel 8 is the last cube of section 0 and the border cube of section 1.");

            SurfaceNetsMesher.SectionSpanForVoxels(9, 9, MountainGrid.SectionsX, out first, out last);
            Assert.That(new[] { first, last }, Is.EqualTo(new[] { 0, 1 }), "Voxel 9 touches section 0 through its border cube 8.");

            SurfaceNetsMesher.SectionSpanForVoxels(16, 16, MountainGrid.SectionsX, out first, out last);
            Assert.That(new[] { first, last }, Is.EqualTo(new[] { 1, 2 }));

            SurfaceNetsMesher.SectionSpanForVoxels(MountainGrid.NX - 1, MountainGrid.NX - 1, MountainGrid.SectionsX, out first, out last);
            Assert.That(new[] { first, last }, Is.EqualTo(new[] { MountainGrid.SectionsX - 1, MountainGrid.SectionsX - 1 }), "The last voxel clamps to the last section.");

            SurfaceNetsMesher.SectionSpanForVoxels(8, 12, MountainGrid.SectionsY, out first, out last);
            Assert.That(first, Is.LessThanOrEqualTo(1));
            Assert.That(last, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Tools_HaveDistinctEffectiveness_AndEachToolBeatsTheWrongOneOnItsRock()
        {
            // Soil: the pick is the universal fallback now that the shovel was removed (v2.23).
            var soilA = new MountainGrid();
            float summit = soilA.GetSurfaceY(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z);
            Vector3 soilPoint = new Vector3(MountainGrid.MountainCenter.x, summit - 0.3f, MountainGrid.MountainCenter.z);
            DigResult pickOnSoil = soilA.DigSphere(soilPoint, 0.36f, 0.8f, ToolId.Pick);
            Assert.That(pickOnSoil.RemovedVoxels, Is.GreaterThanOrEqualTo(1), "The nearest voxel always chips off.");

            // Granite: the jackhammer crushes it where the pick barely scratches (deep, away from bedrock edges).
            var graniteA = new MountainGrid();
            Assert.That(TryFindDeepVoxel(graniteA, RockMaterial.Granite, 12f, out int gx, out int gy, out int gz), Is.True);
            Vector3 granitePoint = MountainGrid.VoxelCenter(gx, gy, gz);
            var graniteB = new MountainGrid();
            DigResult pickOnGranite = graniteA.DigSphere(granitePoint, 0.50f, 3.0f, ToolId.Pick);
            DigResult jackOnGranite = graniteB.DigSphere(granitePoint, 0.50f, ToolCatalog.BasePower(ToolId.Jackhammer), ToolId.Jackhammer);
            Assert.That(jackOnGranite.RemovedVoxels, Is.GreaterThan(pickOnGranite.RemovedVoxels), "The jackhammer is the tool for hard rock (granite gets tougher with depth).");

            // Crystal: the diamond drill extracts more than the pick.
            var crystalA = new MountainGrid();
            Assert.That(TryFindVoxel(crystalA, RockMaterial.Crystal, out int cx, out int cy, out int cz), Is.True);
            Vector3 crystalPoint = MountainGrid.VoxelCenter(cx, cy, cz);
            var crystalB = new MountainGrid();
            DigResult pickOnCrystal = crystalA.DigSphere(crystalPoint, 0.50f, 3.0f, ToolId.Pick);
            DigResult drillOnCrystal = crystalB.DigSphere(crystalPoint, 0.50f, ToolCatalog.BasePower(ToolId.Drill), ToolId.Drill);
            Assert.That(drillOnCrystal.CrystalVoxels, Is.GreaterThan(pickOnCrystal.CrystalVoxels), "The drill extracts more crystal per swing than the pick.");
            Assert.That(drillOnCrystal.CrystalVoxels, Is.GreaterThanOrEqualTo(2));

            // Heart: the plasma cutter cuts the Heart faster than the pick.
            var heartA = new MountainGrid();
            var heartB = new MountainGrid();
            DigResult pickOnHeart = heartA.DigSphere(MountainGrid.HeartCenter, 0.60f, 4.0f, ToolId.Pick);
            DigResult cutterOnHeart = heartB.DigSphere(MountainGrid.HeartCenter, 0.60f, 4.0f, ToolId.Cutter);
            Assert.That(pickOnHeart.HeartVoxels, Is.EqualTo(0), "A pickaxe cannot even scratch the Heart: it needs a real tool.");
            Assert.That(cutterOnHeart.HeartVoxels, Is.GreaterThanOrEqualTo(2), "The cutter is the endgame tool for the Heart.");

            // Recommendation table used by the HUD hints.
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.Soil), Is.EqualTo(ToolId.Pick));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.Sandstone), Is.EqualTo(ToolId.Pick));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.Clay), Is.EqualTo(ToolId.Pick));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.Granite), Is.EqualTo(ToolId.Jackhammer));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.Basalt), Is.EqualTo(ToolId.Jackhammer));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.GoldVein), Is.EqualTo(ToolId.Drill));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.Crystal), Is.EqualTo(ToolId.Drill));
            Assert.That(ToolCatalog.BestToolFor(RockMaterial.HeartGold), Is.EqualTo(ToolId.Cutter));
            Assert.That(ToolCatalog.IsPoorFit(ToolId.Pick, RockMaterial.Granite), Is.False, "The pick is a fair all-rounder, not a poor fit.");

            // Hard-rock gate: some rocks simply cannot be broken by a weak tool — the right tool is required.
            float pickPower = ToolCatalog.BasePower(ToolId.Pick);
            Assert.That(ToolCatalog.CanBreak(ToolId.Pick, RockMaterial.Soil, pickPower), Is.True);
            Assert.That(ToolCatalog.CanBreak(ToolId.Pick, RockMaterial.Granite, pickPower), Is.True, "The pick scratches granite, slowly.");
            Assert.That(ToolCatalog.CanBreak(ToolId.Pick, RockMaterial.Basalt, pickPower), Is.False, "Basalt needs the jackhammer or better.");
            Assert.That(ToolCatalog.CanBreak(ToolId.Jackhammer, RockMaterial.Basalt, ToolCatalog.BasePower(ToolId.Jackhammer)), Is.True);
            Assert.That(ToolCatalog.CanBreak(ToolId.Pick, RockMaterial.HeartGold, pickPower), Is.False, "The Heart cannot be chipped with a pickaxe.");
            Assert.That(ToolCatalog.CanBreak(ToolId.Cutter, RockMaterial.HeartGold, ToolCatalog.BasePower(ToolId.Cutter)), Is.True);
            Assert.That(ToolCatalog.CanBreak(ToolId.Dynamite, RockMaterial.HeartGold, ToolCatalog.BasePower(ToolId.Dynamite)), Is.True);
        }

        [Test]
        public void MountainLayout_PickupsRestOnCaveFloor_OnTheBigMountain()
        {
            var grid = new MountainGrid();
            Vector3[] artifacts = MountainLayout.GetArtifactPositions(grid);
            Vector3[] nuggets = MountainLayout.GetNuggetPositions(grid);
            Assert.That(artifacts.Length, Is.EqualTo(MountainLayout.ArtifactCount));
            Assert.That(nuggets.Length, Is.EqualTo(MountainLayout.NuggetCount));

            for (int i = 0; i < artifacts.Length; i++)
            {
                Vector3 p = artifacts[i];
                Assert.That(grid.IsSolidWorld(p), Is.False, $"Artifact {i} at {p} is buried in rock.");
                Assert.That(HasFloorBelow(grid, p, 2.0f), Is.True, $"Artifact {i} at {p} has no floor under it.");
                AssertRestsOnFloor(grid, p, "Artifact " + i);
                AssertInsideMountain(grid, p, "Artifact " + i);
            }

            for (int i = 0; i < nuggets.Length; i++)
            {
                Vector3 p = nuggets[i];
                Assert.That(grid.IsSolidWorld(p), Is.False, $"Nugget {i} at {p} is buried in rock.");
                Assert.That(HasFloorBelow(grid, p, 2.0f), Is.True, $"Nugget {i} at {p} has no floor under it.");
                AssertRestsOnFloor(grid, p, "Nugget " + i);
                AssertInsideMountain(grid, p, "Nugget " + i);
            }

            // Cave findings sit near their caves; the second heart-chamber finding and two slope findings are around the Heart.
            for (int c = 0; c < grid.Caves.Length; c++)
            {
                CaveInfo cave = grid.Caves[c];
                float summitAbove = grid.GetSurfaceY(cave.Center.x, cave.Center.z);
                Assert.That(summitAbove, Is.GreaterThan(cave.Center.y + cave.Radius), $"Cave «{cave.Name}» must be fully enclosed by rock (surface {summitAbove:0.0} m).");
            }
        }

        [Test]
        public void Mountain_IsMuchBigger_AndAllStrataAreWellRepresented()
        {
            var grid = new MountainGrid();
            Assert.That(MountainGrid.NX, Is.GreaterThanOrEqualTo(96), "The mountain is 52 m wide now.");
            Assert.That(MountainGrid.NZ, Is.GreaterThanOrEqualTo(96));
            Assert.That(MountainGrid.NY, Is.EqualTo(220), "v2.30: 110 m tall voxel grid (40 m below ground + 70 m above).");
            Assert.That(MountainGrid.UndergroundVoxels, Is.EqualTo(80), "v2.30: 40 m of rock below the meadow.");
            Assert.That(MountainGrid.Origin.y, Is.EqualTo(-40f).Within(0.001f));
            Assert.That(grid.CountSolid(), Is.GreaterThan(120000), "~156 000 solid voxels: 8x the old mountain.");
            int[] counts = grid.InitialCounts;
            for (int material = (int)RockMaterial.Soil; material <= (int)RockMaterial.Basalt; material++)
            {
                Assert.That(counts[material], Is.GreaterThan(3000), $"Strata {RockCatalog.NameOf(material)} must be a substantial layer of the big mountain.");
            }

            Assert.That(counts[(int)RockMaterial.GoldVein], Is.GreaterThan(8000), "Many gold veins across the big mountain.");
            Assert.That(counts[(int)RockMaterial.Crystal], Is.GreaterThan(800), "Crystal geodes are scattered through it.");
            Assert.That(counts[(int)RockMaterial.HeartGold], Is.GreaterThan(10));
        }

        [Test]
        public void Crystals_AreDeepInside_NotOnTheSurface()
        {
            var grid = new MountainGrid();
            float minDepth = float.MaxValue;
            float shallowCount = 0f;
            Vector3 worst = Vector3.zero;
            int total = 0;
            for (int y = 0; y < MountainGrid.NY; y++)
            {
                for (int z = 0; z < MountainGrid.NZ; z++)
                {
                    for (int x = 0; x < MountainGrid.NX; x++)
                    {
                        if (grid.GetMaterial(x, y, z) != RockMaterial.Crystal) continue;
                        total++;
                        Vector3 w = MountainGrid.VoxelCenter(x, y, z);
                        float depth = grid.GetSurfaceY(w.x, w.z) - w.y;
                        if (depth < 3.5f) shallowCount++;
                        if (depth < minDepth) { minDepth = depth; worst = w; }
                    }
                }
            }

            Debug.Log($"[Mountain] crystals total={total} shallow(<3.5m)={shallowCount} minDepth={minDepth:0.00} at {worst}");
            Assert.That(total, Is.GreaterThan(800));
            Assert.That(minDepth, Is.GreaterThanOrEqualTo(3.5f), $"Crystal at {worst} is only {minDepth:0.00} m below the surface; crystals must sit deep inside the mountain.");
        }

        private static void AssertRestsOnFloor(MountainGrid grid, Vector3 position, string what)
        {
            // v2.23: pickups no longer hover: the layout point is just above the real top of the solid voxel below it.
            MountainGrid.WorldToVoxel(position, out int x, out int y, out int z);
            Assert.That(grid.IsSolid(x, y - 1, z), Is.True, what + " must rest on a solid floor voxel directly below.");
            float heightAboveVoxelBase = position.y - MountainGrid.VoxelBaseY(y);
            Assert.That(heightAboveVoxelBase, Is.InRange(0f, 0.03f), what + " hovers above the cave floor instead of resting on it.");
        }

        private static void AssertInsideMountain(MountainGrid grid, Vector3 position, string what)
        {
            // Feedback 16.12.2026: pickups must lie inside the mountain, never openly on the slopes. Since v2.28 the
            // deep crystal hall sits below the meadow (y < 0), so depth below the surface (not positive y) is checked.
            float depth = grid.GetSurfaceY(position.x, position.z) - position.y;
            Assert.That(depth, Is.GreaterThanOrEqualTo(1.5f), what + " is only " + depth.ToString("0.0") + " m below the surface (or outside the mountain footprint).");
            MountainGrid.WorldToVoxel(position, out int x, out int y, out int z);
            Assert.That(grid.GetCaveIndexAt(x, y, z), Is.GreaterThan(0), what + " must sit in a cave / the Heart chamber.");
        }

        [Test]
        public void Hardness_GrowsWithDepth_AndWeakPickaxeCannotBreakDeepGranite()
        {
            var grid = new MountainGrid();
            float basePick = ToolCatalog.BasePower(ToolId.Pick);
            float upgradedPick = basePick * 1.3f; // level 3 pickaxe card: +30 % power
            float jackhammer = ToolCatalog.BasePower(ToolId.Jackhammer);

            Assert.That(MountainGrid.EffectiveHardness(RockMaterial.Granite, 0f), Is.EqualTo(5.0f).Within(0.001f), "Surface rock keeps its base hardness.");
            Assert.That(MountainGrid.EffectiveHardness(RockMaterial.Granite, 20f), Is.GreaterThan(8f), "Deep granite is much tougher than surface granite.");
            Assert.That(MountainGrid.EffectiveHardness(RockMaterial.HeartGold, 30f), Is.EqualTo(11.0f).Within(0.001f), "The Heart keeps its tuned hardness (the cutter niche).");
            Assert.That(MountainGrid.CanBreakAt(RockMaterial.Granite, 0f, basePick, ToolId.Pick), Is.True, "At the surface even the starting pick scratches granite.");
            Assert.That(MountainGrid.CanBreakAt(RockMaterial.Granite, 12f, basePick, ToolId.Pick), Is.False, "Deep granite is too hard for the starting pick: upgrade the pick or take the jackhammer.");
            Assert.That(MountainGrid.CanBreakAt(RockMaterial.Granite, 12f, upgradedPick, ToolId.Pick), Is.True, "An upgraded pickaxe handles deep granite (slowly).");
            Assert.That(MountainGrid.CanBreakAt(RockMaterial.Granite, 12f, jackhammer, ToolId.Jackhammer), Is.True);
            Assert.That(MountainGrid.CanBreakAt(RockMaterial.Shale, 12f, basePick, ToolId.Pick), Is.True, "Soft strata stay diggable by the starting pick deeper down.");

            // Find a granite voxel deep inside the mountain and hit it with the base pick: too hard, nothing is chipped.
            int gx = -1, gy = -1, gz = -1;
            for (int y = 12; y < MountainGrid.NY - 12 && gx < 0; y++)
            {
                for (int z = 10; z < MountainGrid.NZ - 10 && gx < 0; z++)
                {
                    for (int x = 10; x < MountainGrid.NX - 10 && gx < 0; x++)
                    {
                        if (grid.GetMaterial(x, y, z) != RockMaterial.Granite || grid.GetVoxelDepthMeters(x, y, z) < 12f)
                        {
                            continue;
                        }

                        // v2.30: probe granite under the real mountain footprint (the flat cap columns are protected).
                        Vector3 probe = MountainGrid.VoxelCenter(x, y, z);
                        if (!grid.IsMountainFootprint(probe.x, probe.z))
                        {
                            continue;
                        }

                        // A granite voxel surrounded by hard rock only (no softer neighbour that a weak pick could chip).
                        bool surrounded = true;
                        for (int side = 0; side < 6 && surrounded; side++)
                        {
                            int nx = x + (side == 0 ? 1 : side == 1 ? -1 : 0);
                            int ny = y + (side == 2 ? 1 : side == 3 ? -1 : 0);
                            int nz = z + (side == 4 ? 1 : side == 5 ? -1 : 0);
                            RockMaterial near = grid.GetMaterial(nx, ny, nz);
                            if (near != RockMaterial.Granite && near != RockMaterial.Basalt && near != RockMaterial.Air)
                            {
                                surrounded = false;
                            }
                        }

                        if (surrounded)
                        {
                            gx = x; gy = y; gz = z;
                        }
                    }
                }
            }

            Assert.That(gx, Is.GreaterThanOrEqualTo(0), "The mountain must contain deep granite.");
            Vector3 point = MountainGrid.VoxelCenter(gx, gy, gz);
            DigResult weak = grid.DigSphere(point, 0.5f, basePick, ToolId.Pick);
            Assert.That(grid.IsSolid(gx, gy, gz), Is.True, "A base pickaxe cannot even chip the deep granite voxel under the crosshair.");
            Assert.That(grid.GetMaterial(gx, gy, gz), Is.EqualTo(RockMaterial.Granite));
            DigResult strong = grid.DigSphere(point, 0.5f, jackhammer, ToolId.Jackhammer);
            Assert.That(strong.RemovedVoxels, Is.GreaterThan(0), "The jackhammer (or an upgraded pick) breaks deep granite.");
            Assert.That(grid.IsSolid(gx, gy, gz), Is.False, "The deep granite voxel is gone after the jackhammer strike.");

            // Surface soil still yields to the starting pick.
            float centerZ = MountainGrid.MountainCenter.z;
            float summit = grid.GetSurfaceY(MountainGrid.MountainCenter.x, centerZ);
            Assert.That(summit, Is.GreaterThan(50f));
            DigResult top = grid.DigSphere(new Vector3(MountainGrid.MountainCenter.x, summit - 0.2f, centerZ), 0.4f, basePick, ToolId.Pick);
            Assert.That(top.RemovedVoxels, Is.GreaterThan(0), "The soft surface skin is always diggable.");
        }

        [Test]
        public void Mountain_Generation_VariesWithSeed_AndHasUndergroundCrystalHall()
        {
            var a = new MountainGrid(10101);
            var b = new MountainGrid(20202);
            var aAgain = new MountainGrid(10101);
            Assert.That(aAgain.CountSolid(), Is.EqualTo(a.CountSolid()), "Same seed => identical mountain.");
            Assert.That(aAgain.InitialGoldDg, Is.EqualTo(a.InitialGoldDg));
            Assert.That(a.InitialGoldDg, Is.Not.EqualTo(b.InitialGoldDg), "Different seeds => randomized ore / geodes / caves.");
            Assert.That(a.GeodeCount, Is.InRange(MountainGrid.GeodeCountMin, MountainGrid.GeodeCountMax));
            Assert.That(b.GeodeCount, Is.InRange(MountainGrid.GeodeCountMin, MountainGrid.GeodeCountMax));

            float silhouetteDelta = 0f;
            for (int z = 10; z < MountainGrid.NZ - 10; z += 10)
            {
                for (int x = 10; x < MountainGrid.NX - 10; x += 10)
                {
                    Vector3 w = MountainGrid.VoxelCenter(x, 60, z);
                    silhouetteDelta += Mathf.Abs(a.GetSurfaceY(w.x, w.z) - b.GetSurfaceY(w.x, w.z));
                }
            }

            Assert.That(silhouetteDelta, Is.GreaterThan(1f), "The mountain silhouette is regenerated from the seed.");

            // Deep crystal hall under the Heart chamber: open air below the meadow at y < 0, reachable by digging under.
            Assert.That(a.Caves.Length, Is.EqualTo(5));
            Assert.That(a.Caves[4].Index, Is.EqualTo(5));
            Vector3 hallCenter = new Vector3(MountainGrid.MountainCenter.x, -10f, MountainGrid.MountainCenter.z);
            Assert.That(a.IsSolidWorld(hallCenter), Is.False, "The crystal hall is a huge open chamber below the meadow.");
            MountainGrid.WorldToVoxel(hallCenter, out int hx, out int hy, out int hz);
            Assert.That(a.GetCaveIndexAt(hx, hy, hz), Is.EqualTo(5));
            Assert.That(a.IsSolidWorld(new Vector3(MountainGrid.MountainCenter.x, -16.25f, MountainGrid.MountainCenter.z)), Is.True, "The hall has a solid floor below HallFloorY.");

            // Digging under the meadow: the hall floor crumbles and sets a depth record well below y = 0.
            DigResult underground = a.DigSphere(new Vector3(MountainGrid.MountainCenter.x, -16.6f, MountainGrid.MountainCenter.z), 0.75f, 30f, ToolId.Dynamite);
            Assert.That(underground.RemovedVoxels, Is.GreaterThan(0), "The player can dig under the mountain.");
            Assert.That(a.DeepestDepthMeters, Is.GreaterThan(40f), "Tunnelling under the hall goes dozens of metres below the surface.");
            Assert.That(MountainLayout.GetArtifactPositions(a)[2].y, Is.LessThan(-10f), "One finding is hidden in the deep crystal hall.");
        }

        [Test]
        public void Mountain_V230_BlocksDiggingOnFlatGround_ButAllowsMining40mBelowTheMassif()
        {
            var grid = new MountainGrid();

            // Far outside the mountain grid (yard / meadow): the strike is ignored completely.
            DigResult offGrid = grid.DigSphere(new Vector3(-20f, 0f, -30f), 0.8f, 40f, ToolId.Dynamite);
            Assert.That(offGrid.AnyChange, Is.False, "Flat meadow / yard ground outside the mountain cannot be dug at all.");
            Assert.That(offGrid.RemovedVoxels, Is.EqualTo(0));

            // Flat apron inside the grid rectangle but outside the real mountain foot (surface is just the y=0 cap).
            float apronSurface = grid.GetSurfaceY(MountainGrid.MountainCenter.x, -16f);
            Assert.That(apronSurface, Is.LessThanOrEqualTo(MountainGrid.MinMountainSurfaceY), "South grid apron at z = -16 is flat ground.");
            Assert.That(grid.IsMountainFootprint(MountainGrid.MountainCenter.x, -16f), Is.False);
            int solidBefore = grid.CountSolid();
            DigResult apron = grid.DigSphere(new Vector3(MountainGrid.MountainCenter.x, 0f, -16f), 0.8f, 40f, ToolId.Dynamite);
            Assert.That(apron.AnyChange, Is.False, "The flat cap inside the grid rectangle is protected just like the meadow outside.");
            Assert.That(grid.CountSolid(), Is.EqualTo(solidBefore));

            // The real mountain foot is diggable.
            float centerSurface = grid.GetSurfaceY(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z);
            Assert.That(grid.IsMountainFootprint(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z), Is.True);
            DigResult top = grid.DigSphere(new Vector3(MountainGrid.MountainCenter.x, centerSurface - 0.3f, MountainGrid.MountainCenter.z), 0.5f, 8f);
            Assert.That(top.RemovedVoxels, Is.GreaterThan(0), "Mountain columns stay diggable.");

            // v2.30: the underground rock now reaches y = -40 m, so a deep tunnel under the massif breaks voxels there.
            Vector3 deepPoint = new Vector3(MountainGrid.MountainCenter.x, -37.5f, MountainGrid.MountainCenter.z);
            DigResult deep = grid.DigSphere(deepPoint, 0.75f, 500f);
            Assert.That(deep.RemovedVoxels, Is.GreaterThan(0), "Rock under the mountain can be mined down to the new -40 m bedrock.");
            float lowestRemovedY = MountainGrid.Origin.y + (deep.DirtyMin.y * MountainGrid.VoxelSize);
            Assert.That(lowestRemovedY, Is.LessThan(-33f), "The deep strike actually carved the new lower rock layers.");
            Assert.That(grid.IsMountainFootprint(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z), Is.True, "Deep digging never disables mining under the mountain.");
        }

        [Test]
        public void Mountain_V231_DigCollapseCheckIsLocal_AndFloatingRockStillCollapses()
        {
            var grid = new MountainGrid();
            float centerZ = MountainGrid.MountainCenter.z;
            float summit = grid.GetSurfaceY(MountainGrid.MountainCenter.x, centerZ);
            Assert.That(summit, Is.GreaterThan(40f));

            // A normal surface strike previously flood-filled the whole ~5.6M voxel grid on every swing (micro-freezes).
            DigResult first = grid.DigSphere(new Vector3(MountainGrid.MountainCenter.x, summit - 1f, centerZ), 0.8f, 300f);
            Assert.That(first.RemovedVoxels, Is.GreaterThan(0));
            Assert.That(grid.LastCollapseCheckedVoxels, Is.GreaterThan(0).And.LessThan(80000), "The collapse check only scans a small local box around the dig instead of the whole grid.");

            // An isolated rock cube floating above the freshly dug hole is still detected and collapses.
            MountainGrid.WorldToVoxel(new Vector3(MountainGrid.MountainCenter.x, summit - 0.1f, centerZ), out int vx, out int topIndex, out int vz);
            int floatIndex = topIndex + 3;
            grid.SetVoxel(vx, floatIndex, vz, RockMaterial.Granite);
            Assert.That(grid.IsSolid(vx, floatIndex, vz), Is.True);
            DigResult second = grid.DigSphere(new Vector3(MountainGrid.MountainCenter.x, summit - 1.6f, centerZ), 0.5f, 120f);
            Assert.That(second.CollapsedVoxels, Is.GreaterThanOrEqualTo(1), "Rock cut off from the mountain still collapses with the local check.");
            Assert.That(grid.GetMaterial(vx, floatIndex, vz), Is.EqualTo(RockMaterial.Air), "The floating cube collapsed off the mountain.");
            Assert.That(grid.LastCollapseCheckedVoxels, Is.LessThan(80000));
        }

        private static bool HasFloorBelow(MountainGrid grid, Vector3 position, float maxDistance)
        {
            for (float dy = 0.3f; dy <= maxDistance; dy += 0.25f)
            {
                if (grid.IsSolidWorld(position + (Vector3.down * dy)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindVoxel(MountainGrid grid, RockMaterial material, out int fx, out int fy, out int fz)
        {
            return TryFindDeepVoxel(grid, material, 0f, out fx, out fy, out fz);
        }

        private static bool TryFindDeepVoxel(MountainGrid grid, RockMaterial material, float minDepth, out int fx, out int fy, out int fz)
        {
            for (int y = 10; y < MountainGrid.NY - 10; y++)
            {
                for (int z = 12; z < MountainGrid.NZ - 12; z++)
                {
                    for (int x = 12; x < MountainGrid.NX - 12; x++)
                    {
                        if (grid.GetMaterial(x, y, z) == material && grid.GetVoxelDepthMeters(x, y, z) >= minDepth)
                        {
                            // v2.30: only real mountain columns are diggable — the flat meadow cap columns are protected,
                            // so the probe voxel must lie under the mountain footprint.
                            Vector3 center = MountainGrid.VoxelCenter(x, y, z);
                            if (!grid.IsMountainFootprint(center.x, center.z))
                            {
                                continue;
                            }

                            fx = x; fy = y; fz = z;
                            return true;
                        }
                    }
                }
            }

            fx = 0; fy = 0; fz = 0;
            return false;
        }
    }
}
