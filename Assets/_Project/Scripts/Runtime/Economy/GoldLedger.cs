using System;

namespace GoldTon.Economy
{
    /// <summary>
    /// Tracks mined gold in tenths of a gram. Auto-sale: 1 g = 10 dg = 10 coins, so 1 dg = 1 coin.
    /// </summary>
    public sealed class GoldLedger
    {
        public long TotalGoldDg { get; private set; }

        public long Coins => TotalGoldDg;

        /// <summary>
        /// Adds mined gold and returns the new total in dg.
        /// </summary>
        public long AddGold(long goldDg)
        {
            if (goldDg < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(goldDg), "Gold amount must not be negative.");
            }

            if (goldDg == 0)
            {
                return TotalGoldDg;
            }

            TotalGoldDg += goldDg;
            return TotalGoldDg;
        }
    }
}
