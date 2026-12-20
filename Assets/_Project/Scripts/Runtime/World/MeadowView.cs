using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoldTon.World
{
    /// <summary>
    /// The lush meadow inside the playable area (feedback 17.12.2026: «текстура травы одним цветом залита — хочется
    /// разнообразнее цвета + больше просто травки»). Procedurally built once at startup into two combined flat-shaded
    /// low-poly meshes, no colliders:
    ///  - "MeadowGround": a mosaic of softly faceted grass colour patches (sunlit light green, lush dark green, dry
    ///    yellow-green) laid over the flat playable ground, skipping the camp dirt, yard, road and the mountain foot;
    ///  - "MeadowGrass": ~5000 grass tufts (3-5 double-sided blades each, colours matched to the local patch) plus
    ///    clusters of small wildflowers (yellow / white / purple / red) — dense cover across the whole meadow.
    /// Both meshes are hidden while a village film (intro or finale) plays so the film set stays clean.
    /// </summary>
    public sealed class MeadowView : MonoBehaviour
    {
        public const int MatBase = 0;
        public const int MatLight = 1;
        public const int MatDark = 2;
        public const int MatDry = 3;
        public const int MatYellow = 4;
        public const int MatPurple = 5;
        public const int MatRed = 6;
        public const int MatWhite = 7;
        public const int MaterialCount = 8;

        // v2.28: the playable meadow grew with the mountain: x ±48.2, z -38.2..76.2 (96.4 x 114.4 m).
        private const float XMin = -48.2f;
        private const float ZMin = -38.2f;
        private const float Width = 96.4f;
        private const float Depth = 114.4f;
        private const int CellsX = 36;
        private const int CellsZ = 43;
        private const float GroundY = 0.014f;

        [SerializeField] private Material[] _materials = new Material[MaterialCount];

        private MeshRenderer _groundRenderer;
        private MeshRenderer _grassRenderer;
        private GameSession _session;
        private MountainGrid _grid;
        private BackdropView _water;
        private bool _hidden;
        private bool _built;

        public int GrassTuftCount { get; private set; }

        public int FlowerCount { get; private set; }

        public void Configure(Material[] materials)
        {
            _materials = materials;
        }

        private void Awake()
        {
            _session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
        }

        private void Start()
        {
            // Built in Start so the session's random mountain grid already exists: the meadow covers the whole
            // playable rectangle and skips only the actual rock footprint (the voxel grid caps everything else).
            if (_session == null)
            {
                _session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            }

            _grid = _session != null ? _session.MtGrid : null;
            _water = UnityEngine.Object.FindAnyObjectByType<BackdropView>();
            EnsureBuilt();
        }

        private void LateUpdate()
        {
            if (!_built || _session == null)
            {
                return;
            }

            bool hide = _session.IsFilmPlaying;
            if (hide == _hidden)
            {
                return;
            }

            _hidden = hide;
            if (_groundRenderer != null) _groundRenderer.enabled = !hide;
            if (_grassRenderer != null) _grassRenderer.enabled = !hide;
        }

        // ------------------------------------------------------------------ Noise

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = ((uint)x * 374761393u) + ((uint)y * 668265263u) + 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }

        private static float ValueNoise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float xf = x - xi;
            float yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);
            float a = Hash(xi, yi);
            float b = Hash(xi + 1, yi);
            float c = Hash(xi, yi + 1);
            float d = Hash(xi + 1, yi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        // ------------------------------------------------------------------ Zones

        /// <summary>Dirt boxes (camp, yard pads, yard road, pavilion/tent pads) and the real rock footprint stay clear.</summary>
        private bool IsExcluded(float x, float z)
        {
            // v2.30: no meadow grass or wildflowers on the water surface (explicit water + bank margin check).
            if (_water != null && _water.IsWaterAt(x, z, 0.9f)) return true;
            if (x > -25.8f && x < 1.3f && z > -32.6f && z < -18.7f) return true;        // camp dirt
            if (x > -11.25f && x < 10.65f && z > -33.15f && z < -24.15f) return true;   // yard pad + turnaround pad
            if (x > -12.8f && x < 12.8f && z <= -24.15f) return true;                   // asphalt loop road & yard road
            if (x > -29.0f && x < -21.0f && z > -25.4f && z < -18.6f) return true;      // style pavilion pad
            if (x > -33.2f && x < -26.8f && z > -29.8f && z < -23.4f) return true;      // camp tent
            return IsRock(x, z);
        }

        private bool IsRock(float x, float z)
        {
            return _grid != null && _grid.GetSurfaceY(x, z) > 0.75f;
        }

        private static int PatchMaterial(float x, float z)
        {
            float f1 = ValueNoise((x * 0.075f) + 11.3f, (z * 0.075f) + 4.7f);
            float f2 = ValueNoise((x * 0.17f) + 3.1f, (z * 0.17f) + 19.4f);
            float f3 = ValueNoise((x * 0.036f) + 27.2f, (z * 0.036f) + 8.8f);
            if (f3 > 0.64f) return MatLight;
            if (f3 < 0.36f) return MatDark;
            if (f2 > 0.69f && f1 > 0.40f) return MatDry;
            return MatBase;
        }

        // ------------------------------------------------------------------ Build

        private void EnsureBuilt()
        {
            if (_built || _materials == null || _materials.Length < MaterialCount || _materials[0] == null)
            {
                return;
            }

            _built = true;
            var ground = new MeshBuilder();
            var grass = new MeshBuilder();
            BuildGroundPatches(ground);
            BuildGrassAndFlowers(grass);
            if (ground.HasGeometry)
            {
                _groundRenderer = ground.Build("MeadowGround", transform, _materials, true, false);
            }

            if (grass.HasGeometry)
            {
                _grassRenderer = grass.Build("MeadowGrass", transform, _materials, false, true);
            }
        }

        private void BuildGroundPatches(MeshBuilder mb)
        {
            float cellW = Width / CellsX;
            float cellD = Depth / CellsZ;
            var heights = new float[CellsX + 1, CellsZ + 1];
            for (int i = 0; i <= CellsX; i++)
            {
                for (int j = 0; j <= CellsZ; j++)
                {
                    heights[i, j] = GroundY + (0.004f * ValueNoise((i * 0.83f) + 2.1f, (j * 0.83f) + 6.4f));
                }
            }

            for (int i = 1; i < CellsX - 1; i++)
            {
                float x0 = XMin + (i * cellW);
                float x1 = x0 + cellW;
                for (int j = 1; j < CellsZ - 1; j++)
                {
                    float z0 = ZMin + (j * cellD);
                    float z1 = z0 + cellD;
                    // Skip cells touching an excluded zone (every corner must be inside the playable meadow).
                    if (IsExcluded(x0, z0) || IsExcluded(x1, z0) || IsExcluded(x0, z1) || IsExcluded(x1, z1))
                    {
                        continue;
                    }

                    var p00 = new Vector3(x0, heights[i, j], z0);
                    var p10 = new Vector3(x1, heights[i + 1, j], z0);
                    var p01 = new Vector3(x0, heights[i, j + 1], z1);
                    var p11 = new Vector3(x1, heights[i + 1, j + 1], z1);
                    AddPatchTri(mb, p00, p01, p11);
                    AddPatchTri(mb, p00, p11, p10);
                }
            }
        }

        private static void AddPatchTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 centroid = (a + b + c) / 3f;
            int mat = PatchMaterial(centroid.x, centroid.z);
            mb.Tri(mat, a, b, c, Vector3.up);
        }

        private void BuildGrassAndFlowers(MeshBuilder mb)
        {
            var rng = new System.Random(24680);

            // Grass tufts: ~5200 clumps of 3-5 double-sided blades, colours matched to the local colour patch.
            const int targetTufts = 7200;
            int placed = 0;
            int attempts = 0;
            while (placed < targetTufts && attempts < targetTufts * 14)
            {
                attempts++;
                float x = XMin + 0.6f + ((float)rng.NextDouble() * (Width - 1.2f));
                float z = ZMin + 0.6f + ((float)rng.NextDouble() * (Depth - 1.2f));
                if (IsExcluded(x, z))
                {
                    continue;
                }

                // Clustered distribution: thick natural patches with slightly sparser lanes.
                float density = ValueNoise((x * 0.055f) + 31.4f, (z * 0.055f) + 7.2f);
                if (rng.NextDouble() > 0.50 + (0.50 * density))
                {
                    continue;
                }

                int patch = PatchMaterial(x, z);
                float tuftHeight = 0.20f + ((float)rng.NextDouble() * 0.24f);
                if (density > 0.68f) tuftHeight *= 1.18f;
                int blades = 3 + rng.Next(3);
                for (int b = 0; b < blades; b++)
                {
                    float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float h = tuftHeight * (0.68f + ((float)rng.NextDouble() * 0.52f));
                    float w = 0.055f + ((float)rng.NextDouble() * 0.045f);
                    float lean = 0.03f + ((float)rng.NextDouble() * 0.14f);
                    float ox = ((float)rng.NextDouble() - 0.5f) * 0.22f;
                    float oz = ((float)rng.NextDouble() - 0.5f) * 0.22f;
                    var basePos = new Vector3(x + ox, GroundY + 0.005f, z + oz);
                    int mat = PickBladeMaterial(patch, rng);
                    AddBlade(mb, mat, basePos, yaw, w, h, lean);
                }

                placed++;
            }

            GrassTuftCount = placed;

            // Wildflowers: clusters of one colour, small stem + four-petal star.
            const int targetFlowers = 940;
            int flowers = 0;
            attempts = 320;
            while (flowers < targetFlowers && attempts < targetFlowers * 20)
            {
                attempts++;
                float x = XMin + 0.8f + ((float)rng.NextDouble() * (Width - 1.6f));
                float z = ZMin + 0.8f + ((float)rng.NextDouble() * (Depth - 1.6f));
                if (IsExcluded(x, z))
                {
                    continue;
                }

                float cluster = ValueNoise((x * 0.07f) + 61.2f, (z * 0.07f) + 13.7f);
                if (cluster < 0.52f)
                {
                    continue;
                }

                float kindNoise = ValueNoise((x * 0.045f) + 5.3f, (z * 0.045f) + 44.2f);
                int petalMat = kindNoise < 0.40f ? MatYellow : (kindNoise < 0.68f ? MatWhite : (kindNoise < 0.87f ? MatPurple : MatRed));
                float stemH = 0.22f + ((float)rng.NextDouble() * 0.18f);
                float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                AddFlower(mb, new Vector3(x, GroundY + 0.006f, z), yaw, stemH, petalMat, 0.07f + ((float)rng.NextDouble() * 0.035f));
                flowers++;
            }

            FlowerCount = flowers;
        }

        private static int PickBladeMaterial(int patch, System.Random rng)
        {
            double roll = rng.NextDouble();
            if (patch == MatDry)
            {
                return roll < 0.62 ? MatDry : (roll < 0.86 ? MatBase : MatLight);
            }

            if (patch == MatLight)
            {
                return roll < 0.55 ? MatLight : (roll < 0.82 ? MatBase : (roll < 0.93 ? MatDark : MatDry));
            }

            if (patch == MatDark)
            {
                return roll < 0.56 ? MatDark : (roll < 0.84 ? MatBase : (roll < 0.94 ? MatLight : MatDry));
            }

            return roll < 0.52 ? MatBase : (roll < 0.76 ? MatLight : (roll < 0.92 ? MatDark : MatDry));
        }

        private static void AddBlade(MeshBuilder mb, int mat, Vector3 basePos, float yaw, float width, float height, float lean)
        {
            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            // The blade plane contains "side" and the vertical axis; its front face looks along "facing".
            Vector3 facing = new Vector3(-side.z, 0f, side.x);
            Vector3 b0 = basePos - (side * (width * 0.5f));
            Vector3 b1 = basePos + (side * (width * 0.5f));
            Vector3 tip = basePos + (Vector3.up * height) + (facing * lean);
            mb.Tri(mat, b0, b1, tip, facing);
            mb.Tri(mat, b0, tip, b1, -facing);
        }

        private static void AddFlower(MeshBuilder mb, Vector3 basePos, float yaw, float stemHeight, int petalMat, float petalLen)
        {
            // Stem: thin double-sided triangle.
            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 facing = new Vector3(-side.z, 0f, side.x);
            Vector3 stemB0 = basePos - (side * 0.018f);
            Vector3 stemB1 = basePos + (side * 0.018f);
            Vector3 top = basePos + (Vector3.up * stemHeight);
            mb.Tri(MatDark, stemB0, stemB1, top, facing);
            mb.Tri(MatDark, stemB0, top, stemB1, -facing);

            // Four petals as small diamonds around the top (two triangles each, facing up).
            Vector3 center = top + (Vector3.up * 0.012f);
            for (int p = 0; p < 4; p++)
            {
                float ang = yaw + (p * Mathf.PI * 0.5f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                Vector3 tip = center + (dir * petalLen) + (Vector3.up * 0.012f);
                Vector3 left = center + (dir * petalLen * 0.5f) + (perp * petalLen * 0.36f);
                Vector3 right = center + (dir * petalLen * 0.5f) - (perp * petalLen * 0.36f);
                mb.Tri(petalMat, center, left, tip, Vector3.up);
                mb.Tri(petalMat, center, tip, right, Vector3.up);
            }
        }

        // ------------------------------------------------------------------ Mesh builder

        private sealed class MeshBuilder
        {
            private readonly List<Vector3>[] _verts = new List<Vector3>[MaterialCount];
            private readonly List<int>[] _tris = new List<int>[MaterialCount];

            public MeshBuilder()
            {
                for (int i = 0; i < MaterialCount; i++)
                {
                    _verts[i] = new List<Vector3>();
                    _tris[i] = new List<int>();
                }
            }

            public bool HasGeometry
            {
                get
                {
                    for (int i = 0; i < MaterialCount; i++)
                    {
                        if (_verts[i].Count > 0) return true;
                    }

                    return false;
                }
            }

            public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 normalHint)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, normalHint) < 0f)
                {
                    Vector3 tmp = b;
                    b = c;
                    c = tmp;
                }

                List<Vector3> v = _verts[sub];
                int start = v.Count;
                v.Add(a);
                v.Add(b);
                v.Add(c);
                List<int> t = _tris[sub];
                t.Add(start);
                t.Add(start + 1);
                t.Add(start + 2);
            }

            public MeshRenderer Build(string name, Transform parent, Material[] mats, bool receiveShadows, bool castShadows)
            {
                var used = new List<int>();
                for (int m = 0; m < MaterialCount; m++)
                {
                    if (_verts[m].Count > 0) used.Add(m);
                }

                var vertices = new List<Vector3>();
                var indices = new List<int[]>();
                var usedMats = new Material[used.Count];
                for (int k = 0; k < used.Count; k++)
                {
                    int m = used[k];
                    int offset = vertices.Count;
                    vertices.AddRange(_verts[m]);
                    List<int> local = _tris[m];
                    int[] arr = new int[local.Count];
                    for (int i = 0; i < local.Count; i++) arr[i] = local[i] + offset;
                    indices.Add(arr);
                    usedMats[k] = mats[m];
                }

                var mesh = new Mesh { name = name };
                if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.subMeshCount = indices.Count;
                for (int k = 0; k < indices.Count; k++) mesh.SetTriangles(indices[k], k);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = usedMats;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = receiveShadows;
                return renderer;
            }
        }
    }
}
