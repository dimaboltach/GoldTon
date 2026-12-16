using System.Globalization;
using System.Text;

namespace GoldTon.UI
{
    /// <summary>
    /// Display formatting for integer gold values: tenths of a gram use a comma, thousands use spaces.
    /// </summary>
    public static class HudFormatting
    {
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

        /// <summary>
        /// Compact gold display with units: grams below 1 kg ("24 г", "168,8 г"), kilograms from 1 kg ("1,2 кг", "30 кг").
        /// Internal amounts stay in tenths of a gram (dg); this is display only.
        /// </summary>
        public static string FormatGoldCompact(long goldDg)
        {
            bool isNegative = goldDg < 0;
            long absolute = isNegative ? -goldDg : goldDg;
            string sign = isNegative ? "-" : string.Empty;
            long wholeGrams = absolute / 10L;
            long fraction = absolute % 10L;
            if (wholeGrams < 1000L)
            {
                string number = fraction == 0L
                    ? wholeGrams.ToString(CultureInfo.InvariantCulture)
                    : wholeGrams.ToString(CultureInfo.InvariantCulture) + "," + fraction.ToString(CultureInfo.InvariantCulture);
                return sign + number + " г";
            }

            double kilograms = absolute / 10000.0;
            string format = kilograms >= 10.0 ? "0.#" : "0.##";
            return sign + kilograms.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',') + " кг";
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
