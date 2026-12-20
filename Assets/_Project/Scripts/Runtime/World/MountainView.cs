using System.Collections.Generic;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Scene view of the voxel mountain: every non-empty 8x8x8 voxel section keeps its own collision mesh,
    /// while the visible rock and outer snow overlay are merged into larger 4x4x4-section render chunks.
    /// v2.29 performance fix: previously every one of the ~3 000 surface sections was a separate renderer
    /// drawing 10 material submeshes (most of them empty) in both the main and shadow passes, which produced
    /// 61 000+ draw calls when the mountain filled the screen. Render chunks carry only the materials that
    /// are actually present and collapse that to ~1 000 draw calls. Digging rebuilds only the touched
    /// section colliders + their render chunks.
    /// </summary>
    public sealed class MountainView : MonoBehaviour
    {
        /// <summary>Sections per render chunk axis (4 sections = 32 voxels = 16 m).</summary>
        public const int ChunkSections = 4;

        public static int ChunksX => (MountainGrid.SectionsX + ChunkSections - 1) / ChunkSections;
        public static int ChunksY => (MountainGrid.SectionsY + ChunkSections - 1) / ChunkSections;
        public static int ChunksZ => (MountainGrid.SectionsZ + ChunkSections - 1) / ChunkSections;

        private sealed class Section
        {
            public GameObject Object;
            public MeshCollider Collider;
            public Mesh Mesh;
            public SectionMeshData Data;
            public int SnowTriangleCount;
            public bool NonEmpty;
        }

        private sealed class Chunk
        {
            public GameObject Object;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Material[] Materials;
            public Mesh Mesh;
            public GameObject SnowObject;
            public MeshFilter SnowFilter;
            public MeshRenderer SnowRenderer;
            public Mesh SnowMesh;
            public bool Active;
        }

        private sealed class Debris
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public Vector3 Velocity;
            public Vector3 AngularVelocity;
            public Quaternion Rotation;
            public float Age;
            public float Life;
            public Vector3 BaseScale;
            public bool Active;
        }

        [SerializeField] private int _seed = MountainGrid.DefaultSeed;
        // 9 rock materials for ids 1..9 (Soil, Sandstone, Clay, Shale, Granite, Basalt, GoldVein, Crystal, HeartGold)
        // plus index 9 = turf skin for upward faces of the topmost soft layer (submesh RockCatalog.Count - 1).
        [SerializeField] private Material[] _rockMaterials = new Material[RockCatalog.Count];
        [SerializeField] private Material _snowMaterial;

        private readonly Section[] _sections = new Section[MountainGrid.SectionsX * MountainGrid.SectionsY * MountainGrid.SectionsZ];
        private Chunk[] _chunks;
        private readonly List<Debris> _debris = new List<Debris>();
        private Mesh[] _debrisMeshes;
        private Transform _sectionsRoot;
        private Transform _chunksRoot;
        private Transform _debrisRoot;
        private int _debrisCursor;
        private const int MaxDebris = 42;

        // Reused scratch buffers for render-chunk assembly (avoids per-dig GC churn).
        private readonly List<Vector3> _chunkVertices = new List<Vector3>(8192);
        private readonly List<Vector2> _chunkUvs = new List<Vector2>(8192);
        private readonly List<int>[] _chunkSubmeshes = CreateScratchSubmeshes();
        private readonly List<Vector3> _chunkSnowVertices = new List<Vector3>(4096);
        private readonly List<int> _chunkSnowTriangles = new List<int>(6144);
        private readonly List<Material> _chunkMaterialBuffer = new List<Material>(RockCatalog.Count);
        private readonly HashSet<int> _dirtyChunks = new HashSet<int>();

        public MountainGrid Grid { get; private set; }

        public bool IsInitialized { get; private set; }

        public int NonEmptySectionCount { get; private set; }

        /// <summary>Number of active merged render chunks (rock + snow overlay), far fewer than sections.</summary>
        public int ActiveChunkCount { get; private set; }

        /// <summary>How many times a render chunk mesh has been assembled (diagnostics and tests).</summary>
        public int ChunkRebuildCount { get; private set; }

        public Material[] RockMaterials => _rockMaterials;

        /// <summary>How many section meshes have been rebuilt so far (diagnostics and tests).</summary>
        public int SectionRebuildCount { get; private set; }

        /// <summary>Total outer-surface snow overlay triangles across all sections (diagnostics and tests).</summary>
        public int TotalSnowTriangles { get; private set; }

        public Material SnowMaterial => _snowMaterial;

        public void ConfigureSnowMaterial(Material snowMaterial)
        {
            _snowMaterial = snowMaterial;
        }

        private static List<int>[] CreateScratchSubmeshes()
        {
            var lists = new List<int>[RockCatalog.Count];
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i] = new List<int>(1024);
            }

            return lists;
        }

        public int GetSectionSnowTriangleCount(int sx, int sy, int sz)
        {
            if (sx < 0 || sx >= MountainGrid.SectionsX || sy < 0 || sy >= MountainGrid.SectionsY || sz < 0 || sz >= MountainGrid.SectionsZ)
            {
                return 0;
            }

            Section section = _sections[SectionIndex(sx, sy, sz)];
            return section != null && section.NonEmpty ? section.SnowTriangleCount : 0;
        }

        /// <summary>Collision mesh of a section (null when the section is empty / inactive). Used by tests and tools.</summary>
        public Mesh GetSectionMesh(int sx, int sy, int sz)
        {
            if (sx < 0 || sx >= MountainGrid.SectionsX || sy < 0 || sy >= MountainGrid.SectionsY || sz < 0 || sz >= MountainGrid.SectionsZ)
            {
                return null;
            }

            Section section = _sections[SectionIndex(sx, sy, sz)];
            return section != null && section.NonEmpty && section.Object != null && section.Object.activeSelf ? section.Mesh : null;
        }

        public void Configure(Material[] rockMaterials, int seed = MountainGrid.DefaultSeed)
        {
            _seed = seed;
            if (rockMaterials != null && rockMaterials.Length > 0)
            {
                _rockMaterials = rockMaterials;
            }
        }

        /// <summary>Generates the voxel grid (if needed) and builds all section colliders and render chunks.</summary>
        public void Initialize(MountainGrid existingGrid = null)
        {
            if (IsInitialized)
            {
                return;
            }

            Grid = existingGrid ?? new MountainGrid(_seed);
            BuildRoots();
            BuildAllSections();
            IsInitialized = true;
        }

        /// <summary>Replaces the grid (after loading a save snapshot) and rebuilds every section and chunk.</summary>
        public void RebuildWithGrid(MountainGrid grid)
        {
            Grid = grid ?? new MountainGrid(_seed);
            if (_sectionsRoot == null || _chunksRoot == null)
            {
                BuildRoots();
            }

            BuildAllSections();
            IsInitialized = true;
        }

        private void BuildRoots()
        {
            if (_sectionsRoot == null)
            {
                var root = new GameObject("Sections");
                root.transform.SetParent(transform, false);
                _sectionsRoot = root.transform;
            }

            if (_chunksRoot == null)
            {
                var root = new GameObject("Chunks");
                root.transform.SetParent(transform, false);
                _chunksRoot = root.transform;
            }

            if (_chunks == null || _chunks.Length != ChunksX * ChunksY * ChunksZ)
            {
                _chunks = new Chunk[ChunksX * ChunksY * ChunksZ];
            }

            if (_debrisRoot == null)
            {
                var root = new GameObject("Debris");
                root.transform.SetParent(transform, false);
                _debrisRoot = root.transform;
            }

            if (_debrisMeshes == null)
            {
                _debrisMeshes = new Mesh[3];
                for (int i = 0; i < _debrisMeshes.Length; i++)
                {
                    _debrisMeshes[i] = SurfaceNetsMesher.CreateDebrisRockMesh(i, 0.24f);
                }
            }

            // v2.31: pre-create the whole debris pool once. Previously every dig instantiated new debris objects and
            // Destroy() removed them 2-3 s later, which caused GC/instantiation micro-freezes while digging.
            if (_debris.Count == 0)
            {
                for (int i = 0; i < MaxDebris; i++)
                {
                    var go = new GameObject("DebrisRock_" + i);
                    go.transform.SetParent(_debrisRoot, false);
                    go.layer = IgnoreRaycastLayer;
                    MeshFilter filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = _debrisMeshes[i % _debrisMeshes.Length];
                    MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    go.SetActive(false);
                    _debris.Add(new Debris { Object = go, Renderer = renderer, Active = false });
                }
            }
        }

        private static int SectionIndex(int sx, int sy, int sz)
        {
            return sx + (MountainGrid.SectionsX * (sz + (MountainGrid.SectionsZ * sy)));
        }

        private static int ChunkIndex(int cx, int cy, int cz)
        {
            return cx + (ChunksX * (cz + (ChunksZ * cy)));
        }

        private static int ChunkIndexForSection(int sx, int sy, int sz)
        {
            return ChunkIndex(sx / ChunkSections, sy / ChunkSections, sz / ChunkSections);
        }

        private void BuildAllSections()
        {
            NonEmptySectionCount = 0;
            TotalSnowTriangles = 0;
            ActiveChunkCount = 0;
            for (int i = 0; i < _sections.Length; i++)
            {
                Section section = _sections[i];
                if (section == null)
                {
                    continue;
                }

                section.NonEmpty = false;
                section.SnowTriangleCount = 0;
                section.Data = null;
                if (section.Object != null && section.Object.activeSelf)
                {
                    section.Object.SetActive(false);
                }
            }

            if (_chunks != null)
            {
                for (int i = 0; i < _chunks.Length; i++)
                {
                    if (_chunks[i] != null)
                    {
                        _chunks[i].Active = false;
                    }
                }
            }

            for (int sy = 0; sy < MountainGrid.SectionsY; sy++)
            {
                for (int sz = 0; sz < MountainGrid.SectionsZ; sz++)
                {
                    for (int sx = 0; sx < MountainGrid.SectionsX; sx++)
                    {
                        RebuildSectionData(sx, sy, sz);
                    }
                }
            }

            for (int cy = 0; cy < ChunksY; cy++)
            {
                for (int cz = 0; cz < ChunksZ; cz++)
                {
                    for (int cx = 0; cx < ChunksX; cx++)
                    {
                        RebuildChunk(cx, cy, cz);
                    }
                }
            }
        }

        /// <summary>Re-meshes one 8x8x8 section, updates its collision mesh and caches the surface data for chunk assembly.</summary>
        private void RebuildSectionData(int sx, int sy, int sz)
        {
            SectionRebuildCount++;
            int index = SectionIndex(sx, sy, sz);
            Section section = _sections[index];
            // v2.31: reuse the section's existing mesh data object (lists keep their capacity) instead of allocating
            // ~50 KB of fresh lists/arrays on every strike — this was the main source of GC micro-freezes while digging.
            SectionMeshData data = section != null && section.Data != null
                ? SurfaceNetsMesher.BuildInto(Grid, sx, sy, sz, section.Data)
                : SurfaceNetsMesher.Build(Grid, sx, sy, sz);
            int oldSnowTriangles = section != null ? section.SnowTriangleCount : 0;
            bool wasNonEmpty = section != null && section.NonEmpty;
            int newSnowTriangles = data.SnowTriangles.Count / 3;

            if (data.IsEmpty)
            {
                TotalSnowTriangles -= oldSnowTriangles;
                if (section != null)
                {
                    section.NonEmpty = false;
                    section.SnowTriangleCount = 0;
                    section.Data = null;
                    if (section.Object != null && section.Object.activeSelf)
                    {
                        section.Object.SetActive(false);
                    }
                }

                return;
            }

            if (section == null)
            {
                var go = new GameObject("Section_" + sx + "_" + sy + "_" + sz);
                go.transform.SetParent(_sectionsRoot, false);
                go.transform.localPosition = new Vector3(
                    MountainGrid.Origin.x + (sx * MountainGrid.SectionSize * MountainGrid.VoxelSize),
                    MountainGrid.Origin.y + (sy * MountainGrid.SectionSize * MountainGrid.VoxelSize),
                    MountainGrid.Origin.z + (sz * MountainGrid.SectionSize * MountainGrid.VoxelSize));
                go.layer = 0;
                MeshCollider collider = go.AddComponent<MeshCollider>();
                Mesh mesh = new Mesh { name = "MountainSection_" + sx + "_" + sy + "_" + sz };
                mesh.MarkDynamic();
                section = new Section
                {
                    Object = go,
                    Collider = collider,
                    Mesh = mesh
                };
                _sections[index] = section;
            }

            section.Data = data;
            section.NonEmpty = true;
            section.SnowTriangleCount = newSnowTriangles;
            if (!wasNonEmpty)
            {
                NonEmptySectionCount++;
            }

            TotalSnowTriangles += newSnowTriangles - oldSnowTriangles;
            if (!section.Object.activeSelf)
            {
                section.Object.SetActive(true);
            }

            ApplySectionColliderMesh(section, data);
        }

        /// <summary>Builds the compact collision mesh of one section (only materials that actually occur in it).</summary>
        private void ApplySectionColliderMesh(Section section, SectionMeshData data)
        {
            Mesh mesh = section.Mesh;
            mesh.Clear();
            mesh.SetVertices(data.Vertices);
            mesh.SetUVs(0, data.Uvs);
            int present = 0;
            for (int i = 0; i < data.Submeshes.Length; i++)
            {
                if (data.Submeshes[i].Count > 0)
                {
                    present++;
                }
            }

            mesh.subMeshCount = present;
            int submesh = 0;
            for (int i = 0; i < data.Submeshes.Length; i++)
            {
                if (data.Submeshes[i].Count > 0)
                {
                    mesh.SetTriangles(data.Submeshes[i], submesh++, false);
                }
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            section.Collider.sharedMesh = null;
            section.Collider.sharedMesh = mesh;
        }

        private Chunk EnsureChunk(int cx, int cy, int cz)
        {
            int index = ChunkIndex(cx, cy, cz);
            Chunk chunk = _chunks[index];
            if (chunk != null)
            {
                return chunk;
            }

            var go = new GameObject("Chunk_" + cx + "_" + cy + "_" + cz);
            go.transform.SetParent(_chunksRoot, false);
            go.transform.localPosition = new Vector3(
                MountainGrid.Origin.x + (cx * ChunkSections * MountainGrid.SectionSize * MountainGrid.VoxelSize),
                MountainGrid.Origin.y + (cy * ChunkSections * MountainGrid.SectionSize * MountainGrid.VoxelSize),
                MountainGrid.Origin.z + (cz * ChunkSections * MountainGrid.SectionSize * MountainGrid.VoxelSize));
            go.layer = 0;
            MeshFilter filter = go.AddComponent<MeshFilter>();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            Mesh mesh = new Mesh { name = "MountainChunk_" + cx + "_" + cy + "_" + cz };
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            chunk = new Chunk
            {
                Object = go,
                Filter = filter,
                Renderer = renderer,
                Mesh = mesh
            };
            _chunks[index] = chunk;
            return chunk;
        }

        /// <summary>
        /// Merges all non-empty sections of a 4x4x4-section chunk into one rock mesh (one submesh per material that
        /// is actually present) plus one optional outer-snow overlay mesh.
        /// </summary>
        private void RebuildChunk(int cx, int cy, int cz)
        {
            ChunkRebuildCount++;
            Chunk chunk = EnsureChunk(cx, cy, cz);
            _chunkVertices.Clear();
            _chunkUvs.Clear();
            for (int i = 0; i < _chunkSubmeshes.Length; i++)
            {
                _chunkSubmeshes[i].Clear();
            }

            _chunkSnowVertices.Clear();
            _chunkSnowTriangles.Clear();

            int sx0 = cx * ChunkSections;
            int sy0 = cy * ChunkSections;
            int sz0 = cz * ChunkSections;
            int sx1 = Mathf.Min(MountainGrid.SectionsX - 1, sx0 + ChunkSections - 1);
            int sy1 = Mathf.Min(MountainGrid.SectionsY - 1, sy0 + ChunkSections - 1);
            int sz1 = Mathf.Min(MountainGrid.SectionsZ - 1, sz0 + ChunkSections - 1);
            const float sectionMeters = MountainGrid.SectionSize * MountainGrid.VoxelSize;

            for (int sy = sy0; sy <= sy1; sy++)
            {
                for (int sz = sz0; sz <= sz1; sz++)
                {
                    for (int sx = sx0; sx <= sx1; sx++)
                    {
                        Section section = _sections[SectionIndex(sx, sy, sz)];
                        if (section == null || !section.NonEmpty || section.Data == null)
                        {
                            continue;
                        }

                        SectionMeshData data = section.Data;
                        int baseVertex = _chunkVertices.Count;
                        Vector3 offset = new Vector3((sx - sx0) * sectionMeters, (sy - sy0) * sectionMeters, (sz - sz0) * sectionMeters);
                        for (int v = 0; v < data.Vertices.Count; v++)
                        {
                            _chunkVertices.Add(data.Vertices[v] + offset);
                        }

                        for (int u = 0; u < data.Uvs.Count; u++)
                        {
                            _chunkUvs.Add(data.Uvs[u]);
                        }

                        for (int m = 0; m < data.Submeshes.Length && m < _chunkSubmeshes.Length; m++)
                        {
                            List<int> source = data.Submeshes[m];
                            if (source.Count == 0)
                            {
                                continue;
                            }

                            List<int> target = _chunkSubmeshes[m];
                            for (int t = 0; t < source.Count; t++)
                            {
                                target.Add(source[t] + baseVertex);
                            }
                        }

                        if (data.SnowTriangles.Count > 0)
                        {
                            int snowBase = _chunkSnowVertices.Count;
                            for (int v = 0; v < data.SnowVertices.Count; v++)
                            {
                                _chunkSnowVertices.Add(data.SnowVertices[v] + offset);
                            }

                            for (int t = 0; t < data.SnowTriangles.Count; t++)
                            {
                                _chunkSnowTriangles.Add(data.SnowTriangles[t] + snowBase);
                            }
                        }
                    }
                }
            }

            _chunkMaterialBuffer.Clear();
            for (int m = 0; m < _chunkSubmeshes.Length && m < _rockMaterials.Length; m++)
            {
                if (_chunkSubmeshes[m].Count > 0)
                {
                    _chunkMaterialBuffer.Add(_rockMaterials[m]);
                }
            }

            if (_chunkMaterialBuffer.Count == 0)
            {
                chunk.Object.SetActive(false);
                if (chunk.SnowObject != null && chunk.SnowObject.activeSelf)
                {
                    chunk.SnowObject.SetActive(false);
                }

                SetChunkActive(chunk, false);
                return;
            }

            if (!chunk.Object.activeSelf)
            {
                chunk.Object.SetActive(true);
            }

            Mesh mesh = chunk.Mesh;
            mesh.Clear();
            mesh.SetVertices(_chunkVertices);
            mesh.SetUVs(0, _chunkUvs);
            mesh.subMeshCount = _chunkMaterialBuffer.Count;
            int submesh = 0;
            for (int m = 0; m < _chunkSubmeshes.Length && submesh < _chunkMaterialBuffer.Count; m++)
            {
                if (_chunkSubmeshes[m].Count == 0)
                {
                    continue;
                }

                mesh.SetTriangles(_chunkSubmeshes[m], submesh++, false);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // Reuse the chunk's material array; only allocate when the set of visible materials actually changes.
            if (chunk.Materials == null || chunk.Materials.Length != _chunkMaterialBuffer.Count)
            {
                chunk.Materials = new Material[_chunkMaterialBuffer.Count];
            }

            for (int i = 0; i < chunk.Materials.Length; i++)
            {
                chunk.Materials[i] = _chunkMaterialBuffer[i];
            }

            chunk.Renderer.sharedMaterials = chunk.Materials;
            chunk.Filter.sharedMesh = mesh;

            if (_chunkSnowVertices.Count > 0 && _chunkSnowTriangles.Count > 0 && _snowMaterial != null)
            {
                if (chunk.SnowObject == null)
                {
                    var snowGo = new GameObject("Snow");
                    snowGo.transform.SetParent(chunk.Object.transform, false);
                    snowGo.transform.localPosition = Vector3.zero;
                    snowGo.transform.localRotation = Quaternion.identity;
                    snowGo.layer = 0;
                    chunk.SnowObject = snowGo;
                    chunk.SnowFilter = snowGo.AddComponent<MeshFilter>();
                    chunk.SnowRenderer = snowGo.AddComponent<MeshRenderer>();
                    chunk.SnowMesh = new Mesh { name = "MountainSnowChunk_" + cx + "_" + cy + "_" + cz };
                    chunk.SnowMesh.MarkDynamic();
                    chunk.SnowFilter.sharedMesh = chunk.SnowMesh;
                    chunk.SnowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    chunk.SnowRenderer.receiveShadows = true;
                }

                if (!chunk.SnowObject.activeSelf)
                {
                    chunk.SnowObject.SetActive(true);
                }

                Mesh snowMesh = chunk.SnowMesh;
                snowMesh.Clear();
                snowMesh.SetVertices(_chunkSnowVertices);
                snowMesh.SetTriangles(_chunkSnowTriangles, 0);
                snowMesh.RecalculateNormals();
                snowMesh.RecalculateBounds();
                chunk.SnowRenderer.sharedMaterial = _snowMaterial;
            }
            else if (chunk.SnowObject != null && chunk.SnowObject.activeSelf)
            {
                chunk.SnowObject.SetActive(false);
            }

            SetChunkActive(chunk, true);
        }

        private void SetChunkActive(Chunk chunk, bool active)
        {
            if (chunk.Active == active)
            {
                return;
            }

            chunk.Active = active;
            ActiveChunkCount += active ? 1 : -1;
        }

        private void RebuildRegion(Vector3Int minVoxel, Vector3Int maxVoxel)
        {
            if (minVoxel.x > maxVoxel.x)
            {
                return;
            }

            // Include the neighbouring sections on both sides: their border cubes share the changed voxels.
            SurfaceNetsMesher.SectionSpanForVoxels(minVoxel.x, maxVoxel.x, MountainGrid.SectionsX, out int sx0, out int sx1);
            SurfaceNetsMesher.SectionSpanForVoxels(minVoxel.y, maxVoxel.y, MountainGrid.SectionsY, out int sy0, out int sy1);
            SurfaceNetsMesher.SectionSpanForVoxels(minVoxel.z, maxVoxel.z, MountainGrid.SectionsZ, out int sz0, out int sz1);
            _dirtyChunks.Clear();
            for (int sy = sy0; sy <= sy1; sy++)
            {
                for (int sz = sz0; sz <= sz1; sz++)
                {
                    for (int sx = sx0; sx <= sx1; sx++)
                    {
                        RebuildSectionData(sx, sy, sz);
                        _dirtyChunks.Add(ChunkIndexForSection(sx, sy, sz));
                    }
                }
            }

            foreach (int chunkIndex in _dirtyChunks)
            {
                int cx = chunkIndex % ChunksX;
                int rem = chunkIndex / ChunksX;
                int cz = rem % ChunksZ;
                int cy = rem / ChunksZ;
                RebuildChunk(cx, cy, cz);
            }
        }

        /// <summary>
        /// Digs a sphere out of the mountain (hardness scaled by power), rebuilds touched sections and returns the
        /// outcome (gold, counters, collapse, cave openings, dirty bounds).
        /// </summary>
        public DigResult Dig(Vector3 center, float radius, float power, ToolId tool = ToolId.Pick)
        {
            if (Grid == null)
            {
                return new DigResult();
            }

            // Remember which rock sits at the strike point for debris colours / sounds.
            int hintMaterial = 0;
            MountainGrid.WorldToVoxel(center, out int hx, out int hy, out int hz);
            for (int ring = 0; ring <= 2 && hintMaterial == 0; ring++)
            {
                for (int dy = -ring; dy <= ring && hintMaterial == 0; dy++)
                {
                    for (int dz = -ring; dz <= ring && hintMaterial == 0; dz++)
                    {
                        for (int dx = -ring; dx <= ring && hintMaterial == 0; dx++)
                        {
                            int m = (int)Grid.GetMaterial(hx + dx, hy + dy, hz + dz);
                            if (m != 0)
                            {
                                hintMaterial = m;
                            }
                        }
                    }
                }
            }

            DigResult result = Grid.DigSphere(center, radius, power, tool);
            if (!result.AnyChange)
            {
                return result;
            }

            RebuildRegion(result.DirtyMin, result.DirtyMax);
            int debrisMaterial = result.CrystalVoxels > 0 ? (int)RockMaterial.Crystal
                : result.HeartVoxels > 0 ? (int)RockMaterial.HeartGold
                : result.VeinVoxels > 0 ? (int)RockMaterial.GoldVein
                : hintMaterial != 0 ? hintMaterial : (int)RockMaterial.Soil;

            int pieces = Mathf.Clamp(result.RemovedVoxels / 2, 1, 6);
            SpawnDebris(center, pieces, 0.25f, 1.8f, radius * 0.6f, debrisMaterial, 0.65f, 1.15f);
            if (result.CollapsedVoxels > 0)
            {
                int collapsePieces = Mathf.Clamp(2 + (result.CollapsedVoxels / 3), 2, 10);
                SpawnDebris(result.CollapseCenter, collapsePieces, 0.9f, 2.4f, 1.4f, hintMaterial != 0 ? hintMaterial : (int)RockMaterial.Shale, 0.9f, 1.7f);
            }

            return result;
        }

        private void SpawnDebris(Vector3 origin, int count, float spread, float speed, float upBias, int material, float scaleMin, float scaleMax)
        {
            if (_debrisRoot == null || _debrisMeshes == null || _debrisMeshes.Length == 0)
            {
                return;
            }

            Material debrisMaterial = MaterialFor(material);
            for (int i = 0; i < count && _debris.Count > 0; i++)
            {
                // Falling ore crumbs are PURE VISUALS: no collider, no Rigidbody, Ignore Raycast layer: they fall,
                // bounce, fade and vanish on their own and can never be aimed at or dug. Objects come from the
                // pre-created pool and are only deactivated at the end of their life (no Instantiate/Destroy churn).
                Debris debris = null;
                for (int k = 0; k < _debris.Count; k++)
                {
                    int idx = (_debrisCursor + k) % _debris.Count;
                    if (!_debris[idx].Active)
                    {
                        debris = _debris[idx];
                        _debrisCursor = (idx + 1) % _debris.Count;
                        break;
                    }
                }

                if (debris == null)
                {
                    debris = _debris[_debrisCursor % _debris.Count];
                    _debrisCursor = (_debrisCursor + 1) % _debris.Count;
                }

                if (debris.Object == null)
                {
                    continue;
                }

                debris.Active = true;
                debris.Age = 0f;
                debris.Life = 2.2f + Random.value * 1.3f;
                float scale = Random.Range(scaleMin, scaleMax);
                debris.BaseScale = new Vector3(scale, scale * Random.Range(0.75f, 1.1f), scale);
                debris.Object.transform.localScale = debris.BaseScale;
                debris.Rotation = Random.rotationUniform;
                debris.Object.transform.rotation = debris.Rotation;
                Vector3 offset = Random.insideUnitSphere * spread;
                debris.Object.transform.position = origin + offset;
                debris.Object.SetActive(true);
                debris.Velocity = (new Vector3(offset.x, 0f, offset.z).normalized * Random.Range(0.4f, speed)) + (Vector3.up * Random.Range(0.6f, upBias + 1.4f));
                debris.AngularVelocity = Random.insideUnitSphere * 420f;
                if (debris.Renderer != null)
                {
                    debris.Renderer.sharedMaterial = debrisMaterial;
                }
            }
        }

        private Material MaterialFor(int material)
        {
            int index = Mathf.Clamp(material - 1, 0, _rockMaterials.Length - 1);
            return _rockMaterials.Length > 0 ? _rockMaterials[index] : null;
        }

        private const float DebrisGroundY = 0.08f;
        // Built-in Unity layer 2 "Ignore Raycast" (a constant: LayerMask.NameToLayer is not allowed in static initialisers).
        private const int IgnoreRaycastLayer = 2;

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _debris.Count; i++)
            {
                Debris debris = _debris[i];
                if (!debris.Active || debris.Object == null)
                {
                    continue;
                }

                debris.Age += dt;
                if (debris.Age >= debris.Life)
                {
                    debris.Active = false;
                    debris.Object.SetActive(false);
                    continue;
                }

                // Lightweight visual crumbs: gravity, a soft bounce on the meadow and a shrink-out fade.
                debris.Velocity += Vector3.up * (-9.81f * dt);
                Vector3 position = debris.Object.transform.position + (debris.Velocity * dt);
                if (position.y < DebrisGroundY + (debris.BaseScale.y * 0.25f))
                {
                    position.y = DebrisGroundY + (debris.BaseScale.y * 0.25f);
                    if (debris.Velocity.y < 0f)
                    {
                        debris.Velocity = new Vector3(debris.Velocity.x * 0.5f, -debris.Velocity.y * 0.22f, debris.Velocity.z * 0.5f);
                        debris.AngularVelocity *= 0.55f;
                    }

                    if (debris.Velocity.sqrMagnitude < 0.04f)
                    {
                        debris.Velocity = Vector3.zero;
                        debris.AngularVelocity = Vector3.zero;
                    }
                }

                debris.Object.transform.position = position;
                if (debris.AngularVelocity.sqrMagnitude > 0.001f)
                {
                    debris.Rotation = debris.Rotation * Quaternion.Euler(debris.AngularVelocity * dt);
                    debris.Object.transform.rotation = debris.Rotation;
                }

                float fadeStart = debris.Life - 0.75f;
                if (debris.Age > fadeStart)
                {
                    float fade = Mathf.Clamp01((debris.Life - debris.Age) / 0.75f);
                    debris.Object.transform.localScale = debris.BaseScale * fade;
                }
            }
        }
    }
}
