using System.Globalization;
using System.Text;

namespace GoldTon.UI
{
    /// <summary>
    /// Display formatting for the economy: gold is shown in whole kilograms (v2.30: 1 kg = 10 dg, so the smallest
    /// positive amount is "1 кг" instead of "0,001 кг"; 1 kg of gold pays 1 coin, keeping all prices/balance intact),
    /// money is shown in coins with grouped thousands.
    /// </summary>
    public static class HudFormatting
    {
        public const long DgPerKilogram = 10L;

        /// <summary>Gold in whole kilograms with the unit: "0 кг", "1 кг", "30 кг", "60 000 кг".</summary>
        public static string FormatGoldKg(long goldDg)
        {
            return FormatGoldKgNumber(goldDg) + " кг";
        }

        /// <summary>Gold in whole kilograms without the unit (for big HUD numbers that print "кг" separately).</summary>
        public static string FormatGoldKgNumber(long goldDg)
        {
            if (goldDg <= 0L)
            {
                return "0";
            }

            long kg = (goldDg + (DgPerKilogram / 2L)) / DgPerKilogram;
            // Any positive amount of gold is shown as at least 1 kg (never as fractions like 0,001 кг).
            if (kg < 1L)
            {
                kg = 1L;
            }

            return FormatInteger(kg);
        }

        /// <summary>Money (coins) with grouped thousands: "0", "24", "1 234", "30 566".</summary>
        public static string FormatMoney(long coins)
        {
            return FormatInteger(coins);
        }

        /// <summary>Legacy alias: gold compact display is now always kilograms.</summary>
        public static string FormatGoldCompact(long goldDg)
        {
            return FormatGoldKg(goldDg);
        }

        /// <summary>Legacy decimal-grams formatter kept for old tests and logs ("273,8").</summary>
        public static string FormatGrams(long goldDg)
        {
            bool isNegative = goldDg < 0;
            long absolute = isNegative ? -goldDg : goldDg;
            long whole = absolute / 10L;
            long fraction = absolute % 10L;
            var builder = new StringBuilder();
            if (isNegative)
            {
                builder.Append('-');
            }

            builder.Append(FormatInteger(whole));
            builder.Append(',');
            builder.Append(fraction.ToString(CultureInfo.InvariantCulture));
            return builder.ToString();
        }

        public static string FormatMeters(double meters)
        {
            int tenths = (int)System.Math.Round(System.Math.Max(0.0, meters) * 10.0);
            return $"{tenths / 10},{tenths % 10}";
        }

        public static string FormatInteger(long value)
        {
            bool isNegative = value < 0;
            long absolute = isNegative ? -value : value;
            string digits = absolute.ToString(CultureInfo.InvariantCulture);
            var builder = new StringBuilder(digits.Length + (digits.Length / 3) + 1);
            if (isNegative)
            {
                builder.Append('-');
            }

            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && ((digits.Length - i) % 3) == 0)
                {
                    builder.Append(' ');
                }

                builder.Append(digits[i]);
            }

            return builder.ToString();
        }
    }
}
