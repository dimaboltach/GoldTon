using System.Globalization;
using System.Text;

namespace GoldTon.UI
{
    /// <summary>
    /// Display formatting for the economy: gold is shown in kilograms (the player never sees awkward grams),
    /// money is shown in coins with grouped thousands. Internal amounts: gold in dg (10 dg = 1 g, 10 000 dg = 1 kg),
    /// money in whole coins (1 kg of gold = 1 000 coins).
    /// </summary>
    public static class HudFormatting
    {
        public const double DgPerKilogram = 10000.0;

        /// <summary>Gold in kilograms with the unit: "0,030 кг", "0,274 кг", "1,00 кг", "30,6 кг".</summary>
        public static string FormatGoldKg(long goldDg)
        {
            return FormatGoldKgNumber(goldDg) + " кг";
        }

        /// <summary>Gold in kilograms without the unit (for big HUD numbers that print "кг" separately).</summary>
        public static string FormatGoldKgNumber(long goldDg)
        {
            if (goldDg <= 0L)
            {
                return "0,000";
            }

            double kg = goldDg / DgPerKilogram;
            string format = kg >= 10.0 ? "0.0" : (kg >= 1.0 ? "0.00" : "0.000");
            string text = kg.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
            // Very tiny amounts (a single ore chip) still show a positive value instead of 0,000.
            if (text == "0,000")
            {
                text = "0,001";
            }

            return text;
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
