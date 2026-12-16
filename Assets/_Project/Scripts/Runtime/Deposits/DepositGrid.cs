using System;
using GoldTon.Economy;

namespace GoldTon.Deposits
{
    public readonly struct DepositCell
    {
        public DepositCell(int portionsRemaining, int portionGoldDg)
        {
            PortionsRemaining = portionsRemaining;
            PortionGoldDg = portionGoldDg;
        }

        public int PortionsRemaining { get; }

        public int PortionGoldDg { get; }

        public int GoldRemainingDg => PortionsRemaining * PortionGoldDg;

        public bool IsEmpty => PortionsRemaining <= 0;
    }

    /// <summary>
    /// Deterministic cell grid of a deposit. A cell holds 3-4 pan portions of equal gold;
    /// a pan takes 1 portion, a shovel load takes up to 2 portions (the tail may be 1).
    /// </summary>
    public sealed class DepositGrid
    {
        private readonly int[] _portionsRemaining;
        private readonly int[] _portionGoldDg;

        public DepositGrid(
            int columns,
            int rows,
            int seed,
            int portionsMin,
            int portionsMax,
            int portionGoldMinDg,
            int portionGoldMaxDg)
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
            _portionsRemaining = new int[columns * rows];
            _portionGoldDg = new int[columns * rows];

            var random = new Random(seed);
            for (int i = 0; i < _portionsRemaining.Length; i++)
            {
                _portionsRemaining[i] = random.Next(portionsMin, portionsMax + 1);
                _portionGoldDg[i] = random.Next(portionGoldMinDg, portionGoldMaxDg + 1);
                RemainingGoldDg += (long)_portionsRemaining[i] * _portionGoldDg[i];
            }
        }

        public static DepositGrid Create(int columns, int rows, int seed, BalanceConfig balance)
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
                balance.CellPortionGoldMaxDg);
        }

        public int Columns { get; }

        public int Rows { get; }

        public int Seed { get; }

        public int CellCount => _portionsRemaining.Length;

        public long RemainingGoldDg { get; private set; }

        public bool IsEmpty => RemainingGoldDg == 0;

        public DepositCell GetCell(int cellIndex)
        {
            ValidateIndex(cellIndex);
            return new DepositCell(_portionsRemaining[cellIndex], _portionGoldDg[cellIndex]);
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
