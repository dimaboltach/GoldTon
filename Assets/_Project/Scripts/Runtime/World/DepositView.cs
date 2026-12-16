using System;
using GoldTon.Deposits;
using GoldTon.Economy;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Scene binding of one deposit: maps a raycast hit (collider or point) to a cell slot, shows depleted
    /// cells and slumping columns. Slots are fixed: (layer * Rows + row) * Columns + column, layer 0 is the
    /// bottom. Flat deposits have one layer; layered mounds and the Gold Mountain stack cells vertically,
    /// and the cell data of a column slumps down when the rock below it is dug out.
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
        // Layered deposits (full version): Act 1 mounds and the Act 2 Gold Mountain.
        [SerializeField] private bool _isMountain;
        [SerializeField] private float _layerHeight = 0.45f;
        [SerializeField] private int _maxLayers = 1;
        [SerializeField] private int[] _columnHeights = Array.Empty<int>();
        [SerializeField] private DepositDepthSpec[] _depthSpecs = Array.Empty<DepositDepthSpec>();
        [SerializeField] private Material[] _materialByType = Array.Empty<Material>();
        private const float SoftenedHeightFactor = 0.68f;

        private DepositGrid _grid;
        private MeshRenderer[] _cellRenderers;
        private BoxCollider[] _cellColliders;
        private Vector3[] _baseLocalScales;
        private Vector3[] _baseLocalPositions;
        private float[] _slotAnchorsY;
        private Material[][] _baseMaterials;
        private bool _isInitialized;
        private bool _isHighlighted;

        public int Seed => _seed;

        public int Columns => _columns;

        public int Rows => _rows;

        public Vector2 CellSize => _cellSize;

        public float LayerHeight => _layerHeight;

        public int MaxLayers => _maxLayers;

        public bool IsRich => _isRich;

        public bool IsMountain => _isMountain;

        public DepositMaterial DigMaterial => _digMaterial;

        /// <summary>Flat single-layer deposit (legacy Configure).</summary>
        public void Configure(int seed, int columns, int rows, Vector2 cellSize, Transform[] cellVisuals)
        {
            _seed = seed;
            _columns = columns;
            _rows = rows;
            _cellSize = cellSize;
            _cellVisuals = cellVisuals ?? Array.Empty<Transform>();
            _maxLayers = 1;
            _layerHeight = 0.45f;
            _isMountain = false;
            _columnHeights = Array.Empty<int>();
            _depthSpecs = Array.Empty<DepositDepthSpec>();
            _materialByType = Array.Empty<Material>();
        }

        /// <summary>
        /// Layered deposit (mound / mountain): cells sit in vertical columns, depthSpecs describe strata from
        /// the top surface down. materialByType is indexed by (int)DepositMaterial for runtime material switches.
        /// </summary>
        public void ConfigureLayered(
            int seed,
            int columns,
            int rows,
            Vector2 cellSize,
            float layerHeight,
            int maxLayers,
            Transform[] cellVisuals,
            int[] columnHeights,
            DepositDepthSpec[] depthSpecs,
            Material[] materialByType,
            bool isMountain = false)
        {
            _seed = seed;
            _columns = columns;
            _rows = rows;
            _cellSize = cellSize;
            _layerHeight = layerHeight > 0f ? layerHeight : 0.5f;
            _maxLayers = Mathf.Max(1, maxLayers);
            _cellVisuals = cellVisuals ?? Array.Empty<Transform>();
            _columnHeights = columnHeights ?? Array.Empty<int>();
            _depthSpecs = depthSpecs ?? Array.Empty<DepositDepthSpec>();
            _materialByType = materialByType ?? Array.Empty<Material>();
            _isMountain = isMountain;
            _isRich = false;
            if (_depthSpecs.Length > 0)
            {
                _digMaterial = _depthSpecs[0].material;
            }
        }

        public void ConfigureRich(bool isRich, int portionsMin, int portionsMax, int goldMinDg, int goldMaxDg)
        {
            _isRich = isRich;
            ConfigureRanges(portionsMin, portionsMax, goldMinDg, goldMaxDg);
        }

        /// <summary>Overrides the BalanceConfig cell ranges for this deposit (rich pocket).</summary>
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

        /// <summary>Creates the deterministic data grid for this deposit (layered or flat).</summary>
        public DepositGrid CreateGrid(BalanceConfig balance)
        {
            if (balance == null)
            {
                throw new ArgumentNullException(nameof(balance));
            }

            if (_depthSpecs != null && _depthSpecs.Length > 0 && _columnHeights != null && _columnHeights.Length == _columns * _rows)
            {
                var specs = new DepositLayerSpec[_depthSpecs.Length];
                for (int i = 0; i < _depthSpecs.Length; i++)
                {
                    DepositDepthSpec spec = _depthSpecs[i];
                    specs[i] = new DepositLayerSpec(spec.material, spec.portionsMin, spec.portionsMax, spec.goldMinDg, spec.goldMaxDg);
                }

                return DepositGrid.CreateLayered(_columns, _rows, _seed, _columnHeights, specs, _layerHeight);
            }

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

            int slots = Mathf.Max(_grid.CellCount, 1);
            int count = Mathf.Min(slots, _cellVisuals.Length);
            _cellRenderers = new MeshRenderer[count];
            _cellColliders = new BoxCollider[count];
            _baseLocalScales = new Vector3[count];
            _baseLocalPositions = new Vector3[count];
            _slotAnchorsY = new float[count];
            _baseMaterials = new Material[count][];

            for (int i = 0; i < count; i++)
            {
                Transform visual = _cellVisuals[i];
                _cellRenderers[i] = visual != null ? visual.GetComponent<MeshRenderer>() : null;
                _baseMaterials[i] = _cellRenderers[i] != null ? _cellRenderers[i].sharedMaterials : null;
                _cellColliders[i] = EnsureCellCollider(visual);
                _baseLocalScales[i] = visual != null ? visual.localScale : Vector3.one;
                _baseLocalPositions[i] = visual != null ? visual.localPosition : ComputeFallbackLocalPosition(i);
                _slotAnchorsY[i] = _baseLocalPositions[i].y - (_baseLocalScales[i].y * 0.5f);
            }

            _isInitialized = true;
            RefreshAll();
        }

        /// <summary>Refreshes every column (used after load or initialization).</summary>
        public void RefreshAll()
        {
            if (!_isInitialized || _grid == null)
            {
                return;
            }

            int columnsCount = _columns * _rows;
            for (int c = 0; c < columnsCount; c++)
            {
                RefreshColumn(c);
            }
        }

        /// <summary>
        /// True while the cell slot still has a physical body (the cell object is active and has a collider).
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

        private Vector3 ComputeFallbackLocalPosition(int slot)
        {
            int countPerLayer = Mathf.Max(1, _columns * _rows);
            int layer = Mathf.Clamp(slot / countPerLayer, 0, Mathf.Max(0, _maxLayers - 1));
            int col = slot % _columns;
            int row = (slot / _columns) % _rows;
            float originX = -(_columns * _cellSize.x) * 0.5f;
            float originZ = -(_rows * _cellSize.y) * 0.5f;
            return new Vector3(
                originX + ((col + 0.5f) * _cellSize.x),
                (layer * _layerHeight) + (_layerHeight * 0.5f),
                originZ + ((row + 0.5f) * _cellSize.y));
        }

        public Vector3 GetCellWorldPosition(int cellIndex)
        {
            int safeIndex = Mathf.Clamp(cellIndex, 0, Mathf.Max(0, (_columns * _rows * _maxLayers) - 1));
            Vector3 local;
            if (_baseLocalPositions != null && safeIndex < _baseLocalPositions.Length && _cellVisuals != null && safeIndex < _cellVisuals.Length && _cellVisuals[safeIndex] != null)
            {
                local = _baseLocalPositions[safeIndex];
            }
            else
            {
                local = ComputeFallbackLocalPosition(safeIndex);
            }

            return transform.TransformPoint(local);
        }

        /// <summary>Maps a world point to the slot it falls into (row/column from XZ, layer from height).</summary>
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
            int layer = Mathf.Clamp(Mathf.FloorToInt(localPoint.y / Mathf.Max(0.01f, _layerHeight)), 0, Mathf.Max(0, _maxLayers - 1));
            cellIndex = ((layer * _rows) + row) * _columns + column;
            return true;
        }

        /// <summary>Exact slot lookup by the collider that was hit (colliders always stay in their slot).</summary>
        public bool TryGetCellIndexFromCollider(Collider collider, out int cellIndex)
        {
            cellIndex = -1;
            if (collider == null || _cellColliders == null)
            {
                return false;
            }

            for (int i = 0; i < _cellColliders.Length; i++)
            {
                if (_cellColliders[i] == collider)
                {
                    cellIndex = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Refreshes all slots of the column that owns the cell slot (slumping shifts cells down within it).</summary>
        public void RefreshCell(int cellIndex)
        {
            if (!_isInitialized || _grid == null || cellIndex < 0)
            {
                return;
            }

            int columnsCount = _columns * _rows;
            if (cellIndex >= _cellVisuals.Length && cellIndex >= columnsCount)
            {
                return;
            }

            int col = cellIndex % _columns;
            int row = (cellIndex / _columns) % _rows;
            RefreshColumn((row * _columns) + col);
        }

        private void RefreshColumn(int columnIndex)
        {
            if (!_isInitialized || _grid == null || _cellVisuals == null)
            {
                return;
            }

            int columnsCount = _columns * _rows;
            if (columnIndex < 0 || columnIndex >= columnsCount)
            {
                return;
            }

            int col = columnIndex % _columns;
            int row = columnIndex / _columns;
            for (int layer = 0; layer < _maxLayers; layer++)
            {
                int slot = ((layer * _rows) + row) * _columns + col;
                if (slot >= _cellVisuals.Length || slot >= _cellRenderers.Length || _cellVisuals[slot] == null)
                {
                    continue;
                }

                DepositCell cell = _grid.GetCell(slot);
                Transform visual = _cellVisuals[slot];
                if (cell.IsEmpty)
                {
                    // Deactivating the cell hides its mesh and switches off its BoxCollider together with it.
                    visual.gameObject.SetActive(false);
                    continue;
                }

                float fraction = Mathf.Clamp01((float)cell.PortionsRemaining / Mathf.Max(1, cell.InitialPortions));
                // Softened hard rock sits visibly lower than the compact block (feedback for the hydromonitor).
                float softFactor = cell.IsSoftenable && !cell.IsHard ? SoftenedHeightFactor : 1f;
                float heightFactor = fraction * softFactor;
                visual.gameObject.SetActive(true);
                Vector3 baseScale = _baseLocalScales[slot];
                visual.localScale = new Vector3(baseScale.x, baseScale.y * heightFactor, baseScale.z);
                visual.localPosition = new Vector3(
                    _baseLocalPositions[slot].x,
                    _slotAnchorsY[slot] + (baseScale.y * heightFactor * 0.5f),
                    _baseLocalPositions[slot].z);

                // Multi-material deposits (mounds / mountain) switch the cell material with the rock that sits in the slot.
                if (!_isRich && _materialByType != null && _materialByType.Length > 0 && _cellRenderers[slot] != null)
                {
                    int materialIndex = (int)cell.Material;
                    if (materialIndex >= 0 && materialIndex < _materialByType.Length)
                    {
                        Material material = _materialByType[materialIndex];
                        if (material != null && _cellRenderers[slot].sharedMaterial != material)
                        {
                            _cellRenderers[slot].sharedMaterial = material;
                        }
                    }
                }
            }
        }
    }
}
