// SPDX-License-Identifier: EPL-1.0
// The parts of java.lang the translated code calls, under their Java names.
using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace JavaShim
{
    public class IllegalArgumentException : ArgumentException
    {
        public IllegalArgumentException() { }
        public IllegalArgumentException(string message) : base(message) { }
        public IllegalArgumentException(string message, Exception inner) : base(message, inner) { }
        public IllegalArgumentException(Exception inner) : base(inner?.Message, inner) { }
    }

    public class IllegalStateException : InvalidOperationException
    {
        public IllegalStateException() { }
        public IllegalStateException(string message) : base(message) { }
        public IllegalStateException(string message, Exception inner) : base(message, inner) { }
    }

    public class UnsupportedOperationException : NotSupportedException
    {
        public UnsupportedOperationException() { }
        public UnsupportedOperationException(string message) : base(message) { }
        public UnsupportedOperationException(string message, Exception inner) : base(message, inner) { }
    }

    public class NullPointerException : NullReferenceException
    {
        public NullPointerException() { }
        public NullPointerException(string message) : base(message) { }
    }

    public class IndexOutOfBoundsException : ArgumentOutOfRangeException
    {
        public IndexOutOfBoundsException() { }
        public IndexOutOfBoundsException(string message) : base(null, message) { }
    }

    public class NumberFormatException : IllegalArgumentException
    {
        public NumberFormatException(string message) : base(message) { }
    }

    public class IOException : Exception
    {
        public IOException() { }
        public IOException(string message) : base(message) { }
        public IOException(string message, Exception inner) : base(message, inner) { }
    }

    public class ParseException : Exception
    {
        public ParseException(string message, int errorOffset) : base(message) { ErrorOffset = errorOffset; }
        public int ErrorOffset { get; }
        public int getErrorOffset() => ErrorOffset;
    }

    public class DateTimeParseException : Exception
    {
        public DateTimeParseException(string message) : base(message) { }
        public DateTimeParseException(string message, string parsedData, int errorIndex) : base(message) { }
    }

    public class DateTimeException : Exception
    {
        public DateTimeException(string message) : base(message) { }
    }

    /// <summary>java.lang.Object methods on every value.</summary>
    public static class ObjectExtensions
    {
        public static bool equals(this object self, object other) => Equals(self, other);
        public static int hashCode(this object self) => self.GetHashCode();
        public static string toString(this object self) => JObjects.toString(self);
        public static string getMessage(this Exception e) => e.Message;
        public static Exception getCause(this Exception e) => e.InnerException;
        public static JClass getClass(this object self) => new JClass(self.GetType());
        public static void printStackTrace(this Exception e) => Console.Error.WriteLine(e);
        public static void addSuppressed(this Exception e, Exception other) { }
    }

    /// <summary>java.lang.Class for X.class literals; Class without type argument stands for Class&lt;?&gt;.</summary>
    public class Class
    {
        public readonly Type Type;
        protected Class(Type type) { Type = type; }
        public string getName() => Type.FullName;
        public string getSimpleName() => Type.Name;
        public bool isInstance(object o) => Type.IsInstanceOfType(o);
        public override bool Equals(object obj) => obj is Class c && c.Type == Type;
        public override int GetHashCode() => Type.GetHashCode();
        public override string ToString() => "class " + Type.FullName;
    }

    public sealed class Class<T> : Class
    {
        public Class() : base(typeof(T)) { }
        public T cast(object o) => (T)o;
    }

    public sealed class JClass
    {
        private readonly Type type;
        public JClass(Type type) { this.type = type; }
        public string getName() => type.FullName;
        public string getSimpleName() => type.Name;
        public string Namespace => type.Namespace;
    }

    /// <summary>java.lang.String methods with Java semantics.</summary>
    public static class StringExtensions
    {
        public static int length(this string s) => s.Length;
        public static bool isEmpty(this string s) => s.Length == 0;
        public static bool isBlank(this string s) => string.IsNullOrWhiteSpace(s);
        public static bool contentEquals(this string s, string other) => string.Equals(s, other, StringComparison.Ordinal);
        public static char charAt(this string s, int i) => s[i];
        public static bool equalsIgnoreCase(this string s, string other) => other != null && string.Equals(s, other, StringComparison.OrdinalIgnoreCase);
        public static int compareTo(this string s, string other) => string.CompareOrdinal(s, other);
        public static int compareToIgnoreCase(this string s, string other) => string.Compare(s, other, StringComparison.OrdinalIgnoreCase);
        public static bool startsWith(this string s, string prefix) => s.StartsWith(prefix, StringComparison.Ordinal);
        public static bool startsWith(this string s, string prefix, int offset) => offset <= s.Length && s.Substring(offset).StartsWith(prefix, StringComparison.Ordinal);
        public static bool endsWith(this string s, string suffix) => s.EndsWith(suffix, StringComparison.Ordinal);
        public static bool contains(this string s, string part) => s.Contains(part, StringComparison.Ordinal);
        public static int indexOf(this string s, string part) => s.IndexOf(part, StringComparison.Ordinal);
        public static int indexOf(this string s, string part, int from) => from >= s.Length ? -1 : s.IndexOf(part, Math.Max(0, from), StringComparison.Ordinal);
        public static int indexOf(this string s, char c) => s.IndexOf(c);
        public static int indexOf(this string s, char c, int from) => from >= s.Length ? -1 : s.IndexOf(c, Math.Max(0, from));
        public static int lastIndexOf(this string s, string part) => s.LastIndexOf(part, StringComparison.Ordinal);
        public static int lastIndexOf(this string s, char c) => s.LastIndexOf(c);
        public static string substring(this string s, int begin) => s.Substring(begin);
        public static string substring(this string s, int begin, int end) => s.Substring(begin, end - begin);
        public static string toLowerCase(this string s) => s.ToLowerInvariant();
        public static string toLowerCase(this string s, Locale l) => s.ToLower(l.Culture);
        public static string toUpperCase(this string s) => s.ToUpperInvariant();
        public static string toUpperCase(this string s, Locale l) => s.ToUpper(l.Culture);
        public static char[] toCharArray(this string s) => s.ToCharArray();
        public static string intern(this string s) => string.Intern(s);
        public static byte[] getBytes(this string s) => Encoding.UTF8.GetBytes(s);

        /// <summary>Java trim: removes every character up to U+0020 at both ends.</summary>
        public static string trim(this string s)
        {
            int start = 0, end = s.Length;
            while (start < end && s[start] <= ' ') start++;
            while (end > start && s[end - 1] <= ' ') end--;
            return s.Substring(start, end - start);
        }

        public static string strip(this string s) => s.Trim();
        public static string stripLeading(this string s) => s.TrimStart();
        public static string stripTrailing(this string s) => s.TrimEnd();
        public static string replace(this string s, string from, string to) => s.Replace(from, to, StringComparison.Ordinal);
        public static string replace(this string s, char from, char to) => s.Replace(from, to);
        public static string replaceAll(this string s, string regex, string replacement) => Pattern.compile(regex).matcher(s).replaceAll(replacement);
        public static string replaceFirst(this string s, string regex, string replacement) => Pattern.compile(regex).matcher(s).replaceFirst(replacement);
        public static bool matches(this string s, string regex) => Pattern.matches(regex, s);
        public static string[] split(this string s, string regex) => Pattern.compile(regex).split(s);
        public static string[] split(this string s, string regex, int limit) => Pattern.compile(regex).split(s, limit);
        public static string repeat(this string s, int count) => string.Concat(Enumerable.Repeat(s, count));
        public static System.Collections.Generic.IEnumerable<string> lines(this string s) => s.Split('\n').Select(l => l.TrimEnd('\r'));
        public static string formatted(this string s, params object[] args) => JString.format(s, args);

        // StringBuilder with Java names.
        public static StringBuilder append(this StringBuilder sb, object value) => sb.Append(value is bool b ? (b ? "true" : "false") : JObjects.toString(value));
        public static StringBuilder append(this StringBuilder sb, char value) => sb.Append(value);
        public static StringBuilder insert(this StringBuilder sb, int index, object value) => sb.Insert(index, JObjects.toString(value));
        public static int length(this StringBuilder sb) => sb.Length;
        public static void setLength(this StringBuilder sb, int length) => sb.Length = length;
        public static StringBuilder deleteCharAt(this StringBuilder sb, int index) => sb.Remove(index, 1);
        public static char charAt(this StringBuilder sb, int index) => sb[index];
        public static bool isEmpty(this StringBuilder sb) => sb.Length == 0;
    }

    public static class JString
    {
        public static string valueOf(object o) => JObjects.toString(o);
        public static string valueOf(char[] chars) => new string(chars);
        public static string join(string separator, System.Collections.Generic.IEnumerable<string> parts) => string.Join(separator, parts);
        public static string join(string separator, params string[] parts) => string.Join(separator, parts);

        /// <summary>The subset of java.util.Formatter the extractors use: %s, %d, %f with precision, %%, %n.</summary>
        public static string format(string fmt, params object[] args)
        {
            var sb = new StringBuilder();
            int argIndex = 0;
            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];
                if (c != '%') { sb.Append(c); continue; }
                int j = i + 1;
                while (j < fmt.Length && "0123456789.,-+#".IndexOf(fmt[j]) >= 0) j++;
                string spec = fmt.Substring(i + 1, j - i - 1);
                char conv = fmt[j];
                i = j;
                switch (conv)
                {
                    case '%': sb.Append('%'); break;
                    case 'n': sb.Append('\n'); break;
                    case 's': sb.Append(JObjects.toString(args[argIndex++])); break;
                    case 'd': sb.Append(Convert.ToInt64(args[argIndex++]).ToString(spec.Contains(',') ? "N0" : "D", CultureInfo.InvariantCulture)); break;
                    case 'f':
                        int dot = spec.IndexOf('.');
                        int precision = dot >= 0 ? int.Parse(spec.Substring(dot + 1)) : 6;
                        sb.Append(Convert.ToDouble(args[argIndex++]).ToString((spec.Contains(',') ? "N" : "F") + precision, CultureInfo.InvariantCulture));
                        break;
                    default: throw new NotSupportedException("format %" + conv);
                }
            }
            return sb.ToString();
        }
    }

    public static class JMath
    {
        /// <summary>Java Math.round: rounds half up (towards positive infinity).</summary>
        public static long round(double d) => (long)Math.Floor(d + 0.5d);
        public static int round(float f) => (int)Math.Floor(f + 0.5f);
        public static long abs(long v) => Math.Abs(v);
        public static int abs(int v) => Math.Abs(v);
        public static double abs(double v) => Math.Abs(v);
        public static long min(long a, long b) => Math.Min(a, b);
        public static int min(int a, int b) => Math.Min(a, b);
        public static double min(double a, double b) => Math.Min(a, b);
        public static long max(long a, long b) => Math.Max(a, b);
        public static int max(int a, int b) => Math.Max(a, b);
        public static double max(double a, double b) => Math.Max(a, b);
        public static double pow(double a, double b) => Math.Pow(a, b);
        public static double floor(double a) => Math.Floor(a);
        public static double ceil(double a) => Math.Ceiling(a);
    }

    public static class JInteger
    {
        public static int parseInt(string s) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : throw new NumberFormatException("For input string: \"" + s + "\"");
        public static int? valueOf(string s) => parseInt(s);
        public static int? valueOf(int i) => i;
        public static string toString(int i) => i.ToString(CultureInfo.InvariantCulture);
        public static int compare(int a, int b) => a.CompareTo(b);
        public const int MAX_VALUE = int.MaxValue;
        public const int MIN_VALUE = int.MinValue;
    }

    /// <summary>The constants of java.lang.Long.</summary>
    public static class Long
    {
        public const long MAX_VALUE = long.MaxValue;
        public const long MIN_VALUE = long.MinValue;
    }

    public static class JLong
    {
        public static long parseLong(string s) => long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : throw new NumberFormatException("For input string: \"" + s + "\"");
        public static long? valueOf(string s) => parseLong(s);
        public static long? valueOf(long l) => l;
        public static string toString(long l) => l.ToString(CultureInfo.InvariantCulture);
        public static int compare(long a, long b) => a.CompareTo(b);
        public static int signum(long l) => Math.Sign(l);
        public const long MAX_VALUE = long.MaxValue;
        public const long MIN_VALUE = long.MinValue;
    }

    public static class JDouble
    {
        public static double parseDouble(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : throw new NumberFormatException("For input string: \"" + s + "\"");
        public static double? valueOf(string s) => parseDouble(s);
        public static double? valueOf(double d) => d;
        public static string toString(double d) => JObjects.toString(d);
        public static int compare(double a, double b) => a.CompareTo(b);
        public static bool isNaN(double d) => double.IsNaN(d);
    }

    public static class JBoolean
    {
        /// <summary>Java reads a system property of this name; there are none here.</summary>
        public static bool getBoolean(string name) => false;
        public static bool parseBoolean(string s) => "true".Equals(s, StringComparison.OrdinalIgnoreCase);
        public static bool? valueOf(bool b) => b;
        public static bool? valueOf(string s) => parseBoolean(s);
        public static string toString(bool b) => b ? "true" : "false";
        public static readonly bool? TRUE = true;
        public static readonly bool? FALSE = false;
    }

    public static class JCharacter
    {
        public static bool isDigit(char c) => char.IsDigit(c);
        public static bool isLetter(char c) => char.IsLetter(c);
        public static bool isLetterOrDigit(char c) => char.IsLetterOrDigit(c);
        public static bool isWhitespace(char c) => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\u000B' || (char.IsWhiteSpace(c) && c != ' ' && c != ' ' && c != ' ');
        public static bool isSpaceChar(char c) => char.GetUnicodeCategory(c) is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
        public static bool isUpperCase(char c) => char.IsUpper(c);
        public static bool isLowerCase(char c) => char.IsLower(c);
        public static char toUpperCase(char c) => char.ToUpperInvariant(c);
        public static char toLowerCase(char c) => char.ToLowerInvariant(c);
        public static int getNumericValue(char c) => (int)char.GetNumericValue(c);
    }

    public static class JObjects
    {
        public static T requireNonNull<T>(T value) => value == null ? throw new NullPointerException() : value;
        public static T requireNonNull<T>(T value, string message) => value == null ? throw new NullPointerException(message) : value;
        public static bool equals(object a, object b) => Equals(a, b);
        public static int hash(params object[] values) => values.Aggregate(1, (h, v) => 31 * h + (v?.GetHashCode() ?? 0));
        public static int hashCode(object o) => o?.GetHashCode() ?? 0;
        public static bool isNull(object o) => o == null;
        public static bool nonNull(object o) => o != null;
        public static string toString(object o, string nullDefault) => o == null ? nullDefault : toString(o);
        public static T requireNonNullElse<T>(T value, T other) => value != null ? value : other;

        /// <summary>Java's String.valueOf for any value: "null", "true"/"false", numbers in invariant form.</summary>
        public static string toString(object o)
        {
            switch (o)
            {
                case null: return "null";
                case string s: return s;
                case bool b: return b ? "true" : "false";
                case double d: return JavaDoubleToString(d);
                case float f: return JavaDoubleToString(f);
                case IFormattable fm: return fm.ToString(null, CultureInfo.InvariantCulture);
                default: return o.ToString();
            }
        }

        private static string JavaDoubleToString(double d)
        {
            if (double.IsNaN(d)) return "NaN";
            if (double.IsInfinity(d)) return d > 0 ? "Infinity" : "-Infinity";
            var abs = Math.Abs(d);
            if (abs != 0 && (abs < 1e-3 || abs >= 1e7))
            {
                var s = d.ToString("R", CultureInfo.InvariantCulture).Replace("E+", "E");
                if (!s.Contains('.') ) s = s.Replace("E", ".0E");
                return s;
            }
            var r = d.ToString("R", CultureInfo.InvariantCulture);
            return r.Contains('.') ? r : r + ".0";
        }
    }

    public static class PortfolioLogShim
    {
    }
}

namespace JavaShim
{
    public class RuntimeException : Exception
    {
        public RuntimeException() { }
        public RuntimeException(string message) : base(message) { }
        public RuntimeException(string message, Exception inner) : base(message, inner) { }
    }
}
