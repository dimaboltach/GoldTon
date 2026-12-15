using System;

namespace GoldTon.Economy
{
    /// <summary>
    /// Integer economy formulas from GDD v1.1 section 15.4. No float/double in gold math.
    /// </summary>
    public static class EconomyRules
    {
        public const int BasisPointsPerHundredPercent = 10000;

        /// <summary>
        /// creditedDg = roundHalfUp(baseDg * (1 + bonusBp / 10000) * (fever ? 1.5 : 1)),
        /// with a minimum of 1 dg when baseDg is positive.
        /// </summary>
        public static long CalculateCreditedDg(long baseDg, int bonusBp, bool hasFever)
        {
            if (baseDg <= 0)
            {
                return 0;
            }

            if (bonusBp < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bonusBp), "Bonus basis points must not be negative.");
            }

            long weight = BasisPointsPerHundredPercent + (long)bonusBp;
            long numerator = baseDg * weight * (hasFever ? 3L : 1L);
            long denominator = BasisPointsPerHundredPercent * (hasFever ? 2L : 1L);
            long rounded = (numerator + (denominator / 2L)) / denominator;
            return Math.Max(1L, rounded);
        }

        /// <summary>
        /// duration = baseDuration / (1 + speedBonusBp / 10000).
        /// </summary>
        public static float CalculateDurationSeconds(float baseDurationSeconds, int speedBonusBp)
        {
            if (baseDurationSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDurationSeconds), "Base duration must be positive.");
            }

            if (speedBonusBp < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(speedBonusBp), "Speed bonus basis points must not be negative.");
            }

            return baseDurationSeconds / (1f + (speedBonusBp / (float)BasisPointsPerHundredPercent));
        }

        /// <summary>
        /// xpFromGold = floor(totalGoldDg / 10).
        /// </summary>
        public static int CalculateXpFromGold(long totalGoldDg)
        {
            if (totalGoldDg <= 0)
            {
                return 0;
            }

            long xp = totalGoldDg / 10L;
            return xp > int.MaxValue ? int.MaxValue : (int)xp;
        }
    }
}
