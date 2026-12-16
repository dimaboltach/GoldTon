using System;
using GoldTon.Deposits;
using GoldTon.Economy;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Scene binding of one deposit: maps the raycast hit to a cell index and shows depleted cells.
    /// Collision lives on the individual cells, so a dug-out cell disappears together with its collider
    /// (no invisible walls or invisible floors where the ore is gone).
    /// </summary>
    public sealed class DepositView : MonoBehaviour
    {
        [SerializeField] private int _seed = 101;
        [SerializeField] private int _columns = 6;
        [SerializeField] private int _rows = 4;
        [SerializeField] private Vector2 _cellSize = new Vector2(0.75f, 0.75f);
        [SerializeField] private Transform[] _cellVisuals = Array.Empty<Transform>();
        // Rich pocket (GDD 6.2, 13.1): darker gold-rich cells with their own generation ranges.
        [SerializeField] private bool _isRich;
        [SerializeField] private int _portionsMin;
        [SerializeField] private int _portionsMax;
        [SerializeField] private int _goldMinDg;
        [SerializeField] private int _goldMaxDg;
        [SerializeField] private Material _highlightMaterial;
        [SerializeField] private DepositMaterial _digMaterial = DepositMaterial.Sand;
        private const float SoftenedHeightFactor = 0.68f;

        private DepositGrid _grid;
        private int[] _initialPortions;
        private MeshRenderer[] _cellRenderers;
        private BoxCollider[] _cellColliders;
        private Vector3[] _baseLocalScales;
        private Vector3[] _baseLocalPositions;
        private Material[][] _baseMaterials;
        private bool _isInitialized;
        private bool _isHighlighted;

        public int Seed => _seed;

        public int Columns => _columns;

        public int Rows => _rows;

        public Vector2 CellSize => _cellSize;

        public bool IsRich => _isRich;

        public DepositMaterial DigMaterial => _digMaterial;

        public void Configure(int seed, int columns, int rows, Vector2 cellSize, Transform[] cellVisuals)
        {
            _seed = seed;
            _columns = columns;
            _rows = rows;
            _cellSize = cellSize;
            _cellVisuals = cellVisuals ?? Array.Empty<Transform>();
        }

        public void ConfigureRich(bool isRich, int portionsMin, int portionsMax, int goldMinDg, int goldMaxDg)
        {
            _isRich = isRich;
            ConfigureRanges(portionsMin, portionsMax, goldMinDg, goldMaxDg);
        }

        /// <summary>Overrides the BalanceConfig cell ranges for this deposit (rich pocket, Act 2 clay / dense gravel / pebbles).</summary>
        public void ConfigureRanges(int portionsMin, int portionsMax, int goldMinDg, int goldMaxDg)
        {
            _portionsMin = portionsMin;
            _portionsMax = portionsMax;
            _goldMinDg = goldMinDg;
            _goldMaxDg = goldMaxDg;
        }

        public void ConfigureHighlight(Material highlightMaterial)
        {
            _highlightMaterial = highlightMaterial;
        }

        public void ConfigureMaterial(DepositMaterial material)
        {
            _digMaterial = material;
        }

        /// <summary>
        /// Creates the data grid for this deposit: the rich pocket uses its own ranges, regular deposits use BalanceConfig.
        /// </summary>
        public DepositGrid CreateGrid(BalanceConfig balance)
        {
            if (_portionsMin <= 0 && _portionsMax <= 0 && _goldMinDg <= 0 && _goldMaxDg <= 0)
            {
                return DepositGrid.Create(_columns, _rows, _seed, balance, _digMaterial);
            }

            return new DepositGrid(
                _columns,
                _rows,
                _seed,
                _portionsMin > 0 ? _portionsMin : balance.CellPortionsMin,
                _portionsMax > 0 ? _portionsMax : balance.CellPortionsMax,
                _goldMinDg > 0 ? _goldMinDg : balance.CellPortionGoldMinDg,
                _goldMaxDg > 0 ? _goldMaxDg : balance.CellPortionGoldMaxDg,
                _digMaterial);
        }

        /// <summary>Highlights the rich cells for the "Золотой глаз" crown (F). No-op on regular deposits.</summary>
        public void SetHighlighted(bool highlighted)
        {
            if (!_isInitialized || _isHighlighted == highlighted)
            {
                return;
            }

            _isHighlighted = highlighted;
            if (!_isRich || _highlightMaterial == null || _cellRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _cellRenderers.Length; i++)
            {
                MeshRenderer renderer = _cellRenderers[i];
                if (renderer == null || _baseMaterials == null || _baseMaterials[i] == null)
                {
                    continue;
                }

                renderer.sharedMaterials = highlighted ? BuildHighlightMaterials(_baseMaterials[i].Length) : _baseMaterials[i];
            }
        }

        private Material[] BuildHighlightMaterials(int length)
        {
            var materials = new Material[length];
            for (int i = 0; i < length; i++)
            {
                materials[i] = _highlightMaterial;
            }

            return materials;
        }

        public void Initialize(DepositGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));

            // Legacy scenes may still have a whole-deposit collider on the root: it must never block dug-out ground.
            foreach (Collider rootCollider in GetComponents<Collider>())
            {
                rootCollider.enabled = false;
            }

            int count = Mathf.Min(_grid.CellCount, _cellVisuals.Length);
            _initialPortions = new int[count];
            _cellRenderers = new MeshRenderer[count];
            _cellColliders = new BoxCollider[count];
            _baseLocalScales = new Vector3[count];
            _baseLocalPositions = new Vector3[count];
            _baseMaterials = new Material[count][];

            for (int i = 0; i < count; i++)
            {
                _initialPortions[i] = Mathf.Max(1, _grid.GetCell(i).PortionsRemaining);
                Transform visual = _cellVisuals[i];
                _cellRenderers[i] = visual != null ? visual.GetComponent<MeshRenderer>() : null;
                _baseMaterials[i] = _cellRenderers[i] != null ? _cellRenderers[i].sharedMaterials : null;
                _cellColliders[i] = EnsureCellCollider(visual);
                _baseLocalScales[i] = visual != null ? visual.localScale : Vector3.one;
                _baseLocalPositions[i] = visual != null ? visual.localPosition : Vector3.zero;
            }

            _isInitialized = true;
            for (int i = 0; i < count; i++)
            {
                RefreshCell(i);
            }
        }

        /// <summary>
        /// True while the cell still has a physical body (the cell object is active and has a collider).
        /// </summary>
        public bool IsCellSolid(int cellIndex)
        {
            if (!_isInitialized || _cellColliders == null || cellIndex < 0 || cellIndex >= _cellColliders.Length)
            {
                return false;
            }

            BoxCollider collider = _cellColliders[cellIndex];
            return collider != null && collider.enabled && collider.gameObject.activeInHierarchy;
        }

        private static BoxCollider EnsureCellCollider(Transform visual)
        {
            if (visual == null)
            {
                return null;
            }

            BoxCollider collider = visual.GetComponent<BoxCollider>();
            if (collider == null)
            {
                collider = visual.gameObject.AddComponent<BoxCollider>();
            }

            return collider;
        }

        public Vector3 GetCellWorldPosition(int cellIndex)
        {
            int safeIndex = Mathf.Clamp(cellIndex, 0, Mathf.Max(0, (_columns * _rows) - 1));
            int column = safeIndex % Mathf.Max(1, _columns);
            int row = safeIndex / Mathf.Max(1, _columns);
            float originX = -(_columns * _cellSize.x) * 0.5f;
            float originZ = -(_rows * _cellSize.y) * 0.5f;
            var local = new Vector3(
                originX + ((column + 0.5f) * _cellSize.x),
                0.3f,
                originZ + ((row + 0.5f) * _cellSize.y));
            return transform.TransformPoint(local);
        }

        public bool TryGetCellIndex(Vector3 worldPoint, out int cellIndex)
        {
            cellIndex = -1;
            Vector3 localPoint = transform.InverseTransformPoint(worldPoint);
            float width = _columns * _cellSize.x;
            float depth = _rows * _cellSize.y;
            float originX = -width * 0.5f;
            float originZ = -depth * 0.5f;
            const float edgeTolerance = 0.05f;

            if (localPoint.x < originX - edgeTolerance || localPoint.x > originX + width + edgeTolerance
                || localPoint.z < originZ - edgeTolerance || localPoint.z > originZ + depth + edgeTolerance)
            {
                return false;
            }

            int column = Mathf.Clamp(Mathf.FloorToInt((localPoint.x - originX) / _cellSize.x), 0, _columns - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt((localPoint.z - originZ) / _cellSize.y), 0, _rows - 1);
            cellIndex = (row * _columns) + column;
            return true;
        }

        public void RefreshCell(int cellIndex)
        {
            if (!_isInitialized || _grid == null || cellIndex < 0 || cellIndex >= _initialPortions.Length)
            {
                return;
            }

            if (cellIndex >= _cellRenderers.Length || _cellVisuals[cellIndex] == null)
            {
                return;
            }

            DepositCell cell = _grid.GetCell(cellIndex);
            Transform visual = _cellVisuals[cellIndex];
            float fraction = Mathf.Clamp01((float)cell.PortionsRemaining / _initialPortions[cellIndex]);
            if (fraction <= 0f)
            {
                // Deactivating the cell hides its mesh and switches off its BoxCollider together with it.
                visual.gameObject.SetActive(false);
                return;
            }

            // Softened clay / dense gravel sits visibly lower than the compact hard blocks (feedback for the hydromonitor).
            float softFactor = _grid.IsSoftenableMaterial && !cell.IsHard ? SoftenedHeightFactor : 1f;
            float heightFactor = fraction * softFactor;
            visual.gameObject.SetActive(true);
            visual.localScale = new Vector3(
                _baseLocalScales[cellIndex].x,
                _baseLocalScales[cellIndex].y * heightFactor,
                _baseLocalScales[cellIndex].z);
            visual.localPosition = new Vector3(
                _baseLocalPositions[cellIndex].x,
                _baseLocalPositions[cellIndex].y * heightFactor,
                _baseLocalPositions[cellIndex].z);
        }
    }
}
