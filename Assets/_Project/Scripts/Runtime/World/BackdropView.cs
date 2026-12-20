using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoldTon.World
{
    /// <summary>
    /// Far scenery that makes the valley feel alive (feedback 17.12.2026: «вдалеке пусто, как маленький рабочий участок»):
    /// a procedural low-poly ring of rolling hills covered in detailed conifer / broadleaf / autumn forest, a ring of
    /// snow-capped mountain massifs on the horizon, a waterfall cliff east of the camp with a river and a lake, and
    /// slowly drifting clouds. Everything is generated once at startup into a few combined flat-shaded meshes
    /// (submeshes = materials); it sits outside the invisible play-area walls and has no colliders.
    /// </summary>
    public sealed class BackdropView : MonoBehaviour
    {
        // Material indices (must match Act01SceneBuilder.BackdropMaterials order).
        public const int MatGrass = 0;
        public const int MatGrassDark = 1;
        public const int MatRock = 2;
        public const int MatRockDark = 3;
        public const int MatSnow = 4;
        public const int MatTrunk = 5;
        public const int MatFoliageDark = 6;
        public const int MatFoliageLight = 7;
        public const int MatFoliageFall = 8;
        public const int MatWater = 9;
        public const int MatWaterfall = 10;
        public const int MatFoam = 11;
        public const int MatCloud = 12;
        public const int MatShore = 13;
        public const int MatAsphalt = 14;
        public const int MatRoadPaint = 15;
        public const int MatFlowerYellow = 16;
        public const int MatFlowerWhite = 17;
        public const int MatFlowerPurple = 18;
        public const int MatFlowerRed = 19;
        public const int MaterialCount = 20;

        private const int MistPuffs = 10;
        private const int MistTrisPerPuff = 32;

        [SerializeField] private Material[] _materials = new Material[MaterialCount];

        // Play area rectangle (the invisible walls); everything outside it is backdrop. v2.28: expanded around the
        // enlarged mountain (mountain grid spans x ±40, z -18..62; playable meadow x ±48, z -38..76).
        private const float PlayMinX = -49f, PlayMaxX = 49f, PlayMinZ = -39f, PlayMaxZ = 77f;
        // v2.30: the lake/river/pool basin is carved 3 m below meadow level and the water surface lies 1 m below the
        // meadow (WaterLevel = -1). Outside the play walls the land starts right at meadow level and rolls up into
        // hills, so the water always sits BELOW its banks and below the playable grass.
        private const float WaterLevel = -1.0f;
        private const float ValleyFloor = -3.0f;

        // Terrain grid extents.
        private const float TerrainMinX = -330f, TerrainMaxX = 330f, TerrainMinZ = -335f, TerrainMaxZ = 345f;
        private const int TerrainCellsX = 106;
        private const int TerrainCellsZ = 108;

        // Waterfall cliff (east of the camp) and the river / lake flowing south from it.
        private static readonly Vector2 CliffCenter = new Vector2(86f, 8f);
        private const float CliffRadius = 28f;
        private const float CliffHeight = 38f;
        private const float CliffBaseY = -1.5f;
        private const float PoolRadius = 6.6f;
        private static readonly Vector2 LakeCenter = new Vector2(42f, -68f);
        private const float LakeRadiusX = 23f;
        private const float LakeRadiusZ = 15f;

        // Closed asphalt loop road around the grassy hillock behind the yard (the truck drives around the hill on it
        // instead of the hill standing on a paved slab; feedback 17.12.2026). Matches YardView.LeavePath/ReturnPath.
        private static readonly Vector2[] YardLoopControl =
        {
            new Vector2(0.8f, -29.6f), new Vector2(-0.2f, -33.4f), new Vector2(-4.0f, -37.7f), new Vector2(-7.0f, -42.2f),
            new Vector2(-7.7f, -47.2f), new Vector2(-6.5f, -51.6f), new Vector2(-3.4f, -54.4f), new Vector2(0.6f, -54.9f),
            new Vector2(4.6f, -54.3f), new Vector2(7.3f, -51.4f), new Vector2(7.9f, -46.5f), new Vector2(7.7f, -41.0f),
            new Vector2(7.6f, -35.8f), new Vector2(7.1f, -31.9f), new Vector2(5.5f, -29.2f), new Vector2(3.0f, -28.2f)
        };

        /// <summary>
        /// Distance from a world XZ point to the centreline of the asphalt yard loop road (used by layout tests to keep
        /// the findings stand, style pavilion and camp tent well away from the road, v2.28).
        /// </summary>
        public static float DistanceToYardLoop(float x, float z)
        {
            Vector2[] loop = SampleLoop(YardLoopControl, 6);
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int i = 0; i < loop.Length; i++)
            {
                float d = Vector2.Distance(p, loop[i]);
                if (d < best)
                {
                    best = d;
                }
            }

            return best;
        }

        /// <summary>Half-width of the asphalt yard loop road in metres (matches BuildYardLoop).</summary>
        public const float YardLoopHalfWidth = 3.05f;

        /// <summary>v2.30: world Y of the lake / river / pool water surface (1 m below the playable meadow).</summary>
        public static float WaterLevelY => WaterLevel;

        /// <summary>World Y of the carved valley floor under the water.</summary>
        public static float ValleyFloorY => ValleyFloor;

        /// <summary>Total width of the river ribbon in metres (v2.30).</summary>
        public const float RiverWaterWidth = 22f;

        public Vector2 LakeCenterXZ => LakeCenter;
        public float LakeRadiusXValue => LakeRadiusX;
        public float LakeRadiusZValue => LakeRadiusZ;
        public float PoolRadiusValue => PoolRadius + 3.7f;
        public Vector2 PoolCenterXZ => _poolCenter.sqrMagnitude > 0.0001f ? _poolCenter : ComputePoolCenter();

        /// <summary>v2.30: solid water-volume colliders (lake, pool and each river segment) covering the water
        /// surface, so the player can never walk through or onto the water.</summary>
        public Collider LakeWaterCollider { get; private set; }
        public Collider PoolWaterCollider { get; private set; }
        public Collider[] RiverWaterColliders { get; private set; } = new Collider[0];

        /// <summary>True once the dynamic water surface mesh exists and has been animated.</summary>
        public bool WaterAnimated => _waterMesh != null && _waterTime > 0f;
        public float WaterTime => _waterTime;
        public int WaterRippleCount => RippleCount;

        /// <summary>v2.30: whether an XZ point lies on the lake, river or waterfall pool surface (with an optional
        /// extra margin in metres). Used to keep grass, flowers, bushes and trees out of the water.</summary>
        public bool IsWaterAt(float x, float z, float margin = 0f)
        {
            float extra = Mathf.Max(0f, margin);
            float lakeRx = (LakeRadiusX * 1.26f) + extra;
            float lakeRz = (LakeRadiusZ * 1.26f) + extra;
            float lx = (x - LakeCenter.x) / lakeRx;
            float lz = (z - LakeCenter.y) / lakeRz;
            if ((lx * lx) + (lz * lz) <= 1f)
            {
                return true;
            }

            var p = new Vector2(x, z);
            Vector2[] river = _riverSamples != null && _riverSamples.Length > 1 ? _riverSamples : BuildRiverSamples();
            if (DistanceToPolyline(river, p) <= (RiverWaterWidth * 0.5f) + extra)
            {
                return true;
            }

            Vector2 pool = _poolCenter.sqrMagnitude > 0.0001f ? _poolCenter : ComputePoolCenter();
            return Vector2.Distance(p, pool) <= PoolRadius + 3.7f + extra;
        }

        private struct Massif
        {
            public float X, Z, H, R, Snow;
            public int Seed;
        }

        // Background mountain massifs: ring of peaks around the valley (north is tallest, south stays lower for the sun).
        private static readonly Massif[] Massifs =
        {
            new Massif { X = -128f, Z = 168f, H = 78f, R = 96f, Seed = 11, Snow = 0.56f },
            new Massif { X = -30f, Z = 182f, H = 96f, R = 112f, Seed = 23, Snow = 0.54f },
            new Massif { X = 76f, Z = 174f, H = 80f, R = 98f, Seed = 37, Snow = 0.57f },
            new Massif { X = 160f, Z = 132f, H = 66f, R = 88f, Seed = 41, Snow = 0.60f },
            new Massif { X = 201f, Z = 38f, H = 58f, R = 82f, Seed = 53, Snow = 0.62f },
            new Massif { X = 172f, Z = -92f, H = 52f, R = 84f, Seed = 67, Snow = 0.64f },
            new Massif { X = 104f, Z = -168f, H = 60f, R = 90f, Seed = 71, Snow = 0.62f },
            new Massif { X = 16f, Z = -196f, H = 46f, R = 92f, Seed = 83, Snow = 0.68f },
            new Massif { X = -74f, Z = -188f, H = 54f, R = 90f, Seed = 97, Snow = 0.65f },
            new Massif { X = -158f, Z = -122f, H = 58f, R = 86f, Seed = 101, Snow = 0.63f },
            new Massif { X = -198f, Z = -18f, H = 66f, R = 88f, Seed = 113, Snow = 0.60f },
            new Massif { X = -166f, Z = 88f, H = 72f, R = 92f, Seed = 127, Snow = 0.58f }
        };

        private static readonly Vector3[] Octa =
        {
            new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f), new Vector3(0f, 1f, 0f),
            new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -1f)
        };

        private static readonly int[] OctaFaces =
        {
            0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0,
            0, 3, 4, 4, 3, 1, 1, 3, 5, 5, 3, 0
        };

        // Icosahedron leaf/cloud puffs: rounder low-poly blobs instead of diamond-like octahedra.
        private static readonly Vector3[] Ico =
        {
            new Vector3(-1f, 1.618f, 0f), new Vector3(1f, 1.618f, 0f), new Vector3(-1f, -1.618f, 0f), new Vector3(1f, -1.618f, 0f),
            new Vector3(0f, -1f, 1.618f), new Vector3(0f, 1f, 1.618f), new Vector3(0f, -1f, -1.618f), new Vector3(0f, 1f, -1.618f),
            new Vector3(1.618f, 0f, -1f), new Vector3(1.618f, 0f, 1f), new Vector3(-1.618f, 0f, -1f), new Vector3(-1.618f, 0f, 1f)
        };

        private static readonly int[] IcoFaces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        private Vector2 _fallDir;
        private float _fallTheta;
        private Vector2 _poolCenter;
        private Vector2[] _riverSamples = new Vector2[0];
        private float[] _roadHeights;
        private MeshRenderer _cloudRenderer;
        private MaterialPropertyBlock _cloudMpb;
        private Mesh _mistMesh;
        private Vector3[] _mistVerts;
        private float[] _mistOffsetsX;
        private float[] _mistOffsetsZ;
        private float[] _mistPhases;
        private float[] _mistLifetimes;
        private float[] _mistRadii;
        private float[] _mistRise;
        private float[] _mistSeeds;
        private float _mistTime;

        // Waterfall ribbon samples (for the flow animation).
        private const int FallSamples = 49;
        private readonly Vector3[] _fallCenters = new Vector3[FallSamples];
        private readonly Vector3[] _fallOutward = new Vector3[FallSamples];
        private readonly Vector3[] _fallRights = new Vector3[FallSamples];
        private readonly float[] _fallHalfWidths = new float[FallSamples];

        private const int FlowBands = 6;
        private const int FlowSegments = 4;
        private Vector3[] _flowVerts;
        private Mesh _flowMesh;
        private Transform _cloudsRoot;
        private float _flowTime;
        private bool _built;

        // v2.30 dynamic water surface + foam ripples + colliders.
        private const int RippleCount = 24;
        private Mesh _waterMesh;
        private Vector3[] _waterBaseVerts;
        private Vector3[] _waterWorkVerts;
        private Mesh _rippleMesh;
        private Vector3[] _rippleWorkVerts;
        private float[] _ripplePhase;
        private float[] _rippleLane;
        private float[] _rippleSize;
        private int[] _rippleKind;
        private Vector2[] _rippleAnchor;
        private float _waterTime;

        public void Configure(Material[] materials)
        {
            _materials = materials;
        }

        private void Awake()
        {
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_built || _materials == null || _materials.Length < MaterialCount || _materials[MatGrass] == null)
            {
                return;
            }

            _built = true;
            // The direction from the cliff toward the camp: the waterfall face and the pool look at the player.
            _fallDir = new Vector2(-0.965f, -0.26f).normalized;
            _fallTheta = Mathf.Atan2(_fallDir.y, _fallDir.x);
            float footRadius = CliffRadius * (1f + CliffRadiusNoise(_fallTheta));
            _poolCenter = CliffCenter + (_fallDir * (footRadius + 0.9f));
            _riverSamples = BuildRiverSamples();
            BuildRoadHeights();

            BuildAll();
        }

        private Vector2 ComputePoolCenter()
        {
            Vector2 fallDir = new Vector2(-0.965f, -0.26f).normalized;
            float theta = Mathf.Atan2(fallDir.y, fallDir.x);
            float footRadius = CliffRadius * (1f + CliffRadiusNoise(theta));
            return CliffCenter + (fallDir * (footRadius + 0.9f));
        }

        // ------------------------------------------------------------------ Noise helpers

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

        private static float Smooth01(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        // ------------------------------------------------------------------ Terrain height model

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            return Vector2.Distance(p, a + (ab * t));
        }

        private static float DistanceToPolyline(Vector2[] pts, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                float d = DistanceToSegment(p, pts[i], pts[i + 1]);
                if (d < best) best = d;
            }

            return best;
        }

        private float ValleyFactor(float x, float z)
        {
            var p = new Vector2(x, z);
            float lake = Mathf.Sqrt(
                ((x - LakeCenter.x) / LakeRadiusX) * ((x - LakeCenter.x) / LakeRadiusX)
                + ((z - LakeCenter.y) / LakeRadiusZ) * ((z - LakeCenter.y) / LakeRadiusZ));
            float lakeF = 0f;
            if (lake < 1f) lakeF = 1f;
            else if (lake < 1.34f) lakeF = 1f - Smooth01((lake - 1f) / 0.34f);

            float riverF = 0f;
            if (_riverSamples.Length > 1)
            {
                float rd = DistanceToPolyline(_riverSamples, p);
                const float riverHalf = 4.8f;
                if (rd < riverHalf) riverF = 1f;
                else if (rd < riverHalf + 7f) riverF = 1f - Smooth01((rd - riverHalf) / 7f);
            }

            float pd = Vector2.Distance(p, _poolCenter);
            float poolF = 0f;
            if (pd < PoolRadius) poolF = 1f;
            else if (pd < PoolRadius + 6f) poolF = 1f - Smooth01((pd - PoolRadius) / 6f);

            return Mathf.Max(lakeF, Mathf.Max(riverF, poolF));
        }

        private static float LandHeight(float x, float z)
        {
            float n1 = ValueNoise((x * 0.016f) + 13.7f, (z * 0.016f) + 4.2f);
            float n2 = ValueNoise((x * 0.045f) + 31.1f, (z * 0.045f) + 9.3f);
            float n3 = ValueNoise((x * 0.11f) + 5.5f, (z * 0.11f) + 17.7f);
            float rolling = (n1 * 0.62f) + (n2 * 0.28f) + (n3 * 0.10f);
            float h = 1.3f + (rolling * 9.6f);

            // Rising rim: the horizon is never a flat line. South stays lower so the sun and the lake valley read well.
            float dx = Mathf.Max(0f, Mathf.Max((PlayMinX - 6f) - x, x - (PlayMaxX + 6f)));
            float dz = Mathf.Max(0f, Mathf.Max((PlayMinZ - 6f) - z, z - (PlayMaxZ + 4f)));
            float rim = Mathf.Sqrt((dx * dx) + (dz * dz * 0.72f));
            float southFactor = z < PlayMinZ ? 0.42f : 1f;
            h += Mathf.Clamp01((rim - 40f) / 120f) * 13f * (0.55f + (0.45f * n1)) * southFactor;
            return h;
        }

        private float TerrainHeightBase(float x, float z)
        {
            float bx = Mathf.Max(0f, Mathf.Max(PlayMinX - x, x - PlayMaxX));
            float bz = Mathf.Max(0f, Mathf.Max(PlayMinZ - z, z - PlayMaxZ));
            float d = Mathf.Sqrt((bx * bx) + (bz * bz));
            // v2.30: outside the walls the land starts right at meadow level (just under the slab edge) and rolls up
            // into hills over 20 m, so the water in the carved lake/river basin always sits below its banks. Vertices
            // inside the play rectangle keep the same base height (hidden under the slabs — the terrain mesh skips
            // every cell completely inside the rectangle) and never receive valley carving.
            float h = Mathf.Lerp(-0.04f, LandHeight(x, z), Smooth01(d / 20f));
            if (d > 0f)
            {
                float v = ValleyFactor(x, z);
                if (v > 6.7e-7f)
                {
                    h = Mathf.Lerp(h, ValleyFloor, v);
                }
            }

            // Flat bowl south of the yard: the ground under the whole hillock loop (down to z = -58) and the country
            // road start stays below the asphalt, so green terrain can never rise through the road.
            if (z < -36f)
            {
                float ax = 1f - Smooth01((Mathf.Abs(x) - 16f) / 12f);
                float az = 1f - Smooth01(((-37f - z) - 24f) / 12f);
                h = Mathf.Lerp(h, -0.06f, ax * az);
            }

            return h;
        }

        /// <summary>Terrain height with the road corridor graded: the country road continues smoothly through the hills.</summary>
        private float TerrainHeight(float x, float z)
        {
            float h = TerrainHeightBase(x, z);
            if (_roadHeights == null)
            {
                return h;
            }

            int nearest = RoadMap.Nearest(x, z, out float rd);
            const float corridorHalf = 10.4f;
            const float corridorBlend = 10f;
            if (rd < corridorHalf + corridorBlend && nearest >= 0 && nearest < _roadHeights.Length)
            {
                // The graded corridor sits clearly below the asphalt surface so the terrain never pokes through it.
                float target = _roadHeights[nearest] - 0.30f;
                h = Mathf.Lerp(h, target, 1f - Smooth01((rd - corridorHalf) / corridorBlend));
            }

            return h;
        }

        /// <summary>Grades the continuation road: raw terrain heights along the centreline, smoothed into an even grade.</summary>
        private void BuildRoadHeights()
        {
            Vector2[] samples = RoadMap.Samples;
            int count = samples.Length;
            var current = new float[count];
            for (int i = 0; i < count; i++)
            {
                current[i] = TerrainHeightBase(samples[i].x, samples[i].y);
            }

            for (int pass = 0; pass < 5; pass++)
            {
                var next = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float sum = 0f;
                    int n = 0;
                    for (int j = Mathf.Max(0, i - 4); j <= Mathf.Min(count - 1, i + 4); j++)
                    {
                        sum += current[j];
                        n++;
                    }

                    next[i] = sum / n;
                }

                current = next;
            }

            _roadHeights = new float[count];
            for (int i = 0; i < count; i++)
            {
                _roadHeights[i] = Mathf.Max(0.02f, current[i]);
            }

            RoadMap.SetHeights(_roadHeights);
        }

        private static float CliffRadiusNoise(float theta)
        {
            return (0.11f * Mathf.Sin((3f * theta) + 0.7f)) + (0.06f * Mathf.Sin((5f * theta) + 2.1f)) + (0.035f * Mathf.Sin((8f * theta) + 4.0f));
        }

        /// <summary>Radial profile of the waterfall cliff: flat grassy top, sheer rock wall, talus apron down to the pool.</summary>
        private static float CliffProfile(float t)
        {
            if (t <= 0.30f)
            {
                float u = t / 0.30f;
                return 1f - (0.05f * u * u);
            }

            if (t <= 0.52f)
            {
                float u = (t - 0.30f) / 0.22f;
                return Mathf.Lerp(0.95f, 0.35f, Smooth01(u));
            }

            float v = Mathf.Clamp01((t - 0.52f) / 0.48f);
            return 0.35f * (1f - v);
        }

        private Vector2[] BuildRiverSamples()
        {
            var control = new[]
            {
                new Vector2(53.2f, -1.6f), new Vector2(52.2f, -13f), new Vector2(55.2f, -27f),
                new Vector2(53.2f, -40f), new Vector2(46.6f, -54f), LakeCenter
            };
            const int perSegment = 10;
            var result = new List<Vector2>();
            for (int i = 0; i < control.Length - 1; i++)
            {
                Vector2 p0 = control[Mathf.Max(0, i - 1)];
                Vector2 p1 = control[i];
                Vector2 p2 = control[i + 1];
                Vector2 p3 = control[Mathf.Min(control.Length - 1, i + 2)];
                for (int k = 0; k < perSegment; k++)
                {
                    float t = k / (float)perSegment;
                    result.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }

            result.Add(control[control.Length - 1]);
            return result.ToArray();
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + ((-p0 + p2) * t) + ((2f * p0 - 5f * p1 + 4f * p2 - p3) * t2) + ((-p0 + 3f * p1 - 3f * p2 + p3) * t3));
        }

        // ------------------------------------------------------------------ Mesh builder (flat-shaded, per-material submeshes)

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

            /// <summary>Adds a triangle, flipping the winding when needed so its front face points along <paramref name="normalHint"/>.</summary>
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

            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normalHint)
            {
                Tri(sub, a, b, c, normalHint);
                Tri(sub, a, c, d, normalHint);
            }

            public bool HasGeometry
            {
                get
                {
                    for (int i = 0; i < MaterialCount; i++)
                    {
                        if (_verts[i].Count > 0)
                        {
                            return true;
                        }
                    }

                    return false;
                }
            }

            public GameObject Build(string name, Transform parent, Material[] mats, out Mesh mesh, bool castShadows = false)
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

                mesh = new Mesh { name = name };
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
                renderer.receiveShadows = false;
                return go;
            }
        }

        // ------------------------------------------------------------------ Build

        private void BuildAll()
        {
            Transform root = transform;

            BuildTerrainMesh(root);

            var massifs = new MeshBuilder();
            for (int i = 0; i < Massifs.Length; i++) AddMassif(massifs, Massifs[i]);
            AddWaterfallCliff(massifs);
            massifs.Build("BackdropMountains", root, _materials, out _);

            BuildWater(root);
            BuildRoad(root);
            BuildTrees(root);
            BuildBackdropGrass(root);
            BuildClouds(root);
        }

        private static bool IsInsidePlayRect(float x, float z)
        {
            return x > PlayMinX && x < PlayMaxX && z > PlayMinZ && z < PlayMaxZ;
        }

        private void BuildTerrainMesh(Transform parent)
        {
            var mb = new MeshBuilder();
            int nx = TerrainCellsX;
            int nz = TerrainCellsZ;
            float stepX = (TerrainMaxX - TerrainMinX) / nx;
            float stepZ = (TerrainMaxZ - TerrainMinZ) / nz;
            var heights = new float[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
            {
                float x = TerrainMinX + (i * stepX);
                for (int j = 0; j <= nz; j++)
                {
                    float z = TerrainMinZ + (j * stepZ);
                    heights[i, j] = TerrainHeight(x, z);
                }
            }

            for (int i = 0; i < nx; i++)
            {
                float x0 = TerrainMinX + (i * stepX);
                float x1 = x0 + stepX;
                for (int j = 0; j < nz; j++)
                {
                    float z0 = TerrainMinZ + (j * stepZ);
                    float z1 = z0 + stepZ;
                    Vector3 p00 = new Vector3(x0, heights[i, j], z0);
                    Vector3 p10 = new Vector3(x1, heights[i + 1, j], z0);
                    Vector3 p01 = new Vector3(x0, heights[i, j + 1], z1);
                    Vector3 p11 = new Vector3(x1, heights[i + 1, j + 1], z1);
                    // v2.30: skip every terrain cell completely inside the playable rectangle — the meadow slabs and the
                    // mountain cover that area, so this backdrop terrain can never act as a green lid over dug tunnels.
                    if (IsInsidePlayRect(x0, z0) && IsInsidePlayRect(x1, z0) && IsInsidePlayRect(x0, z1) && IsInsidePlayRect(x1, z1))
                    {
                        continue;
                    }

                    AddTerrainTri(mb, p00, p01, p11);
                    AddTerrainTri(mb, p00, p11, p10);
                }
            }

            mb.Build("BackdropTerrain", parent, _materials, out _);
        }

        private void AddTerrainTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 centroid = (a + b + c) / 3f;
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.y < 0f) n = -n;
            n.Normalize();

            float noise = ValueNoise((centroid.x * 0.07f) + 3.1f, (centroid.z * 0.07f) + 9.4f);
            float v = ValleyFactor(centroid.x, centroid.z);
            int sub;
            if (v > 0.04f && centroid.y < WaterLevel + 0.45f)
            {
                sub = n.y > 0.62f ? MatShore : MatRockDark;
            }
            else if (centroid.y > 22f + (noise * 5f) && n.y > 0.45f)
            {
                sub = MatSnow;
            }
            else if (centroid.y > 14f + (noise * 4f))
            {
                sub = MatRock;
            }
            else if (n.y < 0.80f || centroid.y > 6.6f + (noise * 2.4f))
            {
                sub = MatGrassDark;
            }
            else
            {
                sub = MatGrass;
            }

            mb.Tri(sub, a, b, c, Vector3.up);
        }

        // ------------------------------------------------------------------ Mountains

        private void AddMassif(MeshBuilder mb, Massif m)
        {
            const int seg = 28;
            float[] ringT = { 0.11f, 0.23f, 0.36f, 0.50f, 0.64f, 0.77f, 0.89f, 1.0f };
            const float baseY = -3f;
            float peakY = m.H + baseY;
            float p1 = Hash(m.Seed, 3) * 6.283f;
            float p2 = Hash(m.Seed, 7) * 6.283f;
            float p3 = Hash(m.Seed, 11) * 6.283f;
            float axisX = m.X;
            float axisZ = m.Z;

            var pts = new Vector3[ringT.Length, seg];
            for (int r = 0; r < ringT.Length; r++)
            {
                float t = ringT[r];
                float hFactor = Mathf.Pow(1f - t, 1.34f);
                for (int j = 0; j < seg; j++)
                {
                    float th = j * Mathf.PI * 2f / seg;
                    float shape = 1f + (0.17f * Mathf.Sin((3f * th) + p1)) + (0.10f * Mathf.Sin((5f * th) + p2)) + (0.055f * Mathf.Sin((8f * th) + p3 + (t * 1.6f)));
                    float rad = t * m.R * shape;
                    float ridge = 0.90f + (0.10f * Mathf.Cos((2f * th) + p2 + (t * 2.2f))) + (0.05f * Mathf.Sin((5f * th) + (t * 3f) + p1));
                    float yNorm = Mathf.Clamp01(hFactor * ridge);
                    float y = baseY + ((peakY - baseY) * yNorm);
                    pts[r, j] = new Vector3(axisX + (Mathf.Cos(th) * rad), y, axisZ + (Mathf.Sin(th) * rad));
                }
            }

            var peak = new Vector3(axisX + (Mathf.Cos(p1) * 0.04f * m.R), peakY, axisZ + (Mathf.Sin(p2) * 0.04f * m.R));
            for (int j = 0; j < seg; j++)
            {
                AddMassifTri(mb, m, peak, pts[0, j], pts[0, (j + 1) % seg], axisX, axisZ, baseY, peakY);
            }

            for (int r = 0; r < ringT.Length - 1; r++)
            {
                for (int j = 0; j < seg; j++)
                {
                    int jn = (j + 1) % seg;
                    Vector3 a = pts[r, j];
                    Vector3 b = pts[r, jn];
                    Vector3 c = pts[r + 1, jn];
                    Vector3 d = pts[r + 1, j];
                    AddMassifTri(mb, m, a, b, c, axisX, axisZ, baseY, peakY);
                    AddMassifTri(mb, m, a, c, d, axisX, axisZ, baseY, peakY);
                }
            }
        }

        private static void AddMassifTri(MeshBuilder mb, Massif m, Vector3 a, Vector3 b, Vector3 c, float axisX, float axisZ, float baseY, float peakY)
        {
            Vector3 centroid = (a + b + c) / 3f;
            Vector3 toward = new Vector3(centroid.x - axisX + 0.001f, 0f, centroid.z - axisZ);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, toward) < 0f) n = -n;
            n.Normalize();

            float ratio = Mathf.InverseLerp(baseY, peakY, centroid.y);
            float noise = ValueNoise((centroid.x * 0.09f) + m.Seed, (centroid.z * 0.09f) + 2.3f);
            float steep = 1f - Mathf.Clamp01(n.y);
            int sub;
            if (ratio > m.Snow + (steep * 0.20f) + ((noise - 0.5f) * 0.08f))
            {
                sub = MatSnow;
            }
            else if (ratio < 0.36f + ((noise - 0.5f) * 0.10f) && n.y > 0.42f)
            {
                sub = MatGrassDark;
            }
            else if (n.y < 0.52f || ratio > 0.52f + (noise * 0.08f))
            {
                sub = MatRockDark;
            }
            else
            {
                sub = MatRock;
            }

            mb.Tri(sub, a, b, c, toward);
        }

        private void AddWaterfallCliff(MeshBuilder mb)
        {
            const int seg = 30;
            float[] ringT = { 0.12f, 0.27f, 0.30f, 0.34f, 0.38f, 0.42f, 0.46f, 0.50f, 0.54f, 0.62f, 0.73f, 0.86f, 1.0f };
            float peakY = CliffBaseY + CliffHeight;
            var pts = new Vector3[ringT.Length, seg];
            for (int r = 0; r < ringT.Length; r++)
            {
                float t = ringT[r];
                for (int j = 0; j < seg; j++)
                {
                    float th = j * Mathf.PI * 2f / seg;
                    float rad = t * CliffRadius * (1f + CliffRadiusNoise(th));
                    float y = CliffBaseY + ((CliffHeight) * CliffProfile(t));
                    pts[r, j] = new Vector3(CliffCenter.x + (Mathf.Cos(th) * rad), y, CliffCenter.y + (Mathf.Sin(th) * rad));
                }
            }

            var peak = new Vector3(CliffCenter.x, peakY, CliffCenter.y);
            for (int j = 0; j < seg; j++)
            {
                AddCliffTri(mb, peak, pts[0, j], pts[0, (j + 1) % seg], peakY);
            }

            for (int r = 0; r < ringT.Length - 1; r++)
            {
                for (int j = 0; j < seg; j++)
                {
                    int jn = (j + 1) % seg;
                    Vector3 a = pts[r, j];
                    Vector3 b = pts[r, jn];
                    Vector3 c = pts[r + 1, jn];
                    Vector3 d = pts[r + 1, j];
                    AddCliffTri(mb, a, b, c, peakY);
                    AddCliffTri(mb, a, c, d, peakY);
                }
            }
        }

        private static void AddCliffTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, float peakY)
        {
            Vector3 centroid = (a + b + c) / 3f;
            Vector3 toward = new Vector3(centroid.x - CliffCenter.x + 0.001f, 0f, centroid.z - CliffCenter.y);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, toward) < 0f) n = -n;
            n.Normalize();

            float ratio = Mathf.InverseLerp(CliffBaseY, peakY, centroid.y);
            float noise = ValueNoise((centroid.x * 0.12f) + 5.3f, (centroid.z * 0.12f) + 1.1f);
            int sub;
            if (ratio > 0.88f + ((noise - 0.5f) * 0.06f) && n.y > 0.35f)
            {
                sub = MatSnow;
            }
            else if (ratio > 0.72f)
            {
                sub = n.y > 0.62f ? MatGrassDark : MatRock;
            }
            else if (ratio < 0.20f && n.y > 0.48f)
            {
                sub = MatGrassDark;
            }
            else if (n.y < 0.36f || ratio > 0.55f)
            {
                sub = MatRockDark;
            }
            else
            {
                sub = MatRock;
            }

            mb.Tri(sub, a, b, c, toward);
        }

        // ------------------------------------------------------------------ Waterfall, river, lake

        private Vector3 CliffSurface(float t, Vector3 outward, out float width)
        {
            float n = CliffRadiusNoise(_fallTheta);
            float r = t * CliffRadius * (1f + n);
            float y = CliffBaseY + (CliffHeight * CliffProfile(t));
            width = Mathf.Lerp(2.5f, 4.1f, t) + (0.28f * Mathf.Sin((t * 9.5f) + 0.6f));
            return new Vector3(CliffCenter.x + (outward.x * r), y, CliffCenter.y + (outward.z * r));
        }

        private void BuildWater(Transform parent)
        {
            var mb = new MeshBuilder();
            Vector3 outward = new Vector3(_fallDir.x, 0f, _fallDir.y).normalized;
            Vector3 right = new Vector3(-outward.z, 0f, outward.x);

            // Precompute ribbon samples: from just below the plateau rim, across the cliff wall, down the talus to the pool.
            for (int i = 0; i < FallSamples; i++)
            {
                float s = i / (float)(FallSamples - 1);
                float t = Mathf.Lerp(0.315f, 1.0f, s);
                Vector3 c = CliffSurface(t, outward, out float width);
                _fallCenters[i] = c + (outward * 0.34f);
                _fallOutward[i] = outward;
                _fallRights[i] = right;
                _fallHalfWidths[i] = width;
            }

            // Waterfall sheet: quads between consecutive samples, facing the play area.
            for (int i = 0; i < FallSamples - 1; i++)
            {
                Vector3 a = _fallCenters[i];
                Vector3 b = _fallCenters[i + 1];
                float wa = (i == 0) ? 0.8f : _fallHalfWidths[i];
                float wb = (i + 1 == FallSamples - 1) ? _fallHalfWidths[i + 1] * 0.9f : _fallHalfWidths[i + 1];
                Vector3 al = a - (right * wa);
                Vector3 ar = a + (right * wa);
                Vector3 bl = b - (right * wb);
                Vector3 br = b + (right * wb);
                mb.Quad(MatWaterfall, al, ar, br, bl, outward + Vector3.up * 0.15f);
            }

            // Two thinner bright streaks beside the main sheet.
            for (int streak = 0; streak < 2; streak++)
            {
                float sideSign = streak == 0 ? -1f : 1f;
                for (int i = 4; i < FallSamples - 10; i += 2)
                {
                    Vector3 a = _fallCenters[i] + (right * (sideSign * _fallHalfWidths[i] * 0.62f)) + (outward * 0.06f);
                    Vector3 b = _fallCenters[i + 2] + (right * (sideSign * _fallHalfWidths[i + 2] * 0.62f)) + (outward * 0.06f);
                    Vector3 off = right * (0.45f + (0.15f * streak));
                    mb.Quad(MatFoam, a - off, a + off, b + off, b - off, outward + Vector3.up * 0.15f);
                }
            }

            // White foam centre at the cliff-foot pool. The spray mist is a separate animated mesh (SetupMist):
            // puffs rise a little above the pool and shrink away.
            AddDisc(mb, MatFoam, _poolCenter + (_fallDir * 0.6f), 2.5f, 2.2f, WaterLevel + 0.06f, 12, 0.2f, 7);

            // Top lip: a small static pond on the plateau feeding the waterfall.
            Vector3 lip = CliffSurface(0.285f, outward, out _) + (outward * 1.2f) + (Vector3.up * 0.22f);
            AddDisc(mb, MatWater, new Vector2(lip.x, lip.z), 3.2f, 2.6f, lip.y, 12, 0.12f, 9);

            mb.Build("BackdropWater", parent, _materials, out _);

            // v2.30: the pool, river ribbon and lake are a separate dynamic, animated surface (waves + foam ripples)
            // with solid water colliders; the old static flat discs were replaced by it.
            BuildAnimatedWater(parent);
            SetupWaterRipples(parent);
            BuildWaterColliders(parent);
            SetupFlow(parent);
            SetupMist(parent);
        }

        // ------------------------------------------------------------------ Animated water surface + ripples + colliders

        private void BuildAnimatedWater(Transform parent)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            AddDiscToList(verts, tris, _poolCenter, PoolRadius + 3.7f, PoolRadius + 3.4f, WaterLevel, 26, 0.09f, 3);
            AddRiverStripToList(verts, tris, _riverSamples, RiverWaterWidth * 0.5f, WaterLevel);
            AddDiscToList(verts, tris, LakeCenter, LakeRadiusX * 1.26f, LakeRadiusZ * 1.26f, WaterLevel, 44, 0.05f, 13);

            _waterBaseVerts = verts.ToArray();
            _waterWorkVerts = new Vector3[_waterBaseVerts.Length];
            var mesh = new Mesh { name = "WaterSurface" };
            mesh.MarkDynamic();
            mesh.SetVertices(_waterBaseVerts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, 1.5f, 0f));
            mesh.bounds = bounds;

            var go = new GameObject("WaterSurface");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials[MatWater];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _waterMesh = mesh;
        }

        private static void AddTriUp(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).y < 0f)
            {
                Vector3 tmp = b;
                b = c;
                c = tmp;
            }

            int start = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(start);
            tris.Add(start + 1);
            tris.Add(start + 2);
        }

        private static void AddDiscToList(List<Vector3> verts, List<int> tris, Vector2 center, float rx, float rz, float y, int sides, float irregular, int seed)
        {
            Vector3 c = new Vector3(center.x, y, center.y);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                float k0 = 1f + (irregular * Mathf.Sin((a0 * 3f) + seed));
                float k1 = 1f + (irregular * Mathf.Sin((a1 * 3f) + seed));
                Vector3 p0 = new Vector3(center.x + (Mathf.Cos(a0) * rx * k0), y, center.y + (Mathf.Sin(a0) * rz * k0));
                Vector3 p1 = new Vector3(center.x + (Mathf.Cos(a1) * rx * k1), y, center.y + (Mathf.Sin(a1) * rz * k1));
                AddTriUp(verts, tris, c, p0, p1);
            }
        }

        private static void AddRiverStripToList(List<Vector3> verts, List<int> tris, Vector2[] pts, float halfWidth, float y)
        {
            Vector3 prevL = Vector3.zero;
            Vector3 prevR = Vector3.zero;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 tan;
                if (i == 0) tan = (pts[1] - pts[0]).normalized;
                else if (i == pts.Length - 1) tan = (pts[i] - pts[i - 1]).normalized;
                else tan = (pts[i + 1] - pts[i - 1]).normalized;
                Vector2 side = new Vector2(-tan.y, tan.x);
                Vector2 c = pts[i];
                Vector3 l = new Vector3(c.x - (side.x * halfWidth), y, c.y - (side.y * halfWidth));
                Vector3 r = new Vector3(c.x + (side.x * halfWidth), y, c.y + (side.y * halfWidth));
                if (i > 0)
                {
                    AddTriUp(verts, tris, prevL, prevR, r);
                    AddTriUp(verts, tris, prevL, r, l);
                }

                prevL = l;
                prevR = r;
            }
        }

        private void SetupWaterRipples(Transform parent)
        {
            _ripplePhase = new float[RippleCount];
            _rippleLane = new float[RippleCount];
            _rippleSize = new float[RippleCount];
            _rippleKind = new int[RippleCount];
            _rippleAnchor = new Vector2[RippleCount];
            var rng = new System.Random(4242);
            for (int i = 0; i < RippleCount; i++)
            {
                _ripplePhase[i] = (float)rng.NextDouble();
                // Small, thin foam crests (half-width 0.16–0.36 m) instead of big flat diamonds on the water.
                _rippleSize[i] = 0.16f + ((float)rng.NextDouble() * 0.20f);
                if (i < 12)
                {
                    _rippleKind[i] = 0; // river ripple gliding downstream
                    _rippleLane[i] = ((float)rng.NextDouble() * 2f - 1f) * 5.6f;
                }
                else if (i < 20)
                {
                    _rippleKind[i] = 1; // lake ripple slowly drifting
                    float fx = (float)rng.NextDouble() * 2f - 1f;
                    float fz = (float)rng.NextDouble() * 2f - 1f;
                    float len = Mathf.Sqrt((fx * fx) + (fz * fz));
                    float maxLen = 0.70f;
                    if (len > maxLen)
                    {
                        fx *= maxLen / len;
                        fz *= maxLen / len;
                    }

                    _rippleAnchor[i] = new Vector2(LakeCenter.x + (fx * LakeRadiusX * 1.26f), LakeCenter.y + (fz * LakeRadiusZ * 1.26f));
                }
                else
                {
                    _rippleKind[i] = 2; // pool ripple circling the waterfall foam
                    _rippleLane[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                    _rippleAnchor[i] = new Vector2(2.0f + ((float)rng.NextDouble() * 2.8f), 0.5f + ((float)rng.NextDouble() * 0.5f));
                }
            }

            _rippleWorkVerts = new Vector3[RippleCount * 4];
            var tris = new int[RippleCount * 6];
            for (int i = 0; i < RippleCount; i++)
            {
                int v = i * 4;
                int t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }

            var mesh = new Mesh { name = "WaterRipples" };
            mesh.MarkDynamic();
            mesh.vertices = _rippleWorkVerts;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, WaterLevel, -10f), new Vector3(280f, 3f, 240f));
            var go = new GameObject("WaterRipples");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials[MatFoam];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _rippleMesh = mesh;
            UpdateWater(0f);
        }

        private void UpdateWater(float dt)
        {
            _waterTime += dt;
            float t = _waterTime;

            if (_waterMesh != null && _waterBaseVerts != null && _waterWorkVerts != null)
            {
                for (int i = 0; i < _waterBaseVerts.Length; i++)
                {
                    Vector3 p = _waterBaseVerts[i];
                    float wave = (Mathf.Sin((t * 1.7f) + (p.x * 0.42f) + (p.z * 0.33f)) * 0.032f)
                        + (Mathf.Sin((t * 2.7f) + (p.x * 0.90f) - (p.z * 0.70f)) * 0.016f);
                    p.y = WaterLevel + wave;
                    _waterWorkVerts[i] = p;
                }

                _waterMesh.SetVertices(_waterWorkVerts);
            }

            if (_rippleMesh != null && _rippleWorkVerts != null)
            {
                Vector2 pool = _poolCenter.sqrMagnitude > 0.0001f ? _poolCenter : ComputePoolCenter();
                for (int i = 0; i < RippleCount; i++)
                {
                    Vector2 c;
                    float size = _rippleSize[i];
                    int kind = _rippleKind[i];
                    if (kind == 0 && _riverSamples.Length > 1)
                    {
                        float s = Mathf.Repeat(_ripplePhase[i] + (t * 0.055f), 1f);
                        Vector2 tangent;
                        Vector2 p = SampleRiver(s, out tangent);
                        Vector2 side = new Vector2(-tangent.y, tangent.x);
                        c = p + (side * _rippleLane[i]);
                        size *= 0.75f + (0.35f * Mathf.Sin(s * Mathf.PI));
                    }
                    else if (kind == 1)
                    {
                        Vector2 a = _rippleAnchor[i];
                        c = new Vector2(
                            a.x + (Mathf.Cos((t * 0.22f) + (i * 1.7f)) * 1.9f),
                            a.y + (Mathf.Sin((t * 0.18f) + (i * 1.1f)) * 1.3f));
                        size *= 1.15f + (0.35f * Mathf.Sin((t * 0.9f) + i));
                    }
                    else
                    {
                        float ang = (t * 0.45f) + _rippleLane[i];
                        float rad = _rippleAnchor[i].x * 0.82f;
                        c = pool + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                        size *= 0.85f + (0.25f * Mathf.Sin((t * 1.3f) + i));
                    }

                    float y = WaterLevel + 0.036f + (Mathf.Sin((t * 1.7f) + (c.x * 0.42f) + (c.y * 0.33f)) * 0.02f);
                    float sx = c.x;
                    float sz = c.y;
                    int v = i * 4;
                    _rippleWorkVerts[v] = new Vector3(sx + size, y, sz);
                    _rippleWorkVerts[v + 1] = new Vector3(sx, y, sz + (size * 0.34f));
                    _rippleWorkVerts[v + 2] = new Vector3(sx - size, y, sz);
                    _rippleWorkVerts[v + 3] = new Vector3(sx, y, sz - (size * 0.34f));
                }

                _rippleMesh.SetVertices(_rippleWorkVerts);
            }
        }

        private Vector2 SampleRiver(float s, out Vector2 tangent)
        {
            float f = Mathf.Clamp01(s) * (_riverSamples.Length - 1);
            int i0 = Mathf.Min(_riverSamples.Length - 2, Mathf.FloorToInt(f));
            int i1 = i0 + 1;
            Vector2 a = _riverSamples[i0];
            Vector2 b = _riverSamples[i1];
            tangent = (b - a).normalized;
            return Vector2.Lerp(a, b, f - i0);
        }

        private void BuildWaterColliders(Transform parent)
        {
            var lakeGo = new GameObject("LakeWaterCollider");
            lakeGo.transform.SetParent(parent, false);
            lakeGo.transform.position = new Vector3(LakeCenter.x, WaterLevel - 0.9f, LakeCenter.y);
            BoxCollider lake = lakeGo.AddComponent<BoxCollider>();
            lake.size = new Vector3(LakeRadiusX * 1.26f * 2f, 1.8f, LakeRadiusZ * 1.26f * 2f);
            lake.isTrigger = false;
            LakeWaterCollider = lake;

            var poolGo = new GameObject("PoolWaterCollider");
            poolGo.transform.SetParent(parent, false);
            poolGo.transform.position = new Vector3(_poolCenter.x, WaterLevel - 0.9f, _poolCenter.y);
            BoxCollider pool = poolGo.AddComponent<BoxCollider>();
            float poolSize = (PoolRadius + 3.7f) * 2f;
            pool.size = new Vector3(poolSize, 1.8f, poolSize);
            pool.isTrigger = false;
            PoolWaterCollider = pool;

            var riverRoot = new GameObject("RiverWaterCollider");
            riverRoot.transform.SetParent(parent, false);
            var riverBoxes = new List<Collider>();
            for (int i = 0; i < _riverSamples.Length - 1; i += 3)
            {
                int j = Mathf.Min(_riverSamples.Length - 1, i + 3);
                Vector2 a = _riverSamples[i];
                Vector2 b = _riverSamples[j];
                Vector2 delta = b - a;
                float len = delta.magnitude;
                if (len < 1.2f)
                {
                    continue;
                }

                Vector2 dir = delta / len;
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                Vector2 mid = (a + b) * 0.5f;
                var seg = new GameObject("RiverSegment_" + riverBoxes.Count);
                seg.transform.SetParent(riverRoot.transform, false);
                seg.transform.position = new Vector3(mid.x, WaterLevel - 0.9f, mid.y);
                seg.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                BoxCollider box = seg.AddComponent<BoxCollider>();
                box.size = new Vector3(RiverWaterWidth, 1.8f, len + 0.8f);
                box.isTrigger = false;
                riverBoxes.Add(box);
            }

            RiverWaterColliders = riverBoxes.ToArray();
        }

        private void BuildRiverStrip(MeshBuilder mb, Vector2[] pts, float halfWidth, float y)
        {
            Vector3 prevL = Vector3.zero;
            Vector3 prevR = Vector3.zero;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 tan;
                if (i == 0) tan = (pts[1] - pts[0]).normalized;
                else if (i == pts.Length - 1) tan = (pts[i] - pts[i - 1]).normalized;
                else tan = (pts[i + 1] - pts[i - 1]).normalized;
                Vector2 side = new Vector2(-tan.y, tan.x);
                Vector2 c = pts[i];
                Vector3 l = new Vector3(c.x - (side.x * halfWidth), y, c.y - (side.y * halfWidth));
                Vector3 r = new Vector3(c.x + (side.x * halfWidth), y, c.y + (side.y * halfWidth));
                if (i > 0)
                {
                    mb.Quad(MatWater, prevL, prevR, r, l, Vector3.up);
                }

                prevL = l;
                prevR = r;
            }
        }

        private static void AddDisc(MeshBuilder mb, int sub, Vector2 center, float rx, float rz, float y, int sides, float irregular, int seed)
        {
            Vector3 c = new Vector3(center.x, y, center.y);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                float k0 = 1f + (irregular * Mathf.Sin((a0 * 3f) + seed));
                float k1 = 1f + (irregular * Mathf.Sin((a1 * 3f) + seed));
                Vector3 p0 = new Vector3(center.x + (Mathf.Cos(a0) * rx * k0), y, center.y + (Mathf.Sin(a0) * rz * k0));
                Vector3 p1 = new Vector3(center.x + (Mathf.Cos(a1) * rx * k1), y, center.y + (Mathf.Sin(a1) * rz * k1));
                mb.Tri(sub, c, p0, p1, Vector3.up);
            }
        }

        private void SetupFlow(Transform parent)
        {
            int vertsPerBand = (FlowSegments + 1) * 2;
            _flowVerts = new Vector3[FlowBands * vertsPerBand];
            var tris = new int[FlowBands * FlowSegments * 12];
            int ti = 0;
            for (int b = 0; b < FlowBands; b++)
            {
                int bbase = b * vertsPerBand;
                for (int k = 0; k < FlowSegments; k++)
                {
                    int a = bbase + (k * 2);
                    int c = a + 2;
                    // Double-sided quads so the flowing water is visible from any angle.
                    tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = c + 1;
                    tris[ti++] = a; tris[ti++] = c + 1; tris[ti++] = c;
                    tris[ti++] = a; tris[ti++] = c + 1; tris[ti++] = a + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = c + 1;
                }
            }

            _flowMesh = new Mesh { name = "WaterfallFlow" };
            _flowMesh.MarkDynamic();
            _flowMesh.vertices = _flowVerts;
            _flowMesh.triangles = tris;
            var go = new GameObject("WaterfallFlow");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _flowMesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials[MatFoam];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            UpdateFlow(0f);
        }

        private void UpdateFlow(float dt)
        {
            if (_flowMesh == null || _flowVerts == null)
            {
                return;
            }

            _flowTime += dt;
            float speed = 0.135f;
            int vertsPerBand = (FlowSegments + 1) * 2;
            for (int b = 0; b < FlowBands; b++)
            {
                float center = Mathf.Repeat((_flowTime * speed) + (b / (float)FlowBands), 1f);
                float half = 0.095f;
                for (int k = 0; k <= FlowSegments; k++)
                {
                    float f = k / (float)FlowSegments;
                    float s = Mathf.Clamp01(center - half + (2f * half * f));
                    float lens = Mathf.Sin(Mathf.PI * f);
                    lens = Mathf.Pow(Mathf.Clamp01(lens), 0.55f);
                    SampleFall(s, out Vector3 c, out Vector3 outward, out Vector3 right, out float hw);
                    float w = hw * 0.44f * lens;
                    Vector3 p = c + (outward * 0.42f);
                    int idx = (b * vertsPerBand) + (k * 2);
                    _flowVerts[idx] = p - (right * w);
                    _flowVerts[idx + 1] = p + (right * w);
                }
            }

            _flowMesh.vertices = _flowVerts;
            _flowMesh.RecalculateBounds();
        }

        private void SampleFall(float s, out Vector3 center, out Vector3 outward, out Vector3 right, out float halfWidth)
        {
            float f = Mathf.Clamp01(s) * (FallSamples - 1);
            int i0 = Mathf.Min(FallSamples - 2, Mathf.FloorToInt(f));
            float t = f - i0;
            center = Vector3.Lerp(_fallCenters[i0], _fallCenters[i0 + 1], t);
            outward = _fallOutward[i0];
            right = _fallRights[i0];
            halfWidth = Mathf.Lerp(_fallHalfWidths[i0], _fallHalfWidths[i0 + 1], t);
            if (halfWidth < 0.9f) halfWidth = 0.9f;
        }

        // ------------------------------------------------------------------ Continuation road

        private static Vector2 Catmull2D(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + ((-p0 + p2) * t) + ((2f * p0 - 5f * p1 + 4f * p2 - p3) * t2) + ((-p0 + 3f * p1 - 3f * p2 + p3) * t3));
        }

        private static Vector2[] SampleLoop(Vector2[] control, int perSegment)
        {
            int n = control.Length;
            var result = new Vector2[n * perSegment];
            for (int s = 0; s < n; s++)
            {
                Vector2 p0 = control[(s - 1 + n) % n];
                Vector2 p1 = control[s];
                Vector2 p2 = control[(s + 1) % n];
                Vector2 p3 = control[(s + 2) % n];
                for (int k = 0; k < perSegment; k++)
                {
                    result[(s * perSegment) + k] = Catmull2D(p0, p1, p2, p3, k / (float)perSegment);
                }
            }

            return result;
        }

        /// <summary>Asphalt ring road around the grassy hillock island (west lane south, U-turn behind the hillock,
        /// east lane back to the yard). Flat at y = 0.018 above the ground and dirt pads, with edge lines, a dashed
        /// centreline and a small skirt so nothing pokes through it.</summary>
        private void BuildYardLoop(MeshBuilder mb)
        {
            Vector2[] loop = SampleLoop(YardLoopControl, 6);
            int n = loop.Length;
            const float half = 3.05f;
            const float y = 0.018f;
            const float paintY = y + 0.007f;
            const float skirt = 0.18f;
            Vector3 prevL = Vector3.zero, prevR = Vector3.zero, prevSL = Vector3.zero, prevSR = Vector3.zero;
            Vector3 prevEL0 = Vector3.zero, prevEL1 = Vector3.zero, prevER0 = Vector3.zero, prevER1 = Vector3.zero;
            Vector3 prevDL = Vector3.zero, prevDR = Vector3.zero;
            bool prevDrawing = false;
            for (int i = 0; i <= n; i++)
            {
                int idx = i % n;
                Vector2 tan = (loop[(idx + 1) % n] - loop[(idx - 1 + n) % n]).normalized;
                var side2 = new Vector2(-tan.y, tan.x);
                Vector2 c = loop[idx];
                var side3 = new Vector3(side2.x, 0f, side2.y);
                var center = new Vector3(c.x, y, c.y);
                Vector3 l = center - (side3 * half);
                Vector3 r = center + (side3 * half);
                Vector3 sl = new Vector3(l.x, y - skirt, l.z);
                Vector3 sr = new Vector3(r.x, y - skirt, r.z);
                Vector3 eL0 = new Vector3(c.x, paintY, c.y) - (side3 * (half - 0.58f));
                Vector3 eL1 = new Vector3(c.x, paintY, c.y) - (side3 * (half - 0.42f));
                Vector3 eR0 = new Vector3(c.x, paintY, c.y) + (side3 * (half - 0.58f));
                Vector3 eR1 = new Vector3(c.x, paintY, c.y) + (side3 * (half - 0.42f));
                Vector3 dL = new Vector3(c.x, paintY, c.y) - (side3 * 0.11f);
                Vector3 dR = new Vector3(c.x, paintY, c.y) + (side3 * 0.11f);
                bool drawing = ((i % 9) < 4);
                if (i > 0)
                {
                    mb.Quad(MatAsphalt, prevL, prevR, r, l, Vector3.up);
                    mb.Quad(MatAsphalt, prevL, l, sl, prevSL, -side3);
                    mb.Quad(MatAsphalt, prevR, sr, r, prevSR, side3);
                    mb.Quad(MatRoadPaint, prevEL0, prevEL1, eL1, eL0, Vector3.up);
                    mb.Quad(MatRoadPaint, prevER0, prevER1, eR1, eR0, Vector3.up);
                    if (drawing && prevDrawing)
                    {
                        mb.Quad(MatRoadPaint, prevDL, prevDR, dR, dL, Vector3.up);
                    }
                }

                prevL = l;
                prevR = r;
                prevSL = sl;
                prevSR = sr;
                prevEL0 = eL0;
                prevEL1 = eL1;
                prevER0 = eR0;
                prevER1 = eR1;
                prevDL = dL;
                prevDR = dR;
                prevDrawing = drawing;
            }
        }

        private void BuildRoad(Transform parent)
        {
            Vector2[] samples = RoadMap.Samples;
            int count = samples.Length;
            var mb = new MeshBuilder();
            BuildYardLoop(mb);
            Vector3 prevL = Vector3.zero;
            Vector3 prevR = Vector3.zero;
            Vector3 prevEL0 = Vector3.zero, prevEL1 = Vector3.zero, prevER0 = Vector3.zero, prevER1 = Vector3.zero;
            Vector3 prevSL = Vector3.zero, prevSR = Vector3.zero;
            Vector3 prevDrawL = Vector3.zero, prevDrawR = Vector3.zero;
            int postIndex = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 tan;
                if (i == 0) tan = (samples[1] - samples[0]).normalized;
                else if (i == count - 1) tan = (samples[i] - samples[i - 1]).normalized;
                else tan = (samples[i + 1] - samples[i - 1]).normalized;
                var side = new Vector2(-tan.y, tan.x);
                float half = RoadMap.HalfWidthAtSample(i);
                float y = _roadHeights[i] + 0.04f;
                Vector2 c = samples[i];
                Vector3 l = new Vector3(c.x - (side.x * half), y, c.y - (side.y * half));
                Vector3 r = new Vector3(c.x + (side.x * half), y, c.y + (side.y * half));
                // Skirt going straight down from both edges so the asphalt never leaves a gap over the terrain.
                Vector3 sl = new Vector3(l.x, y - 0.70f, l.z);
                Vector3 sr = new Vector3(r.x, y - 0.70f, r.z);
                // White edge lines 0.55-0.42 m in from the asphalt edges.
                float eHalf0 = half - 0.58f;
                float eHalf1 = half - 0.42f;
                var side3 = new Vector3(side.x, 0f, side.y);
                Vector3 eL0 = new Vector3(c.x, y + 0.012f, c.y) - (side3 * eHalf0);
                Vector3 eL1 = new Vector3(c.x, y + 0.012f, c.y) - (side3 * eHalf1);
                Vector3 eR0 = new Vector3(c.x, y + 0.012f, c.y) + (side3 * eHalf0);
                Vector3 eR1 = new Vector3(c.x, y + 0.012f, c.y) + (side3 * eHalf1);
                if (i > 0)
                {
                    mb.Quad(MatAsphalt, prevL, prevR, r, l, Vector3.up);
                    mb.Quad(MatAsphalt, prevL, l, sl, prevSL, new Vector3(-side.x, 0f, -side.y));
                    mb.Quad(MatAsphalt, prevR, sr, r, prevSR, new Vector3(side.x, 0f, side.y));
                    mb.Quad(MatRoadPaint, prevEL0, prevEL1, eL1, eL0, Vector3.up);
                    mb.Quad(MatRoadPaint, prevER0, prevER1, eR1, eR0, Vector3.up);
                }

                // Dashed centreline (4 samples on, 5 off; dash ~4 m, gap ~6 m).
                bool drawing = (i % 9) < 4;
                Vector3 drawL = new Vector3(c.x, y + 0.012f, c.y) - (side3 * 0.11f);
                Vector3 drawR = new Vector3(c.x, y + 0.012f, c.y) + (side3 * 0.11f);
                if (drawing && i > 0 && ((i - 1) % 9) < 4)
                {
                    mb.Quad(MatRoadPaint, prevDrawL, prevDrawR, drawR, drawL, Vector3.up);
                }

                prevDrawL = drawL;
                prevDrawR = drawR;

                // Roadside wooden marker posts every ~9 m along the country lane (start once the ribbon has narrowed).
                if (i >= 22 && ((i - 22) % 8) == 0)
                {
                    int sideSign = ((postIndex % 2) == 0) ? 1 : -1;
                    float off = half + 1.1f;
                    Vector3 postBase = new Vector3(c.x + (side.x * off * sideSign), _roadHeights[i] + 0.02f, c.y + (side.y * off * sideSign));
                    AddRoadPost(mb, postBase, postIndex);
                    postIndex++;
                }

                prevL = l;
                prevR = r;
                prevSL = sl;
                prevSR = sr;
                prevEL0 = eL0;
                prevEL1 = eL1;
                prevER0 = eR0;
                prevER1 = eR1;
            }

            mb.Build("BackdropRoad", parent, _materials, out _);
        }

        // ------------------------------------------------------------------ Waterfall spray mist (rises and fades away)

        private void SetupMist(Transform parent)
        {
            if (_materials == null || _materials[MatFoam] == null)
            {
                return;
            }

            var rng = new System.Random(4242);
            _mistOffsetsX = new float[MistPuffs];
            _mistOffsetsZ = new float[MistPuffs];
            _mistPhases = new float[MistPuffs];
            _mistLifetimes = new float[MistPuffs];
            _mistRadii = new float[MistPuffs];
            _mistRise = new float[MistPuffs];
            _mistSeeds = new float[MistPuffs];
            for (int i = 0; i < MistPuffs; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 0.6f + ((float)rng.NextDouble() * 2.8f);
                _mistOffsetsX[i] = Mathf.Cos(a) * r;
                _mistOffsetsZ[i] = Mathf.Sin(a) * r;
                _mistPhases[i] = (float)rng.NextDouble();
                _mistLifetimes[i] = 2.0f + ((float)rng.NextDouble() * 1.2f);
                _mistRadii[i] = 0.75f + ((float)rng.NextDouble() * 0.85f);
                _mistRise[i] = 1.6f + ((float)rng.NextDouble() * 1.5f);
                _mistSeeds[i] = 11f + (i * 2.7f);
            }

            int vertsPerPuff = MistTrisPerPuff * 3;
            _mistVerts = new Vector3[MistPuffs * vertsPerPuff];
            int triCount = MistPuffs * MistTrisPerPuff;
            var tris = new int[triCount * 6];
            for (int t = 0; t < triCount; t++)
            {
                int b = t * 3;
                // Double-sided so every puff facet renders from any camera angle.
                tris[(t * 6) + 0] = b; tris[(t * 6) + 1] = b + 1; tris[(t * 6) + 2] = b + 2;
                tris[(t * 6) + 3] = b; tris[(t * 6) + 4] = b + 2; tris[(t * 6) + 5] = b + 1;
            }
            _mistMesh = new Mesh { name = "WaterfallMist" };
            _mistMesh.MarkDynamic();
            _mistMesh.vertices = _mistVerts;
            _mistMesh.triangles = tris;
            _mistMesh.RecalculateBounds();

            var go = new GameObject("WaterfallMist");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mistMesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials[MatFoam];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            UpdateMist(0f);
        }

        private void UpdateMist(float dt)
        {
            if (_mistMesh == null || _mistVerts == null)
            {
                return;
            }

            _mistTime += dt;
            Vector3 outward = new Vector3(_fallDir.x, 0f, _fallDir.y).normalized;
            var baseCenter = new Vector3(_poolCenter.x, WaterLevel + 0.35f, _poolCenter.y) + (outward * 0.9f);
            int vi = 0;
            for (int p = 0; p < MistPuffs; p++)
            {
                float t = Mathf.Repeat((_mistTime / _mistLifetimes[p]) + _mistPhases[p], 1f);
                // Grow quickly, rise slowly, then shrink back to nothing at the end of the cycle.
                float scale = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                scale = Mathf.Pow(Mathf.Max(0f, scale), 0.62f);
                float rise = _mistRise[p] * (t * (1.35f - (0.35f * t)));
                float driftX = _mistOffsetsX[p] + (Mathf.Sin((_mistTime * 1.7f) + p) * 0.25f * t);
                float driftZ = _mistOffsetsZ[p] + (Mathf.Cos((_mistTime * 1.3f) + (p * 1.6f)) * 0.25f * t);
                float r = _mistRadii[p] * scale;
                var center = new Vector3(baseCenter.x + driftX, baseCenter.y + rise, baseCenter.z + driftZ);
                var radii = new Vector3(r, r * 0.72f, r);
                float seed = _mistSeeds[p];
                for (int f = 0; f < OctaFaces.Length; f += 3)
                {
                    Vector3 a = Octa[OctaFaces[f]];
                    Vector3 b = Octa[OctaFaces[f + 1]];
                    Vector3 c = Octa[OctaFaces[f + 2]];
                    Vector3 ab = ((a + b) * 0.5f).normalized;
                    Vector3 bc = ((b + c) * 0.5f).normalized;
                    Vector3 ca = ((c + a) * 0.5f).normalized;
                    vi = MistTri(vi, center, radii, seed, a, ab, ca);
                    vi = MistTri(vi, center, radii, seed, ab, b, bc);
                    vi = MistTri(vi, center, radii, seed, ca, bc, c);
                    vi = MistTri(vi, center, radii, seed, ab, bc, ca);
                }
            }

            _mistMesh.vertices = _mistVerts;
            _mistMesh.RecalculateBounds();
        }

        private int MistTri(int vi, Vector3 center, Vector3 radii, float seed, Vector3 da, Vector3 db, Vector3 dc)
        {
            // Reuse the jittered blob shape used for clouds (flat-shaded facets, low-poly).
            Vector3 a = center + Vector3.Scale(Normalized(da) * BlobFactor(da, seed), radii);
            Vector3 b = center + Vector3.Scale(Normalized(db) * BlobFactor(db, seed), radii);
            Vector3 c = center + Vector3.Scale(Normalized(dc) * BlobFactor(dc, seed), radii);
            _mistVerts[vi] = a;
            _mistVerts[vi + 1] = b;
            _mistVerts[vi + 2] = c;
            return vi + 3;
        }

        private static Vector3 Normalized(Vector3 d)
        {
            float m = Mathf.Sqrt((d.x * d.x) + (d.y * d.y) + (d.z * d.z));
            return m > 1e-5f ? new Vector3(d.x / m, d.y / m, d.z / m) : Vector3.up;
        }

        private static float BlobFactor(Vector3 d, float seed)
        {
            Vector3 n = d.normalized;
            return 1f + (0.17f * Mathf.Sin((n.x * 3.3f) + seed)) + (0.14f * Mathf.Sin((n.y * 4.1f) + (seed * 1.7f))) + (0.12f * Mathf.Sin((n.z * 3.7f) + (seed * 2.3f)));
        }

        private static void AddRoadPost(MeshBuilder mb, Vector3 basePos, int index)
        {
            const float height = 1.15f;
            const float radius = 0.09f;
            const int sides = 4;
            float yaw = index * 0.8f;
            Vector3 top = basePos + (Vector3.up * height);
            Vector3 axis = basePos + (Vector3.up * (height * 0.5f));
            for (int i = 0; i < sides; i++)
            {
                float a0 = yaw + (i * Mathf.PI * 2f / sides);
                float a1 = yaw + ((i + 1) * Mathf.PI * 2f / sides);
                Vector3 b0 = basePos + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 b1 = basePos + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 t0 = top + new Vector3(Mathf.Cos(a0) * radius * 0.7f, 0f, Mathf.Sin(a0) * radius * 0.7f);
                Vector3 t1 = top + new Vector3(Mathf.Cos(a1) * radius * 0.7f, 0f, Mathf.Sin(a1) * radius * 0.7f);
                Vector3 mid = (b0 + b1 + t0 + t1) * 0.25f;
                mb.Quad(MatTrunk, b0, b1, t1, t0, mid - axis);
                Vector3 apex = top + (Vector3.up * 0.16f);
                Vector3 capMid = (t0 + t1 + apex) / 3f;
                mb.Tri(MatTrunk, t0, t1, apex, capMid - (top - (Vector3.up * 0.5f)));
            }
        }

        // ------------------------------------------------------------------ Trees

        private void BuildTrees(Transform parent)
        {
            var mb = new MeshBuilder();
            var rng = new System.Random(90210);
            // Every accepted tree records its footprint here, so no two trees ever grow into each other
            // (feedback 18.12.2026: «есть деревья, которые входят друг в друга — это месиво»).
            var spots = new List<Vector3>();

            // 1) Near forest belt just outside the play walls (gives the meadow a real edge instead of a bare plateau).
            int placed = 0;
            placed += ScatterTrees(mb, rng, placed, 360, 5.5f, 46f, 0.52f, spots);
            // 2) Rolling hills, forested slopes and mountain feet across the valley.
            placed += ScatterTrees(mb, rng, placed, 720, 46f, 300f, 0.42f, spots);
            // 3) Dense conifer skirts around each massif base.
            placed += ScatterAroundMassifs(mb, rng, placed, 16, spots);
            // 4) A tree alley along the continuation road (keeps the road readable and leads the eye into the distance).
            placed += AddRoadsideTrees(mb, rng, placed, spots);

            mb.Build("BackdropTrees", parent, _materials, out _);
        }

        private int ScatterTrees(MeshBuilder mb, System.Random rng, int startIndex, int count, float minOutside, float maxOutside, float spacingChance, List<Vector3> spots)
        {
            int placed = 0;
            int attempts = 0;
            int maxAttempts = count * 40;
            while (placed < count && attempts < maxAttempts)
            {
                attempts++;
                float x = -260f + ((float)rng.NextDouble() * 520f);
                float z = -250f + ((float)rng.NextDouble() * 560f);
                float bx = Mathf.Max(0f, Mathf.Max(PlayMinX - x, x - PlayMaxX));
                float bz = Mathf.Max(0f, Mathf.Max(PlayMinZ - z, z - PlayMaxZ));
                float d = Mathf.Sqrt((bx * bx) + (bz * bz));
                if (d < minOutside || d >= maxOutside)
                {
                    continue;
                }

                if (!IsTreeSpot(x, z, out float y, out bool insideValley, out bool inFootprint))
                {
                    continue;
                }

                // Clustered groves with open clearings: noise drives acceptance probability.
                float grove = ValueNoise((x * 0.032f) + 7.1f, (z * 0.032f) + 3.7f);
                if (rng.NextDouble() > spacingChance + (0.62f * grove))
                {
                    continue;
                }

                if (AddTree(mb, rng, x, y, z, d < 60f, grove, spots))
                {
                    placed++;
                }
            }

            return placed;
        }

        private int ScatterAroundMassifs(MeshBuilder mb, System.Random rng, int startIndex, int perMassif, List<Vector3> spots)
        {
            int placed = 0;
            for (int mi = 0; mi < Massifs.Length; mi++)
            {
                Massif m = Massifs[mi];
                for (int n = 0; n < perMassif; n++)
                {
                    float th = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float t = 1.015f + ((float)rng.NextDouble() * 0.17f);
                    float rad = t * m.R * (1f + (0.17f * Mathf.Sin((3f * th) + (m.Seed * 0.37f))) + (0.10f * Mathf.Sin((5f * th) + (m.Seed * 0.61f))));
                    float x = m.X + (Mathf.Cos(th) * rad);
                    float z = m.Z + (Mathf.Sin(th) * rad);
                    if (x < TerrainMinX + 8f || x > TerrainMaxX - 8f || z < TerrainMinZ + 8f || z > TerrainMaxZ - 8f)
                    {
                        continue;
                    }

                    if (!IsTreeSpot(x, z, out float y, out _, out bool inFootprint) || inFootprint)
                    {
                        continue;
                    }

                    if (AddTree(mb, rng, x, y, z, false, 0.5f, spots))
                    {
                        placed++;
                    }
                }
            }

            return placed;
        }

        private int AddRoadsideTrees(MeshBuilder mb, System.Random rng, int startIndex, List<Vector3> spots)
        {
            Vector2[] road = RoadMap.Samples;
            int placed = 0;
            for (int i = 16; i < road.Length - 6; i += 3)
            {
                Vector2 tan = (road[Mathf.Min(road.Length - 1, i + 2)] - road[Mathf.Max(0, i - 2)]).normalized;
                Vector2 side = new Vector2(-tan.y, tan.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (rng.NextDouble() < 0.28) continue;
                    float offset = RoadMap.HalfWidthAtSample(i) + 6.0f + ((float)rng.NextDouble() * 5.5f);
                    float x = road[i].x + (side.x * offset * s) + ((float)rng.NextDouble() - 0.5f) * 2.4f;
                    float z = road[i].y + (side.y * offset * s) + ((float)rng.NextDouble() - 0.5f) * 2.4f;
                    if (x < TerrainMinX + 8f || x > TerrainMaxX - 8f || z < TerrainMinZ + 8f || z > TerrainMaxZ - 8f)
                    {
                        continue;
                    }

                    if (!IsTreeSpot(x, z, out float y, out _, out bool inFootprint) || inFootprint)
                    {
                        continue;
                    }

                    if (AddTree(mb, rng, x, y, z, false, 0.45f, spots))
                    {
                        placed++;
                    }
                }
            }

            return placed;
        }

        private bool IsTreeSpot(float x, float z, out float y, out bool insideValley, out bool inFootprint)
        {
            y = TerrainHeight(x, z);
            // No tree may stand in or right at the water (feedback 18.12.2026: «вода выше деревьев, деревья в воде»):
            // the whole carved river/lake/pool valley plus a bank margin is off-limits, and the bank must rise at
            // least 0.9 m above the water surface.
            insideValley = ValleyFactor(x, z) > 0.002f;
            inFootprint = false;

            // Background forest stays completely clear of the yard loop road, the hillock island inside it and the
            // country-road start behind the hillock (feedback 17.12.2026: trees/grass were growing out of the asphalt).
            if (x > -16f && x < 16f && z > -65f && z < -23.5f)
            {
                inFootprint = true;
                return false;
            }

            if (y < WaterLevel + 0.9f || insideValley || IsWaterAt(x, z, 2.0f))
            {
                return false;
            }

            if (RoadMap.Distance(x, z) < 11.5f)
            {
                return false;
            }

            // Skip steep banks / cliff faces (compare heights a couple of metres away).
            float sx = Mathf.Abs(TerrainHeight(x + 2.2f, z) - y) + Mathf.Abs(TerrainHeight(x, z + 2.2f) - y);
            if (sx > 2.6f)
            {
                return false;
            }

            for (int i = 0; i < Massifs.Length; i++)
            {
                Massif m = Massifs[i];
                float dx = x - m.X;
                float dz = z - m.Z;
                if ((dx * dx) + (dz * dz) < (m.R * 0.95f) * (m.R * 0.95f))
                {
                    inFootprint = true;
                    return false;
                }
            }

            float cdx = x - CliffCenter.x;
            float cdz = z - CliffCenter.y;
            if ((cdx * cdx) + (cdz * cdz) < (CliffRadius * 1.08f) * (CliffRadius * 1.08f))
            {
                inFootprint = true;
                return false;
            }

            return true;
        }

        private bool AddTree(MeshBuilder mb, System.Random rng, float x, float terrainY, float z, bool near, float grove, List<Vector3> spots)
        {
            float height = near ? Mathf.Lerp(6.8f, 14.5f, (float)rng.NextDouble()) : Mathf.Lerp(6.0f, 15.0f, (float)rng.NextDouble());
            // Reject a candidate that would grow into an already placed tree (crowns must not merge into a mess).
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 other = spots[i];
                float dx = other.x - x;
                float dz = other.y - z;
                float minDist = Mathf.Max(3.6f, (height + other.z) * 0.30f);
                if ((dx * dx) + (dz * dz) < minDist * minDist)
                {
                    return false;
                }
            }

            float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
            float roll = (float)rng.NextDouble();
            double kindRoll = rng.NextDouble();
            bool conifer = kindRoll < (0.36f + (0.30f * Mathf.Clamp01((terrainY - 3f) / 10f))) || grove > 0.62f;
            var basePos = new Vector3(x, terrainY - 0.35f, z);

            if (conifer)
            {
                AddConifer(mb, basePos, height, yaw, rng);
            }
            else if (roll < 0.20)
            {
                AddAutumnTree(mb, basePos, height, yaw, rng);
            }
            else
            {
                AddBroadleaf(mb, basePos, height, yaw, rng);
            }

            spots.Add(new Vector3(x, z, height));
            return true;
        }

        private static void AddTrunk(MeshBuilder mb, Vector3 baseCenter, float height, float radius, float yaw)
        {
            const int sides = 5;
            float topRadius = radius * 0.62f;
            Vector3 top = baseCenter + (Vector3.up * height);
            Vector3 axis = baseCenter + (Vector3.up * (height * 0.5f));
            for (int i = 0; i < sides; i++)
            {
                float a0 = yaw + (i * Mathf.PI * 2f / sides);
                float a1 = yaw + ((i + 1) * Mathf.PI * 2f / sides);
                Vector3 b0 = baseCenter + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 b1 = baseCenter + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 t0 = top + new Vector3(Mathf.Cos(a0) * topRadius, 0f, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = top + new Vector3(Mathf.Cos(a1) * topRadius, 0f, Mathf.Sin(a1) * topRadius);
                Vector3 mid = (b0 + b1 + t0 + t1) * 0.25f;
                mb.Quad(MatTrunk, b0, b1, t1, t0, mid - axis);
            }
        }

        private static void AddCone(MeshBuilder mb, int sub, Vector3 baseCenter, float radius, float height, int sides, float angleOffset)
        {
            Vector3 apex = baseCenter + (Vector3.up * height);
            Vector3 axis = baseCenter + (Vector3.up * (height * 0.35f));
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= sides; i++)
            {
                float a = angleOffset + ((i % sides) * Mathf.PI * 2f / sides);
                Vector3 p = baseCenter + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                if (i > 0)
                {
                    Vector3 c = (prev + p + apex) / 3f;
                    mb.Tri(sub, prev, p, apex, c - axis);
                    Vector3 cb = (prev + p + baseCenter) / 3f;
                    mb.Tri(sub, prev, p, baseCenter, cb - (baseCenter + (Vector3.up * 0.6f)));
                }

                prev = p;
            }
        }

        private static void AddConifer(MeshBuilder mb, Vector3 basePos, float height, float yaw, System.Random rng)
        {
            float r0 = (0.022f * height) + 0.16f;
            AddTrunk(mb, basePos, height * 0.45f, r0, yaw);
            float start = 0.20f + ((float)rng.NextDouble() * 0.05f);
            float[] tiers = { 0f, 0.26f, 0.50f };
            for (int i = 0; i < tiers.Length; i++)
            {
                float y = basePos.y + (height * (start + (tiers[i] * 0.62f)));
                float rad = height * (0.30f - (i * 0.075f)) * (0.92f + ((float)rng.NextDouble() * 0.16f));
                float h = height * (0.44f - (i * 0.045f));
                AddCone(mb, MatFoliageDark, new Vector3(basePos.x, y, basePos.z), rad, h, 7, yaw + (i * 0.9f));
            }
        }

        private static void AddBroadleaf(MeshBuilder mb, Vector3 basePos, float height, float yaw, System.Random rng)
        {
            float r0 = (0.028f * height) + 0.16f;
            float trunkH = height * 0.52f;
            AddTrunk(mb, basePos, trunkH, r0, yaw);
            Vector3 crown = basePos + (Vector3.up * (height * 0.70f));
            float leaf = height * 0.27f;
            float seed = (float)rng.NextDouble() * 40f;
            // Main crown + two offset side puffs for a fuller, more detailed silhouette than a single ball.
            AddBlob(mb, MatFoliageLight, crown, new Vector3(leaf * 1.06f, leaf * 0.90f, leaf * 1.0f), seed);
            float ang = yaw;
            AddBlob(mb, MatFoliageLight, crown + new Vector3(Mathf.Cos(ang) * leaf * 0.62f, height * 0.08f, Mathf.Sin(ang) * leaf * 0.62f), new Vector3(leaf * 0.70f, leaf * 0.62f, leaf * 0.68f), seed + 3.1f);
            AddBlob(mb, MatFoliageDark, crown + new Vector3(Mathf.Cos(ang + 2.4f) * leaf * 0.58f, height * 0.04f, Mathf.Sin(ang + 2.4f) * leaf * 0.58f), new Vector3(leaf * 0.66f, leaf * 0.60f, leaf * 0.70f), seed + 6.3f);
        }

        private static void AddAutumnTree(MeshBuilder mb, Vector3 basePos, float height, float yaw, System.Random rng)
        {
            float trunkH = height * 0.54f;
            AddTrunk(mb, basePos, trunkH, (0.03f * height) + 0.13f, yaw);
            Vector3 crown = basePos + (Vector3.up * (height * 0.72f));
            float leaf = height * 0.245f;
            float seed = (float)rng.NextDouble() * 40f;
            AddBlob(mb, MatFoliageFall, crown, new Vector3(leaf * 1.0f, leaf * 0.88f, leaf * 1.0f), seed);
            float ang = yaw + 1.2f;
            AddBlob(mb, MatFoliageFall, crown + new Vector3(Mathf.Cos(ang) * leaf * 0.6f, height * 0.07f, Mathf.Sin(ang) * leaf * 0.6f), new Vector3(leaf * 0.68f, leaf * 0.6f, leaf * 0.68f), seed + 2.7f);
            AddBlob(mb, MatFoliageLight, crown + new Vector3(Mathf.Cos(ang + 2.5f) * leaf * 0.5f, -height * 0.03f, Mathf.Sin(ang + 2.5f) * leaf * 0.5f), new Vector3(leaf * 0.58f, leaf * 0.52f, leaf * 0.6f), seed + 5.9f);
        }

        // ------------------------------------------------------------------ Blob helper (jittered low-poly sphere)

        private static void AddBlob(MeshBuilder mb, int sub, Vector3 center, Vector3 radii, float seed)
        {
            for (int f = 0; f < IcoFaces.Length; f += 3)
            {
                AddBlobTri(mb, sub, center, radii, seed, Ico[IcoFaces[f]], Ico[IcoFaces[f + 1]], Ico[IcoFaces[f + 2]]);
            }
        }

        private static void AddBlobTri(MeshBuilder mb, int sub, Vector3 center, Vector3 radii, float seed, Vector3 da, Vector3 db, Vector3 dc)
        {
            Vector3 a = BlobPoint(center, radii, seed, da);
            Vector3 b = BlobPoint(center, radii, seed, db);
            Vector3 c = BlobPoint(center, radii, seed, dc);
            Vector3 toward = ((a + b + c) / 3f) - center;
            mb.Tri(sub, a, b, c, toward);
        }

        private static Vector3 BlobPoint(Vector3 center, Vector3 radii, float seed, Vector3 d)
        {
            d.Normalize();
            float k = 1f + (0.09f * Mathf.Sin((d.x * 3.3f) + seed)) + (0.08f * Mathf.Sin((d.y * 4.1f) + (seed * 1.7f))) + (0.07f * Mathf.Sin((d.z * 3.7f) + (seed * 2.3f)));
            return center + new Vector3(d.x * radii.x * k, d.y * radii.y * k, d.z * radii.z * k);
        }

        // ------------------------------------------------------------------ Backdrop grass (everywhere outside the walls)

        /// <summary>
        /// Grass tufts cover the whole valley floor, hills and road verges outside the playable walls as well
        /// (feedback 18.12.2026: «траву хочу, чтобы везде была, а не только в той местности, где я могу уходить»).
        /// ~7200 low-poly tufts (3-4 double-sided blades each) up to ~105 m around the camp, at their true terrain
        /// height, never on roads, water, beaches, steep cliffs or inside hills/massifs.
        /// </summary>
        private void BuildBackdropGrass(Transform parent)
        {
            var mb = new MeshBuilder();
            var rng = new System.Random(7717);
            int placed = 0;
            int attempts = 0;
            const int target = 10500;
            int maxAttempts = 64000;
            while (placed < target && attempts < maxAttempts)
            {
                attempts++;
                float x = -160f + ((float)rng.NextDouble() * 320f);
                float z = -170f + ((float)rng.NextDouble() * 335f);
                float bx = Mathf.Max(0f, Mathf.Max(PlayMinX - x, x - PlayMaxX));
                float bz = Mathf.Max(0f, Mathf.Max(PlayMinZ - z, z - PlayMaxZ));
                float d = Mathf.Sqrt((bx * bx) + (bz * bz));
                if (d < 1.8f)
                {
                    continue;
                }

                // Yard bowl / loop road / country road stay clean asphalt and lawn without tufts on the tarmac.
                if (x > -16f && x < 16f && z > -65f && z < -23.5f)
                {
                    continue;
                }

                if (RoadMap.Distance(x, z) < 6.6f)
                {
                    continue;
                }

                float density = d < 38f ? 0.98f : (d < 85f ? 0.64f : (d < 130f ? 0.36f : 0.24f));
                if (rng.NextDouble() > density)
                {
                    continue;
                }

                float y = TerrainHeight(x, z);
                if (y < WaterLevel + 0.28f)
                {
                    continue;
                }

                if (ValleyFactor(x, z) > 0.002f || IsWaterAt(x, z, 0.7f))
                {
                    continue;
                }

                bool blocked = false;
                for (int i = 0; i < Massifs.Length; i++)
                {
                    Massif m = Massifs[i];
                    float dx = x - m.X;
                    float dz = z - m.Z;
                    if ((dx * dx) + (dz * dz) < (m.R * 0.93f) * (m.R * 0.93f))
                    {
                        blocked = true;
                        break;
                    }
                }

                if (blocked)
                {
                    continue;
                }

                float cdx = x - CliffCenter.x;
                float cdz = z - CliffCenter.y;
                if ((cdx * cdx) + (cdz * cdz) < (CliffRadius * 1.0f) * (CliffRadius * 1.0f))
                {
                    continue;
                }

                // Skip steep banks/cliffs (blades would float over the coarse terrain facets).
                float sx = Mathf.Abs(TerrainHeight(x + 2f, z) - y) + Mathf.Abs(TerrainHeight(x, z + 2f) - y);
                if (sx > 1.9f)
                {
                    continue;
                }

                float tuftH = 0.30f + ((float)rng.NextDouble() * 0.34f) + (d > 55f ? 0.12f : 0f) + (d > 120f ? 0.10f : 0f);
                int blades = 3 + rng.Next(2);
                bool light = ValueNoise((x * 0.05f) + 13.1f, (z * 0.05f) + 7.7f) > 0.42f;
                for (int b = 0; b < blades; b++)
                {
                    bool useLight = (b == 0) ? light : (rng.NextDouble() < 0.62 ? light : !light);
                    int mat = useLight ? MatGrass : MatGrassDark;
                    float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float h = tuftH * (0.65f + ((float)rng.NextDouble() * 0.55f));
                    float w = 0.095f + ((float)rng.NextDouble() * 0.07f);
                    float lean = 0.03f + ((float)rng.NextDouble() * 0.15f);
                    float ox = ((float)rng.NextDouble() - 0.5f) * 0.26f;
                    float oz = ((float)rng.NextDouble() - 0.5f) * 0.26f;
                    AddGrassBlade(mb, mat, new Vector3(x + ox, y - 0.10f, z + oz), yaw, w, h, lean);
                }

                // Wildflowers everywhere outside the walls too (feedback 18.12.2026: flowers and vegetation vanished
                // beyond the reachable area). Colour clusters follow low-frequency noise, like the playable meadow's.
                if (rng.NextDouble() < 0.17)
                {
                    float cluster = ValueNoise((x * 0.07f) + 61.2f, (z * 0.07f) + 13.7f);
                    if (cluster > 0.46f)
                    {
                        float kindNoise = ValueNoise((x * 0.045f) + 5.3f, (z * 0.045f) + 44.2f);
                        int petalMat = kindNoise < 0.40f ? MatFlowerYellow : (kindNoise < 0.68f ? MatFlowerWhite : (kindNoise < 0.87f ? MatFlowerPurple : MatFlowerRed));
                        float stemH = 0.26f + ((float)rng.NextDouble() * 0.24f) + (d > 60f ? 0.10f : 0f);
                        float petalLen = 0.11f + ((float)rng.NextDouble() * 0.07f) + (d > 60f ? 0.045f : 0f);
                        float fyaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float fox = ((float)rng.NextDouble() - 0.5f) * 0.6f;
                        float foz = ((float)rng.NextDouble() - 0.5f) * 0.6f;
                        AddBackdropFlower(mb, new Vector3(x + fox, y - 0.04f, z + foz), fyaw, stemH, petalMat, petalLen);
                    }
                }

                placed++;
            }

            // Low bushes / shrubs scattered over the backdrop meadows and hills (more lush vegetation everywhere).
            int bushes = 0;
            int bushAttempts = 0;
            const int targetBushes = 420;
            while (bushes < targetBushes && bushAttempts < 18000)
            {
                bushAttempts++;
                float x = -140f + ((float)rng.NextDouble() * 280f);
                float z = -150f + ((float)rng.NextDouble() * 290f);
                float bx = Mathf.Max(0f, Mathf.Max(PlayMinX - x, x - PlayMaxX));
                float bz = Mathf.Max(0f, Mathf.Max(PlayMinZ - z, z - PlayMaxZ));
                float d = Mathf.Sqrt((bx * bx) + (bz * bz));
                if (d < 2.0f)
                {
                    continue;
                }

                if (x > -16f && x < 16f && z > -65f && z < -23.5f)
                {
                    continue;
                }

                if (RoadMap.Distance(x, z) < 7.0f)
                {
                    continue;
                }

                float density = d < 55f ? 0.9f : (d < 100f ? 0.55f : 0.32f);
                if (rng.NextDouble() > density)
                {
                    continue;
                }

                float y = TerrainHeight(x, z);
                if (y < WaterLevel + 0.35f || ValleyFactor(x, z) > 0.002f || IsWaterAt(x, z, 0.9f))
                {
                    continue;
                }

                bool blocked = false;
                for (int i = 0; i < Massifs.Length; i++)
                {
                    Massif m = Massifs[i];
                    float dx = x - m.X;
                    float dz = z - m.Z;
                    if ((dx * dx) + (dz * dz) < (m.R * 0.93f) * (m.R * 0.93f))
                    {
                        blocked = true;
                        break;
                    }
                }

                if (blocked)
                {
                    continue;
                }

                float cdx = x - CliffCenter.x;
                float cdz = z - CliffCenter.y;
                if ((cdx * cdx) + (cdz * cdz) < (CliffRadius * 1.0f) * (CliffRadius * 1.0f))
                {
                    continue;
                }

                float sx = Mathf.Abs(TerrainHeight(x + 2f, z) - y) + Mathf.Abs(TerrainHeight(x, z + 2f) - y);
                if (sx > 2.2f)
                {
                    continue;
                }

                int kind = rng.Next(100);
                int mainMat = kind < 40 ? MatFoliageDark : (kind < 86 ? MatFoliageLight : MatFoliageFall);
                int accentMat = kind < 70 ? MatFoliageLight : MatFoliageDark;
                float r = 0.48f + ((float)rng.NextDouble() * 0.62f) + (d > 70f ? 0.18f : 0f);
                int puffs = 2 + rng.Next(2);
                for (int p = 0; p < puffs; p++)
                {
                    float ang = (p * 2.1f) + ((float)rng.NextDouble() * 1.5f);
                    float off = p == 0 ? 0f : r * 0.52f;
                    var c = new Vector3(x + (Mathf.Cos(ang) * off), y + (r * 0.52f) + (p * 0.12f), z + (Mathf.Sin(ang) * off));
                    float rr = r * (p == 0 ? 0.95f : 0.68f);
                    AddBlob(mb, p == 0 ? mainMat : accentMat, c, new Vector3(rr, rr * 0.74f, rr), 31f + (bushes * 1.7f) + p);
                }

                bushes++;
            }

            if (mb.HasGeometry)
            {
                mb.Build("BackdropGrass", parent, _materials, out _);
            }
        }

        private static void AddBackdropFlower(MeshBuilder mb, Vector3 basePos, float yaw, float stemHeight, int petalMat, float petalLen)
        {
            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 facing = new Vector3(-side.z, 0f, side.x);
            Vector3 b0 = basePos - (side * 0.022f);
            Vector3 b1 = basePos + (side * 0.022f);
            Vector3 top = basePos + (Vector3.up * stemHeight);
            mb.Tri(MatGrassDark, b0, b1, top, facing);
            mb.Tri(MatGrassDark, b0, top, b1, -facing);

            Vector3 center = top + (Vector3.up * 0.014f);
            for (int p = 0; p < 4; p++)
            {
                float ang = yaw + (p * Mathf.PI * 0.5f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                Vector3 tip = center + (dir * petalLen) + (Vector3.up * 0.014f);
                Vector3 left = center + (dir * petalLen * 0.5f) + (perp * petalLen * 0.38f);
                Vector3 right = center + (dir * petalLen * 0.5f) - (perp * petalLen * 0.38f);
                mb.Tri(petalMat, center, left, tip, Vector3.up);
                mb.Tri(petalMat, center, tip, right, Vector3.up);
            }
        }

        private static void AddGrassBlade(MeshBuilder mb, int mat, Vector3 basePos, float yaw, float width, float height, float lean)
        {
            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 facing = new Vector3(-side.z, 0f, side.x);
            Vector3 b0 = basePos - (side * (width * 0.5f));
            Vector3 b1 = basePos + (side * (width * 0.5f));
            Vector3 tip = basePos + (Vector3.up * height) + (facing * lean);
            mb.Tri(mat, b0, b1, tip, facing);
            mb.Tri(mat, b0, tip, b1, -facing);
        }

        // ------------------------------------------------------------------ Clouds

        private void BuildClouds(Transform parent)
        {
            var mb = new MeshBuilder();
            var rng = new System.Random(5150);
            for (int c = 0; c < 16; c++)
            {
                float ang = ((float)c / 16f) * Mathf.PI * 2f + ((float)rng.NextDouble() * 0.3f);
                float radius = 85f + ((float)rng.NextDouble() * 160f);
                float cx = Mathf.Cos(ang) * radius;
                float cz = 8f + (Mathf.Sin(ang) * radius);
                float cy = 66f + ((float)rng.NextDouble() * 34f);
                int puffs = 4 + rng.Next(3);
                for (int p = 0; p < puffs; p++)
                {
                    float ox = ((float)rng.NextDouble() - 0.5f) * 22f;
                    float oz = ((float)rng.NextDouble() - 0.5f) * 11f;
                    float oy = ((float)rng.NextDouble() - 0.5f) * 3f;
                    float rx = 7f + ((float)rng.NextDouble() * 8f);
                    float ry = 3.2f + ((float)rng.NextDouble() * 2.2f);
                    float rz = 5.5f + ((float)rng.NextDouble() * 5f);
                    AddBlob(mb, MatCloud, new Vector3(cx + ox, cy + oy, cz + oz), new Vector3(rx, ry, rz), (c * 3.7f) + p);
                }
            }

            GameObject clouds = mb.Build("Clouds", parent, _materials, out _, false);
            _cloudRenderer = clouds.GetComponent<MeshRenderer>();
            _cloudsRoot = clouds.transform;
        }

        /// <summary>Weather hook: tints the backdrop clouds (white on a clear day, slate grey in rain and storms).</summary>
        public void SetCloudTint(Color color)
        {
            if (_cloudRenderer == null)
            {
                return;
            }

            if (_cloudMpb == null)
            {
                _cloudMpb = new MaterialPropertyBlock();
            }

            _cloudMpb.SetColor("_BaseColor", color);
            _cloudMpb.SetColor("_Color", color);
            _cloudRenderer.SetPropertyBlock(_cloudMpb);
        }

        // ------------------------------------------------------------------ Runtime animation

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_cloudsRoot != null)
            {
                // Very slow drift: the sky is alive without being distracting.
                _cloudsRoot.Rotate(0f, 0.55f * dt, 0f, Space.World);
            }

            UpdateWater(dt);
            UpdateFlow(dt);
            UpdateMist(dt);
        }
    }
}
