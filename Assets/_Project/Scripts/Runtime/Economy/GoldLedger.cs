using System;

namespace GoldTon.Economy
{
    /// <summary>
    /// Tracks mined gold in tenths of a gram (dg, shown to the player in kilograms) and the money balance in coins.
    /// Gold and money are separate: the player is paid coins for the gold sold to the company (1 kg = 1 000 coins,
    /// i.e. 1 coin per 10 dg). Upgrades cost coins; spending coins never reduces the mined gold total.
    /// </summary>
    public sealed class GoldLedger
    {
        private long _coins;

        public long TotalGoldDg { get; private set; }

        /// <summary>
        /// Spendable money (coins): credited when gold is sold, reduced only by purchases.
        /// </summary>
        public long Coins => _coins;

        /// <summary>Adds mined gold to the cumulative total without paying any money.</summary>
        public long AddGold(long goldDg)
        {
            if (goldDg < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(goldDg), "Gold amount must not be negative.");
            }

            TotalGoldDg += goldDg;
            return TotalGoldDg;
        }

        /// <summary>Adds sold gold and pays the money equivalent into the wallet.</summary>
        public long AddGoldSold(long goldDg)
        {
            if (goldDg < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(goldDg), "Gold amount must not be negative.");
            }

            TotalGoldDg += goldDg;
            _coins += EconomyRules.GoldToMoney(goldDg);
            return TotalGoldDg;
        }

        /// <summary>Adds money directly (QA, tests, bonuses).</summary>
        public void AddMoney(long coins)
        {
            if (coins < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(coins), "Money amount must not be negative.");
            }

            _coins += coins;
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

        /// <summary>Restores a saved ledger state (total mined gold and spendable coins).</summary>
        public void Restore(long totalGoldDg, long coins)
        {
            if (totalGoldDg < 0 || coins < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalGoldDg), "Saved gold must not be negative.");
            }

            TotalGoldDg = totalGoldDg;
            _coins = coins;
        }
    }
}
