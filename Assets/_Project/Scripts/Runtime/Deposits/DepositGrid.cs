using System;
using GoldTon.Economy;

namespace GoldTon.Deposits
{
    /// <summary>Rock type of a deposit (GDD 6.2). Clay, dense gravel and the gold vein start compact and must be softened.</summary>
    public enum DepositMaterial
    {
        Sand = 0,
        Gravel = 1,
        Clay = 2,
        DenseGravel = 3,
        Pebbles = 4,
        GoldVein = 5
    }

    /// <summary>Authoring description of one stratum of a layered deposit, counted from the top surface (depth 0).</summary>
    [Serializable]
    public struct DepositDepthSpec
    {
        public DepositMaterial material;
        public int portionsMin;
        public int portionsMax;
        public int goldMinDg;
        public int goldMaxDg;

        public DepositDepthSpec(DepositMaterial material, int portionsMin, int portionsMax, int goldMinDg, int goldMaxDg)
        {
            this.material = material;
            this.portionsMin = portionsMin;
            this.portionsMax = portionsMax;
            this.goldMinDg = goldMinDg;
            this.goldMaxDg = goldMaxDg;
        }
    }

    public readonly struct DepositCell
    {
        public DepositCell(
            int portionsRemaining,
            int portionGoldDg,
            DepositMaterial material = DepositMaterial.Sand,
            bool isHard = false,
            int initialPortions = 0,
            int depthFromTop = 0)
        {
            PortionsRemaining = portionsRemaining;
            PortionGoldDg = portionGoldDg;
            Material = material;
            IsHard = isHard;
            InitialPortions = initialPortions > 0 ? initialPortions : portionsRemaining;
            DepthFromTop = depthFromTop;
        }

        public int PortionsRemaining { get; }

        public int PortionGoldDg { get; }

        /// <summary>Portions this cell had when its column was generated (used for the visual shrink factor).</summary>
        public int InitialPortions { get; }

        public DepositMaterial Material { get; }

        /// <summary>True while clay / dense gravel / gold vein has not been softened by the hydromonitor (or air blast) yet.</summary>
        public bool IsHard { get; }

        /// <summary>How many strata below the original surface of the column this rock belongs to (0 = surface).</summary>
        public int DepthFromTop { get; }

        public bool IsSoftenable => DepositGrid.IsSoftenable(Material);

        public int GoldRemainingDg => PortionsRemaining * PortionGoldDg;

        public bool IsEmpty => PortionsRemaining <= 0;
    }

    /// <summary>Full state of a deposit grid for saving / restoring (layered mounds and the Gold Mountain included).</summary>
    public sealed class DepositGridSnapshot
    {
        public int[] PortionsRemaining = Array.Empty<int>();
        public int[] PortionGoldDg = Array.Empty<int>();
        public int[] InitialPortions = Array.Empty<int>();
        public int[] Materials = Array.Empty<int>();
        public int[] Depths = Array.Empty<int>();
        public bool[] Softened = Array.Empty<bool>();
        public int[] ColumnHeights = Array.Empty<int>();
        public int DeepestDepthTaken;
    }

    /// <summary>
    /// Deterministic grid of a deposit. Cells live in vertical columns on a fixed slot grid
    /// (slot = (layer * Rows + row) * Columns + column; layer 0 is the bottom). A flat deposit has one layer.
    /// A layered mound has a per-column height: its strata are named from the top (depth 0 = surface) and the
    /// material of a cell stays with the rock when it slumps down after the rock below it is dug out.
    /// Clay, dense gravel and the gold vein start hard and must be softened before a tool can take them.
    /// </summary>
    public sealed class DepositGrid
    {
        private readonly int[] _portionsRemaining;
        private readonly int[] _portionGoldDg;
        private readonly int[] _initialPortions;
        private readonly DepositMaterial[] _material;
        private readonly int[] _depthFromTop;
        private readonly bool[] _softened;
        private readonly int[] _initialHeight;
        private readonly int[] _height;

        /// <summary>Flat (single layer) deposit: every column is one cell tall.</summary>
        public DepositGrid(
            int columns,
            int rows,
            int seed,
            int portionsMin,
            int portionsMax,
            int portionGoldMinDg,
            int portionGoldMaxDg,
            DepositMaterial material = DepositMaterial.Sand)
            : this(
                columns,
                rows,
                seed,
                CreateFlatHeights(columns, rows),
                new[] { new DepositLayerSpec(material, portionsMin, portionsMax, portionGoldMinDg, portionGoldMaxDg) },
                0.45f)
        {
        }

        private DepositGrid(int columns, int rows, int seed, int[] columnHeights, DepositLayerSpec[] depthSpecs, float layerHeightMeters)
        {
            if (columns <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(columns));
            }

            if (rows <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rows));
            }

            if (depthSpecs == null || depthSpecs.Length == 0)
            {
                throw new ArgumentException("A layered deposit needs at least one depth spec.", nameof(depthSpecs));
            }

            if (columnHeights == null || columnHeights.Length != columns * rows)
            {
                throw new ArgumentException("Column heights must match columns * rows.", nameof(columnHeights));
            }

            for (int d = 0; d < depthSpecs.Length; d++)
            {
                DepositLayerSpec spec = depthSpecs[d];
                if (spec.PortionsMin <= 0 || spec.PortionsMax < spec.PortionsMin)
                {
                    throw new ArgumentOutOfRangeException(nameof(depthSpecs));
                }

                if (spec.GoldMinDg <= 0 || spec.GoldMaxDg < spec.GoldMinDg)
                {
                    throw new ArgumentOutOfRangeException(nameof(depthSpecs));
                }
            }

            Columns = columns;
            Rows = rows;
            Seed = seed;
            MaxLayers = depthSpecs.Length;
            LayerHeightMeters = layerHeightMeters > 0f ? layerHeightMeters : 0.5f;
            Material = depthSpecs[0].Material;

            int columnsCount = columns * rows;
            int slots = columnsCount * MaxLayers;
            _portionsRemaining = new int[slots];
            _portionGoldDg = new int[slots];
            _initialPortions = new int[slots];
            _material = new DepositMaterial[slots];
            _depthFromTop = new int[slots];
            _softened = new bool[slots];
            _initialHeight = new int[columnsCount];
            _height = new int[columnsCount];

            var random = new Random(seed);
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    int columnIndex = (row * columns) + col;
                    int height = Math.Max(0, Math.Min(columnHeights[columnIndex], MaxLayers));
                    _initialHeight[columnIndex] = height;
                    _height[columnIndex] = height;
                    for (int layer = 0; layer < height; layer++)
                    {
                        // Strata are counted from the top of this column: the top cell is depth 0.
                        int depth = height - 1 - layer;
                        DepositLayerSpec spec = depthSpecs[depth];
                        int portions = random.Next(spec.PortionsMin, spec.PortionsMax + 1);
                        int goldDg = random.Next(spec.GoldMinDg, spec.GoldMaxDg + 1);
                        int slot = SlotIndex(layer, row, col);
                        _portionsRemaining[slot] = portions;
                        _portionGoldDg[slot] = goldDg;
                        _initialPortions[slot] = portions;
                        _material[slot] = spec.Material;
                        _depthFromTop[slot] = depth;
                        RemainingGoldDg += (long)portions * goldDg;
                    }
                }
            }
        }

        public static DepositGrid Create(int columns, int rows, int seed, BalanceConfig balance, DepositMaterial material = DepositMaterial.Sand)
        {
            if (balance == null)
            {
                throw new ArgumentNullException(nameof(balance));
            }

            return new DepositGrid(
                columns,
                rows,
                seed,
                balance.CellPortionsMin,
                balance.CellPortionsMax,
                balance.CellPortionGoldMinDg,
                balance.CellPortionGoldMaxDg,
                material);
        }

        /// <summary>
        /// Layered deposit (mound / mountain): columnHeights[row * columns + col] cells per column,
        /// depthSpecs[0] is the surface stratum, depthSpecs[height - 1] is the bottom of a column.
        /// </summary>
        public static DepositGrid CreateLayered(
            int columns,
            int rows,
            int seed,
            int[] columnHeights,
            DepositLayerSpec[] depthSpecs,
            float layerHeightMeters)
        {
            return new DepositGrid(columns, rows, seed, columnHeights, depthSpecs, layerHeightMeters);
        }

        public int Columns { get; }

        public int Rows { get; }

        public int Seed { get; }

        public int MaxLayers { get; }

        public float LayerHeightMeters { get; }

        /// <summary>Surface material of the deposit (for layered deposits: the top stratum material).</summary>
        public DepositMaterial Material { get; }

        public static bool IsSoftenable(DepositMaterial material)
        {
            return material == DepositMaterial.Clay || material == DepositMaterial.DenseGravel || material == DepositMaterial.GoldVein;
        }

        /// <summary>True when the surface material of this deposit has to be softened.</summary>
        public bool IsSoftenableMaterial => IsSoftenable(Material);

        /// <summary>Total number of slots (columns * rows * MaxLayers); slots above a column's height are empty.</summary>
        public int CellCount => _portionsRemaining.Length;

        public long RemainingGoldDg { get; private set; }

        public bool IsEmpty => RemainingGoldDg == 0;

        /// <summary>How many strata deep the deepest portion ever taken was (0 = nothing taken yet, MaxLayers = bottom reached).</summary>
        public int DeepestDepthTaken { get; private set; }

        public int SlotIndex(int layer, int row, int column)
        {
            return ((layer * Rows) + row) * Columns + column;
        }

        public int LayerOfSlot(int cellIndex)
        {
            return cellIndex / (Columns * Rows);
        }

        public int RowOfSlot(int cellIndex)
        {
            return (cellIndex / Columns) % Rows;
        }

        public int ColumnOfSlot(int cellIndex)
        {
            return cellIndex % Columns;
        }

        /// <summary>Column index (row * Columns + column) that owns the slot.</summary>
        public int ColumnIndexBySlot(int cellIndex)
        {
            return (RowOfSlot(cellIndex) * Columns) + ColumnOfSlot(cellIndex);
        }

        public int GetColumnHeight(int columnIndex)
        {
            return _height[columnIndex];
        }

        public int GetInitialColumnHeight(int columnIndex)
        {
            return _initialHeight[columnIndex];
        }

        /// <summary>Highest non-empty layer of the column, or -1 when the column is completely dug out.</summary>
        public int GetTopLayer(int columnIndex)
        {
            return _height[columnIndex] - 1;
        }

        public DepositCell GetCell(int cellIndex)
        {
            ValidateIndex(cellIndex);
            DepositMaterial material = _material[cellIndex];
            bool isHard = IsSoftenable(material) && !_softened[cellIndex];
            return new DepositCell(
                _portionsRemaining[cellIndex],
                _portionGoldDg[cellIndex],
                material,
                isHard,
                _initialPortions[cellIndex],
                _depthFromTop[cellIndex]);
        }

        /// <summary>True while this cell still needs the hydromonitor (or ejector air blast for dense gravel) before it can be worked.</summary>
        public bool IsHardAt(int cellIndex)
        {
            ValidateIndex(cellIndex);
            return IsSoftenable(_material[cellIndex]) && !_softened[cellIndex];
        }

        /// <summary>True when this non-empty cell is still hard and can be softened by the hydromonitor / air blast.</summary>
        public bool CanSoften(int cellIndex)
        {
            ValidateIndex(cellIndex);
            return IsHardAt(cellIndex) && _portionsRemaining[cellIndex] > 0;
        }

        /// <summary>Softens a hard, non-empty cell (hydromonitor jet / burst, ejector air blast). Returns true if it changed.</summary>
        public bool Soften(int cellIndex)
        {
            ValidateIndex(cellIndex);
            if (!IsSoftenable(_material[cellIndex]) || _softened[cellIndex] || _portionsRemaining[cellIndex] <= 0)
            {
                return false;
            }

            _softened[cellIndex] = true;
            return true;
        }

        /// <summary>Can the pan take a portion from this cell? The pan never takes clay; hard rock must be softened first.</summary>
        public bool CanPanTake(int cellIndex)
        {
            ValidateIndex(cellIndex);
            if (_portionsRemaining[cellIndex] <= 0 || _material[cellIndex] == DepositMaterial.Clay)
            {
                return false;
            }

            return !IsHardAt(cellIndex);
        }

        /// <summary>Can the shovel take a portion from this cell? Hard rock must be softened first; soft clay is fine.</summary>
        public bool CanShovelTake(int cellIndex)
        {
            ValidateIndex(cellIndex);
            return _portionsRemaining[cellIndex] > 0 && !IsHardAt(cellIndex);
        }

        /// <summary>Can the ejector suck a portion from this cell? Only loose or softened rock; hard cells are rejected.</summary>
        public bool CanEjectorTake(int cellIndex)
        {
            ValidateIndex(cellIndex);
            return _portionsRemaining[cellIndex] > 0 && !IsHardAt(cellIndex);
        }

        public long TakeOnePortion(int cellIndex)
        {
            return TakePortions(cellIndex, 1, out _);
        }

        public long TakePanPortion(int cellIndex)
        {
            return TakePortions(cellIndex, 1, out _);
        }

        /// <summary>
        /// Puts one unwashed pan portion back into the column (RMB "discard tails"): the finite gold stock is not lost.
        /// </summary>
        public void ReturnPortion(int cellIndex)
        {
            ValidateIndex(cellIndex);
            int columnIndex = ColumnIndexBySlot(cellIndex);
            int height = _height[columnIndex];
            int target;
            if (height <= 0)
            {
                int layer = LayerOfSlot(cellIndex);
                int row = RowOfSlot(cellIndex);
                int col = ColumnOfSlot(cellIndex);
                target = SlotIndex(Math.Min(layer, MaxLayers - 1), row, col);
                _portionsRemaining[target] = 1;
                _initialPortions[target] = Math.Max(1, _initialPortions[target]);
                _softened[target] = false;
                _height[columnIndex] = Math.Min(MaxLayers, Math.Max(1, layer + 1));
            }
            else
            {
                int layer = LayerOfSlot(cellIndex);
                target = layer < height
                    ? SlotIndex(layer, RowOfSlot(cellIndex), ColumnOfSlot(cellIndex))
                    : SlotIndex(height - 1, RowOfSlot(cellIndex), ColumnOfSlot(cellIndex));
                _portionsRemaining[target] += 1;
                if (_portionsRemaining[target] > _initialPortions[target])
                {
                    _initialPortions[target] = _portionsRemaining[target];
                }
            }

            RemainingGoldDg += _portionGoldDg[target];
        }

        public long TakeShovelLoad(int cellIndex, int loadPortions, out int portionsTaken)
        {
            if (loadPortions <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(loadPortions));
            }

            return TakePortions(cellIndex, loadPortions, out portionsTaken);
        }

        private long TakePortions(int cellIndex, int requestedPortions, out int portionsTaken)
        {
            ValidateIndex(cellIndex);
            portionsTaken = Math.Min(requestedPortions, _portionsRemaining[cellIndex]);
            if (portionsTaken <= 0)
            {
                portionsTaken = 0;
                return 0;
            }

            long goldDg = (long)portionsTaken * _portionGoldDg[cellIndex];
            _portionsRemaining[cellIndex] -= portionsTaken;
            RemainingGoldDg -= goldDg;

            // Depth is measured from the original surface of the column this rock came from.
            int layers = _depthFromTop[cellIndex] + 1;
            if (layers > DeepestDepthTaken)
            {
                DeepestDepthTaken = layers;
            }

            if (_portionsRemaining[cellIndex] == 0)
            {
                CollapseColumnAt(cellIndex);
            }

            return goldDg;
        }

        /// <summary>An emptied cell is filled by the rock above it slumping down: no floating blocks, no overhangs.</summary>
        private void CollapseColumnAt(int cellIndex)
        {
            int layer = LayerOfSlot(cellIndex);
            int row = RowOfSlot(cellIndex);
            int col = ColumnOfSlot(cellIndex);
            int columnIndex = (row * Columns) + col;
            int height = _height[columnIndex];
            for (int l = layer; l < height - 1; l++)
            {
                int dst = SlotIndex(l, row, col);
                int src = SlotIndex(l + 1, row, col);
                _portionsRemaining[dst] = _portionsRemaining[src];
                _portionGoldDg[dst] = _portionGoldDg[src];
                _initialPortions[dst] = _initialPortions[src];
                _material[dst] = _material[src];
                _depthFromTop[dst] = _depthFromTop[src];
                _softened[dst] = _softened[src];
            }

            int top = SlotIndex(height - 1, row, col);
            // Keep gold/material/depth in the cleared top slot as a hint if a pan portion returns here.
            _portionsRemaining[top] = 0;
            _softened[top] = false;
            _height[columnIndex] = height - 1;
        }

        public int[] GetPortionsSnapshot()
        {
            var copy = new int[_portionsRemaining.Length];
            Array.Copy(_portionsRemaining, copy, copy.Length);
            return copy;
        }

        public bool[] GetSoftenSnapshot()
        {
            var copy = new bool[_softened.Length];
            Array.Copy(_softened, copy, copy.Length);
            return copy;
        }

        public DepositGridSnapshot GetSnapshot()
        {
            var snapshot = new DepositGridSnapshot
            {
                PortionsRemaining = new int[_portionsRemaining.Length],
                PortionGoldDg = new int[_portionGoldDg.Length],
                InitialPortions = new int[_initialPortions.Length],
                Materials = new int[_material.Length],
                Depths = new int[_depthFromTop.Length],
                Softened = new bool[_softened.Length],
                ColumnHeights = new int[_height.Length],
                DeepestDepthTaken = DeepestDepthTaken
            };
            Array.Copy(_portionsRemaining, snapshot.PortionsRemaining, _portionsRemaining.Length);
            Array.Copy(_portionGoldDg, snapshot.PortionGoldDg, _portionGoldDg.Length);
            Array.Copy(_initialPortions, snapshot.InitialPortions, _initialPortions.Length);
            for (int i = 0; i < _material.Length; i++)
            {
                snapshot.Materials[i] = (int)_material[i];
            }

            Array.Copy(_depthFromTop, snapshot.Depths, _depthFromTop.Length);
            Array.Copy(_softened, snapshot.Softened, _softened.Length);
            Array.Copy(_height, snapshot.ColumnHeights, _height.Length);
            return snapshot;
        }

        /// <summary>Restores the full state saved by <see cref="GetSnapshot"/> (layered mounds, collapsed columns, soften flags).</summary>
        public bool RestoreSnapshot(DepositGridSnapshot snapshot)
        {
            if (snapshot == null
                || snapshot.PortionsRemaining == null || snapshot.PortionsRemaining.Length != CellCount
                || snapshot.PortionGoldDg == null || snapshot.PortionGoldDg.Length != CellCount
                || snapshot.InitialPortions == null || snapshot.InitialPortions.Length != CellCount
                || snapshot.Materials == null || snapshot.Materials.Length != CellCount
                || snapshot.Depths == null || snapshot.Depths.Length != CellCount
                || snapshot.Softened == null || snapshot.Softened.Length != CellCount
                || snapshot.ColumnHeights == null || snapshot.ColumnHeights.Length != _height.Length)
            {
                return false;
            }

            for (int i = 0; i < CellCount; i++)
            {
                _portionsRemaining[i] = Math.Max(0, snapshot.PortionsRemaining[i]);
                _portionGoldDg[i] = Math.Max(1, snapshot.PortionGoldDg[i]);
                _initialPortions[i] = Math.Max(_portionsRemaining[i], snapshot.InitialPortions[i]);
                int mat = snapshot.Materials[i];
                _material[i] = mat >= 0 && mat <= (int)DepositMaterial.GoldVein ? (DepositMaterial)mat : DepositMaterial.Sand;
                _depthFromTop[i] = Math.Max(0, snapshot.Depths[i]);
                _softened[i] = snapshot.Softened[i];
            }

            for (int c = 0; c < _height.Length; c++)
            {
                _height[c] = Math.Max(0, Math.Min(_initialHeight[c], snapshot.ColumnHeights[c]));
            }

            DeepestDepthTaken = Math.Max(0, Math.Min(MaxLayers, snapshot.DeepestDepthTaken));
            RecalculateRemainingGold();
            return true;
        }

        /// <summary>Restores which cells were already softened (save v1/v2 fallback). Missing/old data keeps cells hard.</summary>
        public void RestoreSoften(bool[] softened)
        {
            if (softened == null)
            {
                return;
            }

            int count = Math.Min(_softened.Length, softened.Length);
            for (int i = 0; i < count; i++)
            {
                _softened[i] = softened[i];
            }
        }

        /// <summary>
        /// Legacy restore of remaining portions per slot (save v1/v2 without a full snapshot).
        /// </summary>
        public void RestorePortions(int[] portionsRemaining)
        {
            if (portionsRemaining == null || portionsRemaining.Length != _portionsRemaining.Length)
            {
                throw new ArgumentException("Saved portion count does not match the grid size.", nameof(portionsRemaining));
            }

            for (int i = 0; i < _portionsRemaining.Length; i++)
            {
                _portionsRemaining[i] = Math.Max(0, Math.Min(_initialPortions[i], portionsRemaining[i]));
            }

            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    int columnIndex = (row * Columns) + col;
                    int height = 0;
                    for (int layer = 0; layer < MaxLayers; layer++)
                    {
                        if (_portionsRemaining[SlotIndex(layer, row, col)] > 0)
                        {
                            height = layer + 1;
                        }
                    }

                    _height[columnIndex] = Math.Min(height, _initialHeight[columnIndex]);
                }
            }

            RecalculateRemainingGold();
        }

        private void RecalculateRemainingGold()
        {
            long remaining = 0L;
            for (int i = 0; i < _portionsRemaining.Length; i++)
            {
                if (_portionsRemaining[i] > 0)
                {
                    remaining += (long)_portionsRemaining[i] * _portionGoldDg[i];
                }
            }

            RemainingGoldDg = remaining;
        }

        private static int[] CreateFlatHeights(int columns, int rows)
        {
            var heights = new int[columns * rows];
            for (int i = 0; i < heights.Length; i++)
            {
                heights[i] = 1;
            }

            return heights;
        }

        private void ValidateIndex(int cellIndex)
        {
            if (cellIndex < 0 || cellIndex >= _portionsRemaining.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(cellIndex));
            }
        }
    }

    /// <summary>Runtime stratum description: material plus the generation ranges of one depth.</summary>
    public readonly struct DepositLayerSpec
    {
        public DepositLayerSpec(DepositMaterial material, int portionsMin, int portionsMax, int goldMinDg, int goldMaxDg)
        {
            Material = material;
            PortionsMin = portionsMin;
            PortionsMax = portionsMax;
            GoldMinDg = goldMinDg;
            GoldMaxDg = goldMaxDg;
        }

        public DepositMaterial Material { get; }

        public int PortionsMin { get; }

        public int PortionsMax { get; }

        public int GoldMinDg { get; }

        public int GoldMaxDg { get; }
    }
}
