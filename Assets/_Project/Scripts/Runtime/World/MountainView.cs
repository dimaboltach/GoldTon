using System.Collections.Generic;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Scene view of the voxel mountain: builds one mesh/collider per non-empty 8x8x8 voxel section
    /// (organic Surface Nets rock, flat shaded, submeshes per material), rebuilds dirty sections after a dig,
    /// and spawns short-lived physics debris chunks (irregular low-poly rocks) that tumble down the slope.
    /// </summary>
    public sealed class MountainView : MonoBehaviour
    {
        private sealed class Section
        {
            public GameObject Object;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public MeshCollider Collider;
            public Mesh Mesh;
            public GameObject SnowObject;
            public MeshFilter SnowFilter;
            public MeshRenderer SnowRenderer;
            public Mesh SnowMesh;
            public int SnowTriangleCount;
            public bool Built;
        }

        private sealed class Debris
        {
            public GameObject Object;
            public Vector3 Velocity;
            public Vector3 AngularVelocity;
            public Quaternion Rotation;
            public float Age;
            public float Life;
            public Vector3 BaseScale;
        }


        [SerializeField] private int _seed = MountainGrid.DefaultSeed;
        // 9 rock materials for ids 1..9 (Soil, Sandstone, Clay, Shale, Granite, Basalt, GoldVein, Crystal, HeartGold)
        // plus index 9 = turf skin for upward faces of the topmost soft layer (submesh RockCatalog.Count - 1).
        [SerializeField] private Material[] _rockMaterials = new Material[RockCatalog.Count];
        [SerializeField] private Material _snowMaterial;

        private readonly Section[] _sections = new Section[MountainGrid.SectionsX * MountainGrid.SectionsY * MountainGrid.SectionsZ];
        private readonly List<Debris> _debris = new List<Debris>();
        private Mesh[] _debrisMeshes;
        private Transform _sectionsRoot;
        private Transform _debrisRoot;
        private int _debrisCursor;
        private const int MaxDebris = 42;

        public MountainGrid Grid { get; private set; }

        public bool IsInitialized { get; private set; }

        public int NonEmptySectionCount { get; private set; }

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

        public int GetSectionSnowTriangleCount(int sx, int sy, int sz)
        {
            if (sx < 0 || sx >= MountainGrid.SectionsX || sy < 0 || sy >= MountainGrid.SectionsY || sz < 0 || sz >= MountainGrid.SectionsZ)
            {
                return 0;
            }

            Section section = _sections[SectionIndex(sx, sy, sz)];
            return section != null && section.SnowObject != null && section.SnowObject.activeSelf && section.SnowMesh != null
                ? section.SnowMesh.triangles.Length / 3
                : 0;
        }

        /// <summary>Mesh of a section (null when the section is empty / inactive). Used by tests and tools.</summary>
        public Mesh GetSectionMesh(int sx, int sy, int sz)
        {
            if (sx < 0 || sx >= MountainGrid.SectionsX || sy < 0 || sy >= MountainGrid.SectionsY || sz < 0 || sz >= MountainGrid.SectionsZ)
            {
                return null;
            }

            Section section = _sections[SectionIndex(sx, sy, sz)];
            return section != null && section.Object != null && section.Object.activeSelf ? section.Mesh : null;
        }

        public void Configure(Material[] rockMaterials, int seed = MountainGrid.DefaultSeed)
        {
            _seed = seed;
            if (rockMaterials != null && rockMaterials.Length > 0)
            {
                _rockMaterials = rockMaterials;
            }
        }

        /// <summary>Generates the voxel grid (if needed) and builds all section meshes. Called from GameSession.Awake.</summary>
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

        /// <summary>Replaces the grid (after loading a save snapshot) and rebuilds every section.</summary>
        public void RebuildWithGrid(MountainGrid grid)
        {
            Grid = grid ?? new MountainGrid(_seed);
            if (_sectionsRoot == null)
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
        }

        private static int SectionIndex(int sx, int sy, int sz)
        {
            return sx + (MountainGrid.SectionsX * (sz + (MountainGrid.SectionsZ * sy)));
        }

        private void BuildAllSections()
        {
            NonEmptySectionCount = 0;
            TotalSnowTriangles = 0;
            for (int i = 0; i < _sections.Length; i++)
            {
                if (_sections[i] != null)
                {
                    _sections[i].SnowTriangleCount = 0;
                }
            }

            for (int sy = 0; sy < MountainGrid.SectionsY; sy++)
            {
                for (int sz = 0; sz < MountainGrid.SectionsZ; sz++)
                {
                    for (int sx = 0; sx < MountainGrid.SectionsX; sx++)
                    {
                        RebuildSection(sx, sy, sz);
                    }
                }
            }
        }

        private void RebuildSection(int sx, int sy, int sz)
        {
            SectionRebuildCount++;
            int index = SectionIndex(sx, sy, sz);
            Section section = _sections[index];
            SectionMeshData data = SurfaceNetsMesher.Build(Grid, sx, sy, sz);
            if (data.IsEmpty)
            {
                if (section != null)
                {
                    TotalSnowTriangles -= section.SnowTriangleCount;
                    section.SnowTriangleCount = 0;
                    if (section.SnowObject != null)
                    {
                        section.SnowObject.SetActive(false);
                    }

                    if (section.Object != null)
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
                section = new Section
                {
                    Object = go,
                    Filter = go.AddComponent<MeshFilter>(),
                    Renderer = go.AddComponent<MeshRenderer>(),
                    Collider = go.AddComponent<MeshCollider>(),
                    Mesh = new Mesh { name = "MountainSection_" + sx + "_" + sy + "_" + sz }
                };
                section.Mesh.MarkDynamic();
                section.Filter.sharedMesh = section.Mesh;
                section.Renderer.sharedMaterials = _rockMaterials;
                section.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                section.Renderer.receiveShadows = true;
                _sections[index] = section;
                NonEmptySectionCount++;
            }

            if (!section.Object.activeSelf)
            {
                section.Object.SetActive(true);
            }

            Mesh mesh = section.Mesh;
            mesh.Clear();
            mesh.SetVertices(data.Vertices);
            mesh.SetUVs(0, data.Uvs);
            int submeshCount = data.Submeshes.Length;
            mesh.subMeshCount = submeshCount;
            for (int i = 0; i < submeshCount && i < _rockMaterials.Length; i++)
            {
                mesh.SetTriangles(data.Submeshes[i], i, false);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            section.Renderer.sharedMaterials = _rockMaterials;
            section.Collider.sharedMesh = null;
            section.Collider.sharedMesh = mesh;

            // Outer-surface snow overlay: only faces open to the sky (cave interior walls never have snow).
            int newSnowTriangles = data.SnowTriangles.Count / 3;
            TotalSnowTriangles += newSnowTriangles - section.SnowTriangleCount;
            section.SnowTriangleCount = newSnowTriangles;
            if (data.HasSnow && _snowMaterial != null)
            {
                if (section.SnowObject == null)
                {
                    var snowGo = new GameObject("Snow");
                    snowGo.transform.SetParent(section.Object.transform, false);
                    snowGo.transform.localPosition = Vector3.zero;
                    snowGo.transform.localRotation = Quaternion.identity;
                    snowGo.layer = 0;
                    section.SnowObject = snowGo;
                    section.SnowFilter = snowGo.AddComponent<MeshFilter>();
                    section.SnowRenderer = snowGo.AddComponent<MeshRenderer>();
                    section.SnowMesh = new Mesh { name = "MountainSnow_" + sx + "_" + sy + "_" + sz };
                    section.SnowMesh.MarkDynamic();
                    section.SnowFilter.sharedMesh = section.SnowMesh;
                    var snowShadows = UnityEngine.Rendering.ShadowCastingMode.Off;
                    section.SnowRenderer.shadowCastingMode = snowShadows;
                    section.SnowRenderer.receiveShadows = true;
                }

                if (!section.SnowObject.activeSelf)
                {
                    section.SnowObject.SetActive(true);
                }

                Mesh snowMesh = section.SnowMesh;
                snowMesh.Clear();
                snowMesh.SetVertices(data.SnowVertices);
                snowMesh.SetTriangles(data.SnowTriangles, 0);
                snowMesh.RecalculateNormals();
                snowMesh.RecalculateBounds();
                section.SnowRenderer.sharedMaterial = _snowMaterial;
            }
            else if (section.SnowObject != null && section.SnowObject.activeSelf)
            {
                section.SnowObject.SetActive(false);
            }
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
            for (int sy = sy0; sy <= sy1; sy++)
            {
                for (int sz = sz0; sz <= sz1; sz++)
                {
                    for (int sx = sx0; sx <= sx1; sx++)
                    {
                        RebuildSection(sx, sy, sz);
                    }
                }
            }
        }

        /// <summary>
        /// Digs a sphere out of the mountain (hardness scaled by power), rebuilds touched sections and
        /// returns the outcome (gold, counters, collapse, cave openings, dirty bounds).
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

            Color tint = DebrisColor(material);
            for (int i = 0; i < count; i++)
            {
                Debris debris;
                if (_debris.Count < MaxDebris)
                {
                    // Falling ore crumbs are PURE VISUALS (feedback 17.12.2026: «частицы, которые падают с руды, мы
                    // почему-то можем копать»). No collider, no Rigidbody, Ignore Raycast layer: they fall, bounce,
                    // fade and vanish on their own and can never be aimed at or dug.
                    var go = new GameObject("DebrisRock");
                    go.transform.SetParent(_debrisRoot, false);
                    go.layer = IgnoreRaycastLayer;
                    MeshFilter filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = _debrisMeshes[_debrisCursor % _debrisMeshes.Length];
                    MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = MaterialFor(material);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    debris = new Debris { Object = go };
                    _debris.Add(debris);
                    _debrisCursor++;
                }
                else
                {
                    debris = _debris[0];
                    _debris.RemoveAt(0);
                    _debris.Add(debris);
                    if (debris.Object == null)
                    {
                        _debris.Remove(debris);
                        continue;
                    }
                }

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

                MeshRenderer meshRenderer = debris.Object.GetComponent<MeshRenderer>();
                if (meshRenderer != null)
                {
                    // Slight per-rock tint via material color block is avoided; debris shares the rock material.
                    meshRenderer.sharedMaterial = MaterialFor(material);
                }
            }
        }

        private Material MaterialFor(int material)
        {
            int index = Mathf.Clamp(material - 1, 0, _rockMaterials.Length - 1);
            return _rockMaterials.Length > 0 ? _rockMaterials[index] : null;
        }

        private static Color DebrisColor(int material)
        {
            return Color.white;
        }

        private const float DebrisGroundY = 0.08f;
        // Built-in Unity layer 2 "Ignore Raycast" (a constant: LayerMask.NameToLayer is not allowed in static initialisers).
        private const int IgnoreRaycastLayer = 2;

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _debris.Count - 1; i >= 0; i--)
            {
                Debris debris = _debris[i];
                if (debris.Object == null)
                {
                    _debris.RemoveAt(i);
                    continue;
                }

                debris.Age += dt;
                if (debris.Age >= debris.Life)
                {
                    Destroy(debris.Object);
                    _debris.RemoveAt(i);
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
