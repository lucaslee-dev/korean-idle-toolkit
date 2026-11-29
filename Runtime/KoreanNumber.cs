using System;
using System.Globalization;

namespace KoreanIdleToolkit
{
    /// <summary>
    /// Formats large numbers with Korean units (만, 억, 조, 경, 해) the way Korean idle and RPG games display them.
    /// Display only: keep real balances as numbers and never parse these strings back.
    /// </summary>
    public static class KoreanNumber
    {
        private static readonly string[] Units = { "만", "억", "조", "경", "해" };
        private static readonly double[] Divisors = { 1e4, 1e8, 1e12, 1e16, 1e20 };

        /// <summary>
        /// Values below this are shown in full with comma grouping (e.g. 999,999). Default: 1,000,000.
        /// </summary>
        public static long ExactBelow = 1000000L;

        /// <summary>
        /// Formats an exact amount such as currency. Truncates (never rounds up) to at most four significant digits,
        /// so the screen never shows more than the player owns. 17,225,000 → "1,722만", 352,000,000 → "3.52억".
        /// </summary>
        public static string Format(long value)
        {
            if (value == long.MinValue) return Format((double)value);
            bool negative = value < 0;
            long abs = negative ? -value : value;
            if (abs < ExactBelow) return value.ToString("N0", CultureInfo.InvariantCulture);
            for (int i = Divisors.Length - 1; i >= 0; i--)
            {
                decimal divisor = (decimal)Divisors[i];
                if (abs < divisor) continue;
                decimal amount = abs / divisor;
                decimal precision = amount < 10 ? 1000 : amount < 100 ? 100 : amount < 1000 ? 10 : 1;
                decimal truncated = decimal.Truncate(amount * precision) / precision;
                return (negative ? "-" : "") + truncated.ToString("#,0.###", CultureInfo.InvariantCulture) + Units[i];
            }
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Formats a large floating-point value such as damage or combat power.
        /// 12,345 → "1.2만", 59,018,000 → "5,902만". Values of 10^24 and above use scientific notation.
        /// </summary>
        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "—";
            double abs = Math.Abs(value);
            if (abs >= 1e24) return value.ToString("0.0E0", CultureInfo.InvariantCulture);
            for (int i = Divisors.Length - 1; i >= 0; i--)
            {
                if (abs < Divisors[i]) continue;
                double amount = value / Divisors[i];
                // Four digits never carry a decimal: "5902만", not "5901.8만".
                string pattern = abs >= Divisors[i] * 1000d ? "#,0" : "0.#";
                return amount.ToString(pattern, CultureInfo.InvariantCulture) + Units[i];
            }
            return value.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
