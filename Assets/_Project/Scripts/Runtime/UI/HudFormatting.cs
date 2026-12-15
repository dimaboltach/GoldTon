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
