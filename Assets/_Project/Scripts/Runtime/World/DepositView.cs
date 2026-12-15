using System;
using GoldTon.Deposits;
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

        private DepositGrid _grid;
        private int[] _initialPortions;
        private MeshRenderer[] _cellRenderers;
        private BoxCollider[] _cellColliders;
        private Vector3[] _baseLocalScales;
        private Vector3[] _baseLocalPositions;
        private bool _isInitialized;

        public int Seed => _seed;

        public int Columns => _columns;

        public int Rows => _rows;

        public Vector2 CellSize => _cellSize;

        public void Configure(int seed, int columns, int rows, Vector2 cellSize, Transform[] cellVisuals)
        {
            _seed = seed;
            _columns = columns;
            _rows = rows;
            _cellSize = cellSize;
            _cellVisuals = cellVisuals ?? Array.Empty<Transform>();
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

            for (int i = 0; i < count; i++)
            {
                _initialPortions[i] = Mathf.Max(1, _grid.GetCell(i).PortionsRemaining);
                Transform visual = _cellVisuals[i];
                _cellRenderers[i] = visual != null ? visual.GetComponent<MeshRenderer>() : null;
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

            visual.gameObject.SetActive(true);
            visual.localScale = new Vector3(
                _baseLocalScales[cellIndex].x,
                _baseLocalScales[cellIndex].y * fraction,
                _baseLocalScales[cellIndex].z);
            visual.localPosition = new Vector3(
                _baseLocalPositions[cellIndex].x,
                _baseLocalPositions[cellIndex].y * fraction,
                _baseLocalPositions[cellIndex].z);
        }
    }
}
