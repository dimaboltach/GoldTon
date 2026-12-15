using System;

namespace GoldTon.Economy
{
    /// <summary>
    /// Tracks mined gold in tenths of a gram (dg), the cumulative "Намыто" counter and the spendable coin balance.
    /// Auto-sale: 1 g = 10 dg = 10 coins, so 1 dg = 1 coin. Spending coins never reduces the mined total.
    /// </summary>
    public sealed class GoldLedger
    {
        private long _coins;

        public long TotalGoldDg { get; private set; }

        /// <summary>
        /// Spendable coins: credited by mined gold, reduced only by purchases.
        /// </summary>
        public long Coins => _coins;

        /// <summary>
        /// Adds mined gold (auto-sold into coins) and returns the new cumulative total in dg.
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
            _coins += goldDg;
            return TotalGoldDg;
        }

        public bool CanAfford(long priceCoins)
        {
            return priceCoins >= 0 && _coins >= priceCoins;
        }

        /// <summary>
        /// Spends coins on an upgrade. Returns false when the balance is not enough; the total mined gold is untouched.
        /// </summary>
        public bool TrySpendCoins(long priceCoins)
        {
            if (priceCoins < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(priceCoins), "Price must not be negative.");
            }

            if (priceCoins > _coins)
            {
                return false;
            }

            _coins -= priceCoins;
            return true;
        }
    }
}
