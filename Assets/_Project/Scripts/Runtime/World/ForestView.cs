using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoldTon.World
{
    public enum TreeSpecies
    {
        OakGreen = 0,
        OakAutumn = 1,
        Birch = 2,
        Spruce = 3,
        Poplar = 4,
        BigOak = 5
    }

    [Serializable]
    public struct TreeSpec
    {
        public Vector3 Position;
        public float Height;
        public float YawDeg;
        public int Species;
    }

    /// <summary>
    /// Detailed low-poly trees inside the playable area (feedback 17.12.2026: «у самих деревьев не увеличил полигоны,
    /// не сделал чуть детальнее»). Instead of a handful of coarse blobs each tree now has a two-stage tapered trunk with
    /// root flares, visible limbs, and a crown built from many jittered low-poly leaf puffs (oak / autumn oak / big oak /
    /// birch / poplar) or five layered 12-sided drooping bough tiers (spruce) — roughly 2–4× the triangles of the old
    /// Kenney trees, with much richer silhouettes. Still flat-shaded low-poly, combined into 4 quadrant meshes that
    /// cast real shadows. Trunk colliders stay separate objects created by the scene builder.
    /// </summary>
    public sealed class ForestView : MonoBehaviour
    {
        private const int MatTrunk = 0;
        private const int MatBirch = 1;
        private const int MatLeafGreen = 2;
        private const int MatLeafDark = 3;
        private const int MatLeafLight = 4;
        private const int MatLeafFall = 5;
        private const int MatLeafGold = 6;
        private const int MaterialCount = 7;

        [SerializeField] private Material[] _materials = new Material[MaterialCount];
        [SerializeField] private TreeSpec[] _specs = new TreeSpec[0];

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

        // Icosahedron leaf puffs (12 corners, 20 faces): rounder, softer crowns than diamond-like octahedra
        // (feedback 18.12.2026: «деревья какие-то треугольные получаются»).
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

        private bool _built;

        public int TreeCount => _specs != null ? _specs.Length : 0;

        public void Configure(Material[] materials, TreeSpec[] specs)
        {
            _materials = materials;
            _specs = specs ?? new TreeSpec[0];
        }

        private void Awake()
        {
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_built || _specs == null || _specs.Length == 0 || _materials == null || _materials.Length < MaterialCount || _materials[0] == null)
            {
                return;
            }

            _built = true;
            var builders = new MeshBuilder[4];
            for (int i = 0; i < 4; i++) builders[i] = new MeshBuilder();
            for (int i = 0; i < _specs.Length; i++)
            {
                TreeSpec spec = _specs[i];
                int quadrant = (spec.Position.x >= 0f ? 1 : 0) + (spec.Position.z >= 0f ? 2 : 0);
                BuildTree(builders[quadrant], spec, 101f + (i * 37.3f));
            }

            for (int q = 0; q < 4; q++)
            {
                if (builders[q].HasGeometry)
                {
                    builders[q].Build("NearForest_" + q, transform, _materials, out _);
                }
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

            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normalHint)
            {
                Tri(sub, a, b, c, normalHint);
                Tri(sub, a, c, d, normalHint);
            }

            public GameObject Build(string name, Transform parent, Material[] mats, out Mesh mesh)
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
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                return go;
            }
        }

        // ------------------------------------------------------------------ Tree species

        private static void BuildTree(MeshBuilder mb, TreeSpec spec, float seed)
        {
            Vector3 basePos = spec.Position;
            float height = Mathf.Max(2.5f, spec.Height);
            float yaw = spec.YawDeg * Mathf.Deg2Rad;
            switch ((TreeSpecies)spec.Species)
            {
                case TreeSpecies.OakAutumn:
                    AddAutumn(mb, basePos, height, yaw, seed, false);
                    break;
                case TreeSpecies.Birch:
                    BuildBirch(mb, basePos, height, yaw, seed);
                    break;
                case TreeSpecies.Spruce:
                    BuildSpruce(mb, basePos, height, yaw, seed);
                    break;
                case TreeSpecies.Poplar:
                    BuildPoplar(mb, basePos, height, yaw, seed);
                    break;
                case TreeSpecies.BigOak:
                    AddBroadleaf(mb, basePos, height, yaw, seed, 0.34f, 0.36f, true);
                    break;
                default:
                    AddBroadleaf(mb, basePos, height, yaw, seed, 0.40f, 0.30f, false);
                    break;
            }
        }

        private static Vector3 Radial(float angle)
        {
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        private static void AddTaperedPrism(MeshBuilder mb, int mat, Vector3 a, Vector3 b, float ra, float rb, int sides, float yaw)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Vector3.up);
            if (u.sqrMagnitude < 0.01f) u = Vector3.right;
            u.Normalize();
            Vector3 v = Vector3.Cross(axis, u).normalized;
            Vector3 midAxis = (a + b) * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = yaw + (i * Mathf.PI * 2f / sides);
                float a1 = yaw + ((i + 1) * Mathf.PI * 2f / sides);
                Vector3 d0 = (u * Mathf.Cos(a0)) + (v * Mathf.Sin(a0));
                Vector3 d1 = (u * Mathf.Cos(a1)) + (v * Mathf.Sin(a1));
                Vector3 p0 = a + (d0 * ra);
                Vector3 p1 = a + (d1 * ra);
                Vector3 q0 = b + (d0 * rb);
                Vector3 q1 = b + (d1 * rb);
                Vector3 mid = (p0 + p1 + q0 + q1) * 0.25f;
                mb.Quad(mat, p0, p1, q1, q0, mid - midAxis);
            }
        }

        private static void AddRootFlares(MeshBuilder mb, Vector3 basePos, float radius, float yaw, int count)
        {
            for (int k = 0; k < count; k++)
            {
                float ang = yaw + (k * Mathf.PI * 2f / count) + 0.3f;
                Vector3 dir = Radial(ang);
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                Vector3 top = basePos + (dir * radius * 0.85f) + (Vector3.up * (radius * 1.9f));
                Vector3 footCenter = basePos + (dir * radius * 2.5f) + (Vector3.up * 0.05f);
                Vector3 footL = footCenter + (side * radius * 0.62f);
                Vector3 footR = footCenter - (side * radius * 0.62f);
                mb.Tri(MatTrunk, top, footL, footR, side);
                mb.Tri(MatTrunk, top, footR, footL, -side);
            }
        }

        private static void AddBroadleaf(MeshBuilder mb, Vector3 basePos, float height, float yaw, float seed, float trunkFrac, float crownFrac, bool big)
        {
            float r0 = (0.022f * height) + 0.12f;
            if (big) r0 *= 1.18f;
            float trunkH = height * trunkFrac;
            Vector3 lean = new Vector3(Mathf.Sin(seed * 1.7f), 0f, Mathf.Cos(seed * 2.3f)) * (height * 0.028f);
            Vector3 mid = basePos + (Vector3.up * (trunkH * 0.55f)) + (lean * 0.45f);
            Vector3 top = basePos + (Vector3.up * trunkH) + lean;
            AddTaperedPrism(mb, MatTrunk, basePos, mid, r0, r0 * 0.84f, 8, yaw);
            AddTaperedPrism(mb, MatTrunk, mid, top, r0 * 0.84f, r0 * 0.56f, 8, yaw + 0.3f);
            AddRootFlares(mb, basePos, r0, yaw, 5);

            // Visible limbs spreading from the upper trunk, each carrying a small leaf puff at its tip.
            int limbs = big ? 5 : 4;
            var limbEnds = new Vector3[limbs];
            float limbStartY = trunkH * 0.72f;
            for (int k = 0; k < limbs; k++)
            {
                float ang = yaw + (k * Mathf.PI * 2f / limbs) + 0.35f;
                Vector3 dir = Radial(ang);
                Vector3 start = basePos + (Vector3.up * (limbStartY + (k * height * 0.022f))) + (dir * r0 * 0.25f) + lean;
                Vector3 end = start + (dir * height * (0.17f + (0.03f * ((k + 1) % 2)))) + (Vector3.up * height * (0.15f + (0.02f * (k % 3))));
                AddTaperedPrism(mb, MatTrunk, start, end, r0 * 0.40f, r0 * 0.18f, 5, ang);
                limbEnds[k] = end;
            }

            float crownR = height * crownFrac;
            Vector3 crown = top + (Vector3.up * (height * 0.17f));
            int leafMain = MatLeafGreen;
            int leafAccent = MatLeafLight;
            int leafShade = MatLeafDark;
            // Main crown puff + a ring of puffs around it.
            AddBlob(mb, leafMain, crown + (Vector3.up * (height * 0.05f)), new Vector3(crownR * 0.98f, crownR * 0.80f, crownR * 0.98f), seed);
            int ring = big ? 8 : 7;
            for (int i = 0; i < ring; i++)
            {
                float ang = yaw + (i * Mathf.PI * 2f / ring) + 0.4f;
                Vector3 dir = Radial(ang);
                float rr = crownR * (0.62f + (0.07f * ((i * 3) % 2)));
                Vector3 c = crown + (dir * crownR * 0.60f) + (Vector3.up * (height * ((i % 2 == 0) ? 0.075f : -0.045f)));
                int mat = (i % 3 == 0) ? leafAccent : ((i % 3 == 1) ? leafMain : leafShade);
                AddBlob(mb, mat, c, new Vector3(rr, rr * 0.84f, rr), seed + (i * 1.37f));
            }

            // Top cap puff + branch-end puffs.
            AddBlob(mb, leafAccent, crown + (Vector3.up * (height * 0.145f)) + (Radial(yaw + 1f) * crownR * 0.18f), new Vector3(crownR * 0.58f, crownR * 0.52f, crownR * 0.58f), seed + 5.1f);
            for (int k = 0; k < limbs; k++)
            {
                float rr = crownR * 0.44f;
                int mat = (k % 2 == 0) ? leafAccent : leafMain;
                AddBlob(mb, mat, limbEnds[k] + (Vector3.up * rr * 0.35f), new Vector3(rr, rr * 0.82f, rr), seed + 9f + (k * 2.1f));
            }

            // Under-crown shade puffs fill the gap between trunk top and the crown.
            for (int i = 0; i < 2; i++)
            {
                float ang = yaw + (1.2f + (i * Mathf.PI));
                Vector3 c = crown + (Radial(ang) * crownR * 0.42f) - (Vector3.up * (height * 0.085f));
                float rr = crownR * 0.54f;
                AddBlob(mb, leafShade, c, new Vector3(rr, rr * 0.76f, rr), seed + 13f + i);
            }
        }

        private static void AddAutumn(MeshBuilder mb, Vector3 basePos, float height, float yaw, float seed, bool big)
        {
            float r0 = (0.022f * height) + 0.12f;
            float trunkH = height * 0.40f;
            Vector3 lean = new Vector3(Mathf.Sin(seed * 1.7f), 0f, Mathf.Cos(seed * 2.3f)) * (height * 0.028f);
            Vector3 mid = basePos + (Vector3.up * (trunkH * 0.55f)) + (lean * 0.45f);
            Vector3 top = basePos + (Vector3.up * trunkH) + lean;
            AddTaperedPrism(mb, MatTrunk, basePos, mid, r0, r0 * 0.84f, 8, yaw);
            AddTaperedPrism(mb, MatTrunk, mid, top, r0 * 0.84f, r0 * 0.56f, 8, yaw + 0.3f);
            AddRootFlares(mb, basePos, r0, yaw, 5);

            int limbs = big ? 5 : 4;
            var limbEnds = new Vector3[limbs];
            for (int k = 0; k < limbs; k++)
            {
                float ang = yaw + (k * Mathf.PI * 2f / limbs) + 0.35f;
                Vector3 dir = Radial(ang);
                Vector3 start = basePos + (Vector3.up * (trunkH * 0.72f + (k * height * 0.022f))) + (dir * r0 * 0.25f) + lean;
                Vector3 end = start + (dir * height * 0.19f) + (Vector3.up * height * 0.16f);
                AddTaperedPrism(mb, MatTrunk, start, end, r0 * 0.40f, r0 * 0.18f, 5, ang);
                limbEnds[k] = end;
            }

            float crownR = height * 0.31f;
            Vector3 crown = top + (Vector3.up * (height * 0.17f));
            AddBlob(mb, MatLeafFall, crown + (Vector3.up * (height * 0.05f)), new Vector3(crownR * 0.98f, crownR * 0.80f, crownR * 0.98f), seed);
            for (int i = 0; i < 7; i++)
            {
                float ang = yaw + (i * Mathf.PI * 2f / 7f) + 0.4f;
                Vector3 c = crown + (Radial(ang) * crownR * 0.60f) + (Vector3.up * (height * ((i % 2 == 0) ? 0.075f : -0.045f)));
                float rr = crownR * 0.66f;
                AddBlob(mb, (i % 3 == 0) ? MatLeafGold : MatLeafFall, c, new Vector3(rr, rr * 0.84f, rr), seed + (i * 1.37f));
            }

            AddBlob(mb, MatLeafGold, crown + (Vector3.up * (height * 0.145f)) + (Radial(yaw + 1f) * crownR * 0.18f), new Vector3(crownR * 0.58f, crownR * 0.52f, crownR * 0.58f), seed + 5.1f);
            for (int k = 0; k < limbs; k++)
            {
                float rr = crownR * 0.44f;
                AddBlob(mb, (k % 2 == 0) ? MatLeafGold : MatLeafFall, limbEnds[k] + (Vector3.up * rr * 0.35f), new Vector3(rr, rr * 0.82f, rr), seed + 9f + (k * 2.1f));
            }
        }

        private static void BuildBirch(MeshBuilder mb, Vector3 basePos, float height, float yaw, float seed)
        {
            float r0 = (0.014f * height) + 0.075f;
            float trunkH = height * 0.56f;
            Vector3 lean = new Vector3(Mathf.Sin(seed * 1.9f), 0f, Mathf.Cos(seed * 2.7f)) * (height * 0.035f);
            Vector3 mid = basePos + (Vector3.up * (trunkH * 0.5f)) + (lean * 0.35f);
            Vector3 top = basePos + (Vector3.up * trunkH) + lean;
            AddTaperedPrism(mb, MatBirch, basePos, mid, r0, r0 * 0.86f, 6, yaw);
            AddTaperedPrism(mb, MatBirch, mid, top, r0 * 0.86f, r0 * 0.52f, 6, yaw + 0.4f);
            AddRootFlares(mb, basePos, r0, yaw, 4);

            // Two slender limbs.
            for (int k = 0; k < 2; k++)
            {
                float ang = yaw + 1.4f + (k * 2.9f);
                Vector3 dir = Radial(ang);
                Vector3 start = basePos + (Vector3.up * (trunkH * 0.72f + (k * height * 0.04f))) + lean;
                Vector3 end = start + (dir * height * 0.17f) + (Vector3.up * height * 0.13f);
                AddTaperedPrism(mb, MatBirch, start, end, r0 * 0.42f, r0 * 0.16f, 5, ang);
            }

            float crownR = height * 0.24f;
            Vector3 crown = top + (Vector3.up * (height * 0.13f));
            AddBlob(mb, MatLeafLight, crown, new Vector3(crownR, crownR * 1.12f, crownR), seed);
            for (int i = 0; i < 6; i++)
            {
                float ang = yaw + (i * Mathf.PI * 2f / 6f) + 0.5f;
                float yy = height * (((i % 2) == 0) ? 0.075f : -0.055f);
                Vector3 c = crown + (Radial(ang) * crownR * 0.62f) + (Vector3.up * yy);
                float rr = crownR * 0.66f;
                AddBlob(mb, (i % 3 == 0) ? MatLeafGreen : MatLeafLight, c, new Vector3(rr, rr, rr), seed + 3f + (i * 1.4f));
            }

            AddBlob(mb, MatLeafLight, crown + (Vector3.up * (height * 0.16f)), new Vector3(crownR * 0.62f, crownR * 0.7f, crownR * 0.62f), seed + 7.3f);
        }

        private static void BuildPoplar(MeshBuilder mb, Vector3 basePos, float height, float yaw, float seed)
        {
            float r0 = (0.016f * height) + 0.08f;
            float trunkH = height * 0.30f;
            Vector3 lean = new Vector3(Mathf.Sin(seed * 2.1f), 0f, Mathf.Cos(seed * 1.3f)) * (height * 0.02f);
            Vector3 top = basePos + (Vector3.up * trunkH) + lean;
            AddTaperedPrism(mb, MatTrunk, basePos, top, r0, r0 * 0.6f, 7, yaw);
            AddRootFlares(mb, basePos, r0, yaw, 4);

            // Oval crown: seven overlapping round puffs forming a tall egg shape (poplar / cypress) with a soft
            // rounded top instead of a sharp pointed column.
            float maxR = (height * 0.135f) + 0.22f;
            bool golden = Mathf.Sin(seed * 3.1f) > -0.2f;
            int main = golden ? MatLeafGold : MatLeafGreen;
            int accent = MatLeafLight;
            int shade = golden ? MatLeafFall : MatLeafDark;
            for (int i = 0; i < 7; i++)
            {
                float f = i / 6f;
                float y = Mathf.Lerp(height * 0.27f, height * 0.90f, f);
                // Ellipse profile: narrow bottom, widest in the middle, small rounded cap on top.
                float profile = Mathf.Sin(Mathf.Lerp(0.30f, Mathf.PI - 0.28f, f));
                float rr = (maxR * profile) + 0.10f;
                Vector3 off = Radial(yaw + (i * 1.9f)) * (rr * 0.16f);
                int mat = (i % 2 == 0) ? main : shade;
                if (i == 2 || i == 4 || i == 6) mat = accent;
                AddBlob(mb, mat, basePos + (Vector3.up * y) + off + lean, new Vector3(rr, height * 0.115f, rr), seed + (i * 2.3f));
            }
        }

        private static void BuildSpruce(MeshBuilder mb, Vector3 basePos, float height, float yaw, float seed)
        {
            float r0 = (0.017f * height) + 0.05f;
            Vector3 lean = new Vector3(Mathf.Sin(seed * 1.4f), 0f, Mathf.Cos(seed * 2.1f)) * (height * 0.012f);
            Vector3 trunkTop = basePos + (Vector3.up * (height * 0.93f)) + lean;
            AddTaperedPrism(mb, MatTrunk, basePos, trunkTop, r0, r0 * 0.35f, 6, yaw);
            AddRootFlares(mb, basePos, r0, yaw, 4);

            // Five stacked bough tiers with jagged drooping skirts (12 sides, mid ring + skirt + underside cap).
            const int sides = 12;
            int tiers = 5;
            float startY = 0.16f;
            for (int t = 0; t < tiers; t++)
            {
                float f = t / (float)(tiers - 1);
                float baseY = startY + (t * 0.155f);
                float tierR = height * Mathf.Lerp(0.32f, 0.10f, f) * (0.94f + (0.12f * Mathf.Sin(seed + t * 1.7f)));
                float tierH = height * Mathf.Lerp(0.33f, 0.27f, f);
                Vector3 c0 = basePos + (Vector3.up * (baseY * height)) + (lean * (baseY + 0.2f));
                Vector3 apex = c0 + (Vector3.up * (tierH * height));
                float midY = c0.y + (tierH * height * 0.58f);
                Vector3 midC = new Vector3(c0.x, midY, c0.z);
                int mat = (t % 2 == 0) ? MatLeafDark : MatLeafGreen;
                if (t == tiers - 1) mat = MatLeafLight;
                Vector3 prevMid = Vector3.zero;
                Vector3 prevSkirt = Vector3.zero;
                for (int i = 0; i <= sides; i++)
                {
                    float ang = yaw + (t * 0.37f) + ((i % sides) * Mathf.PI * 2f / sides);
                    Vector3 dir = Radial(ang);
                    float midR = tierR * 0.56f;
                    Vector3 midP = midC + (dir * midR);
                    float skirtDrop = ((i % 2) == 0 ? -0.055f : 0.02f) * height * 0.33f;
                    Vector3 skirtP = c0 + (dir * tierR) + (Vector3.up * skirtDrop);
                    if (i > 0)
                    {
                        mb.Tri(mat, prevMid, midP, apex, ((prevMid + midP + apex) / 3f) - midC);
                        Vector3 qMid = (prevMid + midP + skirtP + prevSkirt) * 0.25f;
                        mb.Quad(mat, prevMid, midP, skirtP, prevSkirt, qMid - c0);
                        Vector3 qCap = (prevSkirt + skirtP + c0) / 3f;
                        mb.Tri(mat, prevSkirt, skirtP, c0, qCap - (c0 + (Vector3.up * 0.4f)));
                    }

                    prevMid = midP;
                    prevSkirt = skirtP;
                }
            }

            // Rounded crown cap instead of a spiky triangular tip.
            Vector3 tipCenter = basePos + (Vector3.up * (height * 0.955f)) + lean;
            float tipR = Mathf.Max(0.24f, height * 0.075f);
            AddBlob(mb, MatLeafLight, tipCenter, new Vector3(tipR, tipR * 1.15f, tipR), seed + 4.7f);
        }

        // ------------------------------------------------------------------ Leaf puffs (gently jittered icosahedra: round low-poly puffs)

        private static void AddBlob(MeshBuilder mb, int mat, Vector3 center, Vector3 radii, float seed)
        {
            for (int f = 0; f < IcoFaces.Length; f += 3)
            {
                AddBlobTri(mb, mat, center, radii, seed, Ico[IcoFaces[f]], Ico[IcoFaces[f + 1]], Ico[IcoFaces[f + 2]]);
            }
        }

        private static void AddBlobTri(MeshBuilder mb, int mat, Vector3 center, Vector3 radii, float seed, Vector3 da, Vector3 db, Vector3 dc)
        {
            Vector3 a = BlobPoint(center, radii, seed, da);
            Vector3 b = BlobPoint(center, radii, seed, db);
            Vector3 c = BlobPoint(center, radii, seed, dc);
            Vector3 toward = ((a + b + c) / 3f) - center;
            mb.Tri(mat, a, b, c, toward);
        }

        private static Vector3 BlobPoint(Vector3 center, Vector3 radii, float seed, Vector3 d)
        {
            d.Normalize();
            float k = 1f + (0.09f * Mathf.Sin((d.x * 3.3f) + seed)) + (0.08f * Mathf.Sin((d.y * 4.1f) + (seed * 1.7f))) + (0.07f * Mathf.Sin((d.z * 3.7f) + (seed * 2.3f)));
            return center + new Vector3(d.x * radii.x * k, d.y * radii.y * k, d.z * radii.z * k);
        }
    }
}
