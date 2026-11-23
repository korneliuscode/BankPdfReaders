// SPDX-License-Identifier: EPL-1.0
// java.math.BigDecimal on System.Decimal, and the java.text number and message formats.
using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace JavaShim
{
    public enum RoundingMode { UP, DOWN, CEILING, FLOOR, HALF_UP, HALF_DOWN, HALF_EVEN, UNNECESSARY }

    public sealed class MathContext
    {
        public static readonly MathContext DECIMAL32 = new MathContext(7, RoundingMode.HALF_EVEN);
        public static readonly MathContext DECIMAL64 = new MathContext(16, RoundingMode.HALF_EVEN);
        public static readonly MathContext DECIMAL128 = new MathContext(34, RoundingMode.HALF_EVEN);
        public static readonly MathContext UNLIMITED = new MathContext(0, RoundingMode.HALF_UP);
        public readonly int Precision;
        public readonly RoundingMode Mode;
        public MathContext(int precision) : this(precision, RoundingMode.HALF_UP) { }
        public MathContext(int precision, RoundingMode mode) { Precision = precision; Mode = mode; }
        public int getPrecision() => Precision;
        public RoundingMode getRoundingMode() => Mode;
    }

    /// <summary>BigDecimal with the Java API. System.Decimal holds 28 significant digits, enough for amounts, shares and rates.</summary>
    public sealed class BigDecimal : IComparable<BigDecimal>
    {
        public static readonly BigDecimal ZERO = new BigDecimal(0m);
        public static readonly BigDecimal ONE = new BigDecimal(1m);
        public static readonly BigDecimal TEN = new BigDecimal(10m);
        public static readonly BigDecimal TWO = new BigDecimal(2m);

        public readonly decimal Value;

        public BigDecimal(decimal value) { Value = value; }
        public BigDecimal(string value) : this(ParseJava(value)) { }
        public BigDecimal(int value) : this((decimal)value) { }
        public BigDecimal(long value) : this((decimal)value) { }
        public BigDecimal(double value) : this((decimal)value) { }

        private static decimal ParseJava(string s)
        {
            if (s == null) throw new NullPointerException();
            if (decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
            throw new NumberFormatException("Character array is missing \"exponent\" mark 'e' or 'E'.");
        }

        public static BigDecimal valueOf(long value) => new BigDecimal((decimal)value);
        public static BigDecimal valueOf(long unscaled, int scale) => new BigDecimal(unscaled / Pow10(scale));
        /// <summary>Like Java: the canonical string of the double, so 0.1 stays 0.1.</summary>
        public static BigDecimal valueOf(double value) => new BigDecimal(decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture));

        private static decimal Pow10(int n) { decimal r = 1m; for (int i = 0; i < Math.Abs(n); i++) r *= 10m; return n >= 0 ? r : 1m / r; }

        public BigDecimal add(BigDecimal o) => new BigDecimal(Value + o.Value);
        public BigDecimal subtract(BigDecimal o) => new BigDecimal(Value - o.Value);
        public BigDecimal multiply(BigDecimal o) => new BigDecimal(Value * o.Value);
        public BigDecimal multiply(BigDecimal o, MathContext mc) => new BigDecimal(Value * o.Value).round(mc);
        public BigDecimal divide(BigDecimal o) => o.Value == 0 ? throw new ArithmeticException("/ by zero") : new BigDecimal(Value / o.Value);
        public BigDecimal divide(BigDecimal o, MathContext mc) => o.Value == 0 ? throw new ArithmeticException("Division by zero") : new BigDecimal(Value / o.Value).round(mc);
        public BigDecimal divide(BigDecimal o, int scale, RoundingMode mode) => o.Value == 0 ? throw new ArithmeticException("Division by zero") : new BigDecimal(Value / o.Value).setScale(scale, mode);
        public BigDecimal divide(BigDecimal o, RoundingMode mode) => divide(o, scale(), mode);
        public BigDecimal negate() => new BigDecimal(-Value);
        public BigDecimal abs() => new BigDecimal(Math.Abs(Value));
        public BigDecimal pow(int n) { decimal r = 1m; for (int i = 0; i < n; i++) r *= Value; return new BigDecimal(r); }
        public BigDecimal max(BigDecimal o) => Value >= o.Value ? this : o;
        public BigDecimal min(BigDecimal o) => Value <= o.Value ? this : o;
        public BigDecimal movePointLeft(int n) => new BigDecimal(Value / Pow10(n));
        public BigDecimal movePointRight(int n) => new BigDecimal(Value * Pow10(n));
        public BigDecimal scaleByPowerOfTen(int n) => movePointRight(n);
        public BigDecimal stripTrailingZeros() => new BigDecimal(Value / 1.0000000000000000000000000000m);
        public int signum() => Math.Sign(Value);
        public int scale() => (decimal.GetBits(Value)[3] >> 16) & 0xFF;
        public int precision() { var digits = Math.Abs(Value).ToString(CultureInfo.InvariantCulture).Replace(".", "").TrimStart('0'); return Math.Max(1, digits.Length); }
        public int compareTo(BigDecimal o) => Value.CompareTo(o.Value);
        public int CompareTo(BigDecimal o) => compareTo(o);
        public long longValue() => (long)decimal.Truncate(Value);
        public long longValueExact() => Value == decimal.Truncate(Value) ? (long)Value : throw new ArithmeticException("Rounding necessary");
        public int intValue() => (int)decimal.Truncate(Value);
        public double doubleValue() => (double)Value;
        public string toPlainString() => Value.ToString(CultureInfo.InvariantCulture);
        public override string ToString() => toPlainString();
        public override bool Equals(object obj) => obj is BigDecimal o && o.Value == Value && o.scale() == scale();
        public override int GetHashCode() => Value.GetHashCode();

        public BigDecimal setScale(int newScale) => setScale(newScale, RoundingMode.UNNECESSARY);

        public BigDecimal setScale(int newScale, RoundingMode mode)
        {
            decimal rounded = Round(Value, newScale, mode);
            // Pad to the requested scale, as Java keeps trailing zeros.
            return new BigDecimal(decimal.Parse(rounded.ToString("F" + newScale, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
        }

        public BigDecimal round(MathContext mc)
        {
            if (mc.Precision == 0 || Value == 0) return this;
            int intDigits = (int)Math.Floor(Math.Log10((double)Math.Abs(Value))) + 1;
            int decimals = mc.Precision - intDigits;
            if (decimals >= scale()) return this;
            if (decimals < 0) { var p = Pow10(-decimals); return new BigDecimal(Round(Value / p, 0, mc.Mode) * p); }
            return new BigDecimal(Round(Value, decimals, mc.Mode));
        }

        internal static decimal Round(decimal v, int decimals, RoundingMode mode)
        {
            switch (mode)
            {
                case RoundingMode.HALF_UP: return Math.Round(v, decimals, MidpointRounding.AwayFromZero);
                case RoundingMode.HALF_EVEN: return Math.Round(v, decimals, MidpointRounding.ToEven);
                case RoundingMode.DOWN: return Math.Round(v, decimals, MidpointRounding.ToZero);
                case RoundingMode.FLOOR: return Math.Round(v, decimals, MidpointRounding.ToNegativeInfinity);
                case RoundingMode.CEILING: return Math.Round(v, decimals, MidpointRounding.ToPositiveInfinity);
                case RoundingMode.UP: return v >= 0 ? Math.Round(v, decimals, MidpointRounding.ToPositiveInfinity) : Math.Round(v, decimals, MidpointRounding.ToNegativeInfinity);
                case RoundingMode.HALF_DOWN:
                    var p = Pow10(decimals);
                    var scaled = v * p;
                    var floor = decimal.Truncate(scaled);
                    var frac = Math.Abs(scaled - floor);
                    return (frac > 0.5m ? floor + Math.Sign(scaled) : floor) / p;
                case RoundingMode.UNNECESSARY:
                    var r = Math.Round(v, decimals);
                    if (r != v) throw new ArithmeticException("Rounding necessary");
                    return r;
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
    }

    /// <summary>The value DecimalFormat.parse returns.</summary>
    public sealed class JNumber
    {
        private readonly double value;
        private readonly long? integral;
        public JNumber(double value, long? integral) { this.value = value; this.integral = integral; }
        public double doubleValue() => value;
        public long longValue() => integral ?? (long)value;
        public int intValue() => (int)longValue();
        public override string ToString() => integral.HasValue ? integral.Value.ToString(CultureInfo.InvariantCulture) : JObjects.toString(value);
    }

    public sealed class DecimalFormatSymbols
    {
        private char decimalSeparator;
        private char groupingSeparator;
        public DecimalFormatSymbols() : this(Locale.getDefault()) { }
        public DecimalFormatSymbols(Locale locale)
        {
            var nf = locale.Culture.NumberFormat;
            decimalSeparator = nf.NumberDecimalSeparator[0];
            groupingSeparator = nf.NumberGroupSeparator.Length > 0 ? nf.NumberGroupSeparator[0] : ',';
            // Java uses U+00A0 or U+202F for French grouping; ICU on .NET may report U+202F as well.
        }
        public static DecimalFormatSymbols getInstance(Locale locale) => new DecimalFormatSymbols(locale);
        public char getDecimalSeparator() => decimalSeparator;
        public char getGroupingSeparator() => groupingSeparator;
        public void setDecimalSeparator(char c) => decimalSeparator = c;
        public void setGroupingSeparator(char c) => groupingSeparator = c;
        public char getMinusSign() => '-';
    }

    public abstract class NumberFormat
    {
        public abstract JNumber parse(string text);
        public static NumberFormat getInstance() => new DecimalFormat(new DecimalFormatSymbols(Locale.getDefault()));
        public static NumberFormat getInstance(Locale locale) => new DecimalFormat(new DecimalFormatSymbols(locale));
        public static NumberFormat getNumberInstance(Locale locale) => getInstance(locale);
    }

    /// <summary>
    /// The parse behaviour of java.text.DecimalFormat: reads from the start of the text and stops at
    /// the first character that cannot belong to the number; grouping separators are accepted anywhere
    /// in the integer part; a missing number throws ParseException.
    /// </summary>
    public sealed class DecimalFormat : NumberFormat
    {
        private DecimalFormatSymbols symbols;
        private bool parseBigDecimal;
        public DecimalFormat(DecimalFormatSymbols symbols) { this.symbols = symbols; }
        public DecimalFormat(string pattern) : this(new DecimalFormatSymbols()) { }
        public DecimalFormat(string pattern, DecimalFormatSymbols symbols) : this(symbols) { }
        public void setDecimalFormatSymbols(DecimalFormatSymbols s) => symbols = s;
        public DecimalFormatSymbols getDecimalFormatSymbols() => symbols;
        public void setParseBigDecimal(bool b) => parseBigDecimal = b;
        public void setGroupingUsed(bool b) { }

        public override JNumber parse(string text)
        {
            char dec = symbols.getDecimalSeparator(), grp = symbols.getGroupingSeparator();
            int i = 0;
            bool negative = false;
            if (i < text.Length && text[i] == '-') { negative = true; i++; }
            var digits = new StringBuilder();
            bool any = false, inFraction = false;
            for (; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '0' && c <= '9') { digits.Append(c); any = true; }
                else if (c == dec && !inFraction) { inFraction = true; digits.Append('.'); }
                else if (c == grp && !inFraction && any) { }
                else if ((c == 'E') && any && i + 1 < text.Length && (char.IsDigit(text[i + 1]) || (text[i + 1] == '-' && i + 2 < text.Length && char.IsDigit(text[i + 2]))))
                {
                    int j = i + 1;
                    var exp = new StringBuilder();
                    if (text[j] == '-') { exp.Append('-'); j++; }
                    while (j < text.Length && char.IsDigit(text[j])) exp.Append(text[j++]);
                    digits.Append('E').Append(exp);
                    break;
                }
                else break;
            }
            if (!any) throw new ParseException("Unparseable number: \"" + text + "\"", 0);
            var s = digits.ToString().TrimEnd('.');
            double v = double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (negative) v = -v;
            long? integral = null;
            if (!s.Contains('.') && !s.Contains('E') && long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var l)) integral = negative ? -l : l;
            else if (v == Math.Floor(v) && Math.Abs(v) < 9e15) integral = (long)v;
            return new JNumber(v, integral);
        }

        public string format(double value) => value.ToString("#,##0.###", new NumberFormatInfo { NumberDecimalSeparator = symbols.getDecimalSeparator().ToString(), NumberGroupSeparator = symbols.getGroupingSeparator().ToString() });
        public string format(long value) => format((double)value);
    }

    public static class MessageFormat
    {
        /// <summary>Java MessageFormat for {n} placeholders; '' is a single quote, text in single quotes is literal.</summary>
        public static string format(string pattern, params object[] args)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i];
                if (c == '\'')
                {
                    if (i + 1 < pattern.Length && pattern[i + 1] == '\'') { sb.Append('\''); i++; continue; }
                    int close = pattern.IndexOf('\'', i + 1);
                    if (close < 0) { sb.Append(pattern, i + 1, pattern.Length - i - 1); break; }
                    sb.Append(pattern, i + 1, close - i - 1);
                    i = close;
                }
                else if (c == '{')
                {
                    int close = pattern.IndexOf('}', i);
                    var spec = pattern.Substring(i + 1, close - i - 1).Split(',');
                    int index = int.Parse(spec[0].Trim(), CultureInfo.InvariantCulture);
                    object arg = index < args.Length ? args[index] : null;
                    sb.Append(arg switch
                    {
                        null => "null",
                        long or int => Convert.ToInt64(arg).ToString("#,##0", CultureInfo.GetCultureInfo("en-US")),
                        double d => d.ToString("#,##0.###", CultureInfo.GetCultureInfo("en-US")),
                        _ => JObjects.toString(arg),
                    });
                    i = close;
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
