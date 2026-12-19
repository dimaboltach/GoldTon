using System;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Pickable pile of ore that spilled out of the backpack after a blast (v2.28): a few low-poly gold nuggets on a
    /// dark rock base. Picked up with bare hands like a nugget; a partial pickup leaves the remainder on the ground.
    /// Piles are client-local (each player carries their own backpack) and persisted in the single-player save.
    /// </summary>
    public sealed class DroppedOreView : MonoBehaviour
    {
        private static Mesh[] _meshes;
        private static Material _goldMaterial;
        private static Material _goldHighlightMaterial;
        private static Material _rockMaterial;
        private static Material _rockHighlightMaterial;

        private Renderer[] _renderers;
        private Material[][] _baseMaterials;
        private Material[][] _highlightMaterials;
        private bool _isHighlighted;

        public int Pieces { get; private set; }

        public long GoldDg { get; private set; }

        public bool IsCollected { get; private set; }

        public bool IsHighlighted => _isHighlighted;

        public void Configure(int pieces, long goldDg)
        {
            Pieces = Mathf.Max(0, pieces);
            GoldDg = Math.Max(0L, goldDg);
            IsCollected = false;
        }

        /// <summary>Creates a visible, aimable dropped-ore pile at a world position.</summary>
        public static DroppedOreView Spawn(Transform parent, Vector3 position, int pieces, long goldDg, int variant = 0)
        {
            var go = new GameObject("DroppedOre");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, (variant * 47f) % 360f, 0f);
            SphereCollider collider = go.AddComponent<SphereCollider>();
            collider.center = new Vector3(0f, 0.22f, 0f);
            float scale = Mathf.Lerp(0.72f, 1.12f, Mathf.Clamp01((pieces - 1) / 40f));
            collider.radius = 0.46f * scale;

            DroppedOreView view = go.AddComponent<DroppedOreView>();
            view.Configure(pieces, goldDg);
            view.BuildVisual(variant, scale);
            return view;
        }

        private void BuildVisual(int variant, float scale)
        {
            EnsureSharedAssets();
            int count = Mathf.Clamp(2 + (Pieces / 12), 2, 5);
            _renderers = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                var chunk = new GameObject(i == 0 ? "OreRock" : "OreGold_" + i);
                chunk.transform.SetParent(transform, false);
                float angle = (i * 137.5f + variant * 31f) * Mathf.Deg2Rad;
                float radius = i == 0 ? 0f : 0.16f * scale;
                float height = i == 0 ? 0.15f * scale : (0.13f + ((i % 3) * 0.05f)) * scale;
                chunk.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
                chunk.transform.localRotation = Quaternion.Euler((i * 37f) % 360f, (i * 73f) % 360f, (i * 19f) % 360f);
                float size = i == 0 ? 0.48f * scale : (0.24f + ((i % 2) * 0.08f)) * scale;
                chunk.transform.localScale = i == 0
                    ? new Vector3(size, size * 0.55f, size)
                    : new Vector3(size, size * 0.82f, size);

                MeshFilter filter = chunk.AddComponent<MeshFilter>();
                filter.sharedMesh = GetMesh(i % 3);
                MeshRenderer renderer = chunk.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = i == 0 ? _rockMaterial : _goldMaterial;
                renderer.shadowCastingMode = i == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                _renderers[i] = renderer;
            }

            // Cache normal / highlight material pairs once per pile.
            _baseMaterials = new Material[count][];
            _highlightMaterials = new Material[count][];
            for (int i = 0; i < count; i++)
            {
                _baseMaterials[i] = _renderers[i].sharedMaterials;
                bool goldChunk = i != 0;
                Material shiny = goldChunk ? _goldHighlightMaterial : _rockHighlightMaterial;
                var swapped = new Material[_baseMaterials[i].Length];
                for (int m = 0; m < swapped.Length; m++)
                {
                    swapped[m] = shiny;
                }

                _highlightMaterials[i] = swapped;
            }
        }

        private static void EnsureSharedAssets()
        {
            if (_meshes == null)
            {
                _meshes = new Mesh[3];
                for (int i = 0; i < _meshes.Length; i++)
                {
                    _meshes[i] = SurfaceNetsMesher.CreateDebrisRockMesh(i, 1f);
                }
            }

            if (_goldMaterial == null)
            {
                _goldMaterial = CreateLitMaterial("DroppedGold", new Color(0.93f, 0.73f, 0.83f, 1f), Color.black);
                _goldHighlightMaterial = CreateLitMaterial("DroppedGoldHighlight", new Color(1f, 0.86f, 0.42f, 1f), new Color(0.55f, 0.38f, 0.08f, 1f));
                _rockMaterial = CreateLitMaterial("DroppedRock", new Color(0.34f, 0.31f, 0.28f, 1f), Color.black);
                _rockHighlightMaterial = CreateLitMaterial("DroppedRockHighlight", new Color(0.98f, 0.88f, 0.55f, 1f), new Color(0.42f, 0.32f, 0.1f, 1f));
            }
        }

        private static Mesh GetMesh(int index)
        {
            return _meshes[((index % _meshes.Length) + _meshes.Length) % _meshes.Length];
        }

        private static Material CreateLitMaterial(string name, Color baseColor, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", baseColor);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", baseColor);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.42f);
            }
            else if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.42f);
            }

            if (emission.maxColorComponent > 0.01f)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", emission);
                }
            }

            return material;
        }

        public void SetHighlighted(bool highlighted)
        {
            if (_isHighlighted == highlighted)
            {
                return;
            }

            _isHighlighted = highlighted;
            if (_renderers == null)
            {
                return;
            }

            Material[][] source = highlighted ? _highlightMaterials : _baseMaterials;
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null && source[i] != null)
                {
                    _renderers[i].sharedMaterials = source[i];
                }
            }
        }

        /// <summary>Removes picked-up pieces; returns true when the whole pile was taken and the object collected.</summary>
        public bool TryTake(int pieces, long goldDg)
        {
            if (IsCollected || pieces <= 0)
            {
                return false;
            }

            Pieces = Mathf.Max(0, Pieces - pieces);
            GoldDg = Math.Max(0L, GoldDg - Math.Max(0L, goldDg));
            if (Pieces <= 0)
            {
                IsCollected = true;
                gameObject.SetActive(false);
                return true;
            }

            return false;
        }
    }
}
