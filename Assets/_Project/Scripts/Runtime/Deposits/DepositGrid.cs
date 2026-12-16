using System;
using GoldTon.Economy;

namespace GoldTon.Deposits
{
    /// <summary>Rock type of a deposit (GDD 6.2). MVP uses Sand / Gravel; the full version adds clay, dense gravel and pebbles.</summary>
    public enum DepositMaterial
    {
        Sand = 0,
        Gravel = 1,
        Clay = 2,
        DenseGravel = 3,
        Pebbles = 4
    }

    public readonly struct DepositCell
    {
        public DepositCell(int portionsRemaining, int portionGoldDg, DepositMaterial material = DepositMaterial.Sand, bool isHard = false)
        {
            PortionsRemaining = portionsRemaining;
            PortionGoldDg = portionGoldDg;
            Material = material;
            IsHard = isHard;
        }

        public int PortionsRemaining { get; }

        public int PortionGoldDg { get; }

        public DepositMaterial Material { get; }

        /// <summary>True while clay / dense gravel has not been softened by the hydromonitor (or ejector air blast) yet.</summary>
        public bool IsHard { get; }

        public int GoldRemainingDg => PortionsRemaining * PortionGoldDg;

        public bool IsEmpty => PortionsRemaining <= 0;
    }

    /// <summary>
    /// Deterministic cell grid of a deposit. A cell holds 3-4 pan portions of equal gold;
    /// a pan takes 1 portion, a shovel load takes up to 2 portions (the tail may be 1).
    /// Clay and dense gravel start hard: tools cannot take them until the cell is softened.
    /// </summary>
    public sealed class DepositGrid
    {
        private readonly int[] _portionsRemaining;
        private readonly int[] _portionGoldDg;
        private readonly bool[] _softened;

        public DepositGrid(
            int columns,
            int rows,
            int seed,
            int portionsMin,
            int portionsMax,
            int portionGoldMinDg,
            int portionGoldMaxDg,
            DepositMaterial material = DepositMaterial.Sand)
        {
            if (columns <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(columns));
            }

            if (rows <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rows));
            }

            if (portionsMin <= 0 || portionsMax < portionsMin)
            {
                throw new ArgumentOutOfRangeException(nameof(portionsMin));
            }

            if (portionGoldMinDg <= 0 || portionGoldMaxDg < portionGoldMinDg)
            {
                throw new ArgumentOutOfRangeException(nameof(portionGoldMinDg));
            }

            Columns = columns;
            Rows = rows;
            Seed = seed;
            Material = material;
            _portionsRemaining = new int[columns * rows];
            _portionGoldDg = new int[columns * rows];
            _softened = new bool[columns * rows];

            var random = new Random(seed);
            for (int i = 0; i < _portionsRemaining.Length; i++)
            {
                _portionsRemaining[i] = random.Next(portionsMin, portionsMax + 1);
                _portionGoldDg[i] = random.Next(portionGoldMinDg, portionGoldMaxDg + 1);
                RemainingGoldDg += (long)_portionsRemaining[i] * _portionGoldDg[i];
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

        public int Columns { get; }

        public int Rows { get; }

        public int Seed { get; }

        public DepositMaterial Material { get; }

        /// <summary>Clay and dense gravel start compact and have to be softened before any tool can take them.</summary>
        public bool IsSoftenableMaterial => Material == DepositMaterial.Clay || Material == DepositMaterial.DenseGravel;

        public int CellCount => _portionsRemaining.Length;

        public long RemainingGoldDg { get; private set; }

        public bool IsEmpty => RemainingGoldDg == 0;

        public DepositCell GetCell(int cellIndex)
        {
            ValidateIndex(cellIndex);
            bool isHard = IsSoftenableMaterial && !_softened[cellIndex];
            return new DepositCell(_portionsRemaining[cellIndex], _portionGoldDg[cellIndex], Material, isHard);
        }

        /// <summary>True while this cell still needs the hydromonitor (or ejector air blast for dense gravel) before it can be worked.</summary>
        public bool IsHardAt(int cellIndex)
        {
            ValidateIndex(cellIndex);
            return IsSoftenableMaterial && !_softened[cellIndex];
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
            if (!IsSoftenableMaterial || _softened[cellIndex] || _portionsRemaining[cellIndex] <= 0)
            {
                return false;
            }

            _softened[cellIndex] = true;
            return true;
        }

        /// <summary>Can the pan take a portion from this cell? The pan never takes clay; dense gravel must be softened first.</summary>
        public bool CanPanTake(int cellIndex)
        {
            ValidateIndex(cellIndex);
            if (_portionsRemaining[cellIndex] <= 0 || Material == DepositMaterial.Clay)
            {
                return false;
            }

            return !IsHardAt(cellIndex);
        }

        /// <summary>Can the shovel take a portion from this cell? Hard clay / dense gravel must be softened first; soft clay is fine.</summary>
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
        /// Puts one unwashed pan portion back into the cell (RMB "discard tails"): the finite gold stock is not lost.
        /// </summary>
        public void ReturnPortion(int cellIndex)
        {
            ValidateIndex(cellIndex);
            _portionsRemaining[cellIndex] += 1;
            RemainingGoldDg += _portionGoldDg[cellIndex];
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
                return 0;
            }

            long goldDg = (long)portionsTaken * _portionGoldDg[cellIndex];
            _portionsRemaining[cellIndex] -= portionsTaken;
            RemainingGoldDg -= goldDg;
            return goldDg;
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

        /// <summary>Restores which cells were already softened (save v2). Missing/old data keeps cells hard.</summary>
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
        /// Restores remaining portions per cell from a save (portion gold per cell is deterministic from the seed).
        /// </summary>
        public void RestorePortions(int[] portionsRemaining)
        {
            if (portionsRemaining == null || portionsRemaining.Length != _portionsRemaining.Length)
            {
                throw new ArgumentException("Saved portion count does not match the grid size.", nameof(portionsRemaining));
            }

            long remaining = 0L;
            for (int i = 0; i < _portionsRemaining.Length; i++)
            {
                _portionsRemaining[i] = Math.Max(0, portionsRemaining[i]);
                remaining += (long)_portionsRemaining[i] * _portionGoldDg[i];
            }

            RemainingGoldDg = remaining;
        }

        private void ValidateIndex(int cellIndex)
        {
            if (cellIndex < 0 || cellIndex >= _portionsRemaining.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(cellIndex));
            }
        }
    }
}
