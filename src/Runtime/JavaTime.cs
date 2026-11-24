// SPDX-License-Identifier: EPL-1.0
// java.time and java.util.Locale with the behaviour the extractors rely on: strict parsing of
// DateTimeFormatter patterns (d, dd, M, MM, MMM, MMMM, L…, yy, yyyy, u…, H, HH, h, hh, m, mm, s, ss, a)
// with locale month names, case-insensitive when the formatter asks for it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace JavaShim
{
    public sealed class Locale
    {
        public readonly CultureInfo Culture;
        private readonly string language, country;

        private Locale(string language, string country)
        {
            this.language = language ?? "";
            this.country = country ?? "";
            var name = this.country.Length > 0 ? this.language + "-" + this.country : this.language;
            try { Culture = name.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name); }
            catch (CultureNotFoundException) { Culture = CultureInfo.InvariantCulture; }
        }

        public static readonly Locale ROOT = new Locale("", "");
        public static readonly Locale GERMANY = new Locale("de", "DE");
        public static readonly Locale GERMAN = new Locale("de", "");
        public static readonly Locale US = new Locale("en", "US");
        public static readonly Locale UK = new Locale("en", "GB");
        public static readonly Locale ENGLISH = new Locale("en", "");
        public static readonly Locale FRENCH = new Locale("fr", "");
        public static readonly Locale FRANCE = new Locale("fr", "FR");
        public static readonly Locale ITALY = new Locale("it", "IT");
        public static readonly Locale ITALIAN = new Locale("it", "");
        public static readonly Locale CANADA = new Locale("en", "CA");
        public static readonly Locale CANADA_FRENCH = new Locale("fr", "CA");

        public static Locale of(string language) => new Locale(language, "");
        public static Locale of(string language, string country) => new Locale(language, country);
        public static Locale forLanguageTag(string tag) { var p = tag.Split('-', '_'); return new Locale(p[0], p.Length > 1 ? p[1] : ""); }
        public static Locale getDefault() => GERMANY;
        public string getLanguage() => language;
        public string getCountry() => country;
        public string toLanguageTag() => country.Length > 0 ? language + "-" + country : language;
        public override bool Equals(object obj) => obj is Locale l && l.language == language && l.country == country;
        public override int GetHashCode() => HashCode.Combine(language, country);
        public override string ToString() => country.Length > 0 ? language + "_" + country : language;
    }

    public sealed class LocalDate : IComparable<LocalDate>
    {
        internal readonly DateTime Value;
        internal LocalDate(DateTime value) { Value = value.Date; }
        public static LocalDate of(int year, int month, int day)
        {
            try { return new LocalDate(new DateTime(year, month, day)); }
            catch (ArgumentOutOfRangeException) { throw new DateTimeException("Invalid date"); }
        }
        public static LocalDate now() => new LocalDate(DateTime.Today);
        public static LocalDate parse(string text) => new LocalDate(DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture));
        public static LocalDate parse(string text, DateTimeFormatter f) => new LocalDate(f.Parse(text, needDate: true, needTime: false));
        public LocalDateTime atStartOfDay() => new LocalDateTime(Value);
        public LocalDateTime atTime(LocalTime t) => new LocalDateTime(Value + t.Value);
        public LocalDateTime atTime(int h, int m) => new LocalDateTime(Value.AddHours(h).AddMinutes(m));
        public int getYear() => Value.Year;
        public int getMonthValue() => Value.Month;
        public int getDayOfMonth() => Value.Day;
        public LocalDate plusDays(long d) => new LocalDate(Value.AddDays(d));
        public LocalDate minusDays(long d) => new LocalDate(Value.AddDays(-d));
        public LocalDate plusMonths(long m) => new LocalDate(Value.AddMonths((int)m));
        public LocalDate minusMonths(long m) => new LocalDate(Value.AddMonths((int)-m));
        public LocalDate plusYears(long y) => new LocalDate(Value.AddYears((int)y));
        public LocalDate minusYears(long y) => new LocalDate(Value.AddYears((int)-y));
        public LocalDate withYear(int y) => of(y, Value.Month, Value.Day);
        public bool isBefore(LocalDate o) => Value < o.Value;
        public bool isAfter(LocalDate o) => Value > o.Value;
        public bool isEqual(LocalDate o) => Value == o.Value;
        public int compareTo(LocalDate o) => Value.CompareTo(o.Value);
        public int CompareTo(LocalDate o) => compareTo(o);
        public string format(DateTimeFormatter f) => f.Format(Value);
        public override bool Equals(object obj) => obj is LocalDate d && d.Value == Value;
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public sealed class LocalTime : IComparable<LocalTime>
    {
        internal readonly TimeSpan Value;
        internal LocalTime(TimeSpan value) { Value = value; }
        public static readonly LocalTime MIDNIGHT = new LocalTime(TimeSpan.Zero);
        public static readonly LocalTime MIN = MIDNIGHT;
        public static readonly LocalTime NOON = new LocalTime(TimeSpan.FromHours(12));
        public static LocalTime of(int h, int m) => new LocalTime(new TimeSpan(h, m, 0));
        public static LocalTime of(int h, int m, int s) => new LocalTime(new TimeSpan(h, m, s));
        public static LocalTime parse(string text) => new LocalTime(TimeSpan.Parse(text, CultureInfo.InvariantCulture));
        public static LocalTime parse(string text, DateTimeFormatter f) => new LocalTime(f.Parse(text, needDate: false, needTime: true).TimeOfDay);
        public int getHour() => Value.Hours;
        public int getMinute() => Value.Minutes;
        public int getSecond() => Value.Seconds;
        public int compareTo(LocalTime o) => Value.CompareTo(o.Value);
        public int CompareTo(LocalTime o) => compareTo(o);
        public override bool Equals(object obj) => obj is LocalTime t && t.Value == Value;
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.Seconds == 0 ? $"{Value.Hours:00}:{Value.Minutes:00}" : $"{Value.Hours:00}:{Value.Minutes:00}:{Value.Seconds:00}";
    }

    public sealed class LocalDateTime : IComparable<LocalDateTime>
    {
        internal readonly DateTime Value;
        internal LocalDateTime(DateTime value) { Value = value; }
        public static LocalDateTime of(int y, int mo, int d, int h, int mi) => new LocalDateTime(new DateTime(y, mo, d, h, mi, 0));
        public static LocalDateTime of(int y, int mo, int d, int h, int mi, int s) => new LocalDateTime(new DateTime(y, mo, d, h, mi, s));
        public static LocalDateTime of(LocalDate d, LocalTime t) => new LocalDateTime(d.Value + t.Value);
        public static LocalDateTime now() => new LocalDateTime(DateTime.Now);
        /// <summary>ISO form as LocalDateTime.toString writes it: seconds are optional.</summary>
        public static LocalDateTime parse(string text) => new LocalDateTime(DateTime.ParseExact(text, new[] { "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss" }, CultureInfo.InvariantCulture, DateTimeStyles.None));
        public static LocalDateTime parse(string text, DateTimeFormatter f) => new LocalDateTime(f.Parse(text, needDate: true, needTime: true));
        public LocalDate toLocalDate() => new LocalDate(Value);
        public LocalTime toLocalTime() => new LocalTime(Value.TimeOfDay);
        public int getYear() => Value.Year;
        public int getMonthValue() => Value.Month;
        public int getDayOfMonth() => Value.Day;
        public int getHour() => Value.Hour;
        public int getMinute() => Value.Minute;
        public int getSecond() => Value.Second;
        public LocalDateTime plusDays(long d) => new LocalDateTime(Value.AddDays(d));
        public LocalDateTime minusDays(long d) => new LocalDateTime(Value.AddDays(-d));
        public LocalDateTime withHour(int h) => new LocalDateTime(Value.Date.AddHours(h).AddMinutes(Value.Minute).AddSeconds(Value.Second));
        public LocalDateTime withMinute(int m) => new LocalDateTime(Value.Date.AddHours(Value.Hour).AddMinutes(m).AddSeconds(Value.Second));
        public LocalDateTime withSecond(int s) => new LocalDateTime(Value.Date.AddHours(Value.Hour).AddMinutes(Value.Minute).AddSeconds(s));
        public bool isBefore(LocalDateTime o) => Value < o.Value;
        public bool isAfter(LocalDateTime o) => Value > o.Value;
        public bool isEqual(LocalDateTime o) => Value == o.Value;
        public int compareTo(LocalDateTime o) => Value.CompareTo(o.Value);
        public int CompareTo(LocalDateTime o) => compareTo(o);
        public string format(DateTimeFormatter f) => f.Format(Value);
        public override bool Equals(object obj) => obj is LocalDateTime d && d.Value == Value;
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString(Value.Second == 0 ? "yyyy-MM-dd'T'HH:mm" : "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
    }

    public sealed class DateTimeFormatterBuilder
    {
        private readonly StringBuilder pattern = new StringBuilder();
        private bool caseInsensitive;
        public DateTimeFormatterBuilder parseCaseInsensitive() { caseInsensitive = true; return this; }
        public DateTimeFormatterBuilder parseCaseSensitive() { caseInsensitive = false; return this; }
        public DateTimeFormatterBuilder appendPattern(string p) { pattern.Append(p); return this; }
        public DateTimeFormatter toFormatter() => toFormatter(Locale.getDefault());
        public DateTimeFormatter toFormatter(Locale locale) => new DateTimeFormatter(pattern.ToString(), locale, caseInsensitive);
    }

    /// <summary>A Java DateTimeFormatter pattern, translated into a regular expression for strict parsing.</summary>
    public sealed class DateTimeFormatter
    {
        public static readonly DateTimeFormatter ISO_LOCAL_DATE = new DateTimeFormatter("yyyy-MM-dd", Locale.ROOT, false);
        public static readonly DateTimeFormatter ISO_LOCAL_DATE_TIME = new DateTimeFormatter("yyyy-MM-dd'T'HH:mm:ss", Locale.ROOT, false);
        public static readonly DateTimeFormatter ISO_DATE = ISO_LOCAL_DATE;

        private readonly string pattern;
        private readonly Locale locale;
        private readonly Regex regex;
        private readonly System.Collections.Generic.List<string> fields = new System.Collections.Generic.List<string>();

        internal DateTimeFormatter(string pattern, Locale locale, bool caseInsensitive)
        {
            this.pattern = pattern;
            this.locale = locale;
            regex = new Regex("^" + Build(pattern) + "$", RegexOptions.CultureInvariant | (caseInsensitive ? RegexOptions.IgnoreCase : RegexOptions.None));
        }

        public static DateTimeFormatter ofPattern(string pattern) => new DateTimeFormatter(pattern, Locale.getDefault(), false);
        public static DateTimeFormatter ofPattern(string pattern, Locale locale) => new DateTimeFormatter(pattern, locale, false);
        public DateTimeFormatter withLocale(Locale l) => new DateTimeFormatter(pattern, l, regex.Options.HasFlag(RegexOptions.IgnoreCase));
        public Locale getLocale() => locale;
        public string format(LocalDate d) => Format(d.Value);
        public string format(LocalDateTime d) => Format(d.Value);

        private string Build(string p)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < p.Length;)
            {
                char c = p[i];
                if (c == '\'')
                {
                    int close = p.IndexOf('\'', i + 1);
                    if (close == i + 1) { sb.Append("'"); i += 2; continue; }
                    sb.Append(Regex.Escape(p.Substring(i + 1, close - i - 1)));
                    i = close + 1;
                    continue;
                }
                if (!char.IsLetter(c)) { sb.Append(Regex.Escape(c.ToString())); i++; continue; }
                int n = 1;
                while (i + n < p.Length && p[i + n] == c) n++;
                i += n;
                string field = c + n.ToString();
                switch (c)
                {
                    case 'd': Group(sb, "day", n == 1 ? @"\d{1,2}" : @"\d{2}"); break;
                    case 'M':
                    case 'L':
                        if (n <= 2) Group(sb, "month", n == 1 ? @"\d{1,2}" : @"\d{2}");
                        else Group(sb, n == 3 ? "monthShort" : "monthLong", string.Join("|", MonthNames(n == 3, c == 'L').OrderByDescending(s => s.Length).Select(Regex.Escape)));
                        break;
                    case 'y':
                    case 'u':
                        if (n == 2) Group(sb, "yearTwo", @"\d{2}");
                        else Group(sb, "year", n == 1 ? @"\d{1,9}" : @"\d{" + n + "}");
                        break;
                    case 'H': Group(sb, "hour", n == 1 ? @"\d{1,2}" : @"\d{2}"); break;
                    case 'h': Group(sb, "hour12", n == 1 ? @"\d{1,2}" : @"\d{2}"); break;
                    case 'm': Group(sb, "minute", n == 1 ? @"\d{1,2}" : @"\d{2}"); break;
                    case 's': Group(sb, "second", n == 1 ? @"\d{1,2}" : @"\d{2}"); break;
                    case 'a': Group(sb, "ampm", "AM|PM|am|pm"); break;
                    case 'E': Group(sb, "dow", string.Join("|", locale.Culture.DateTimeFormat.AbbreviatedDayNames.Concat(locale.Culture.DateTimeFormat.DayNames).Where(s => s.Length > 0).Select(Regex.Escape))); break;
                    default: throw new IllegalArgumentException("Unknown pattern letter: " + c);
                }
            }
            return sb.ToString();
        }

        private void Group(StringBuilder sb, string name, string body)
        {
            string id = name;
            int k = 2;
            while (fields.Contains(id)) id = name + "_" + k++;
            fields.Add(id);
            sb.Append("(?<").Append(id).Append('>').Append(body).Append(')');
        }

        /// <summary>
        /// Month names as Java's CLDR data writes them. Format (M) and stand-alone (L) forms differ in
        /// some languages; both are accepted, as are abbreviations with and without the trailing dot.
        /// </summary>
        private System.Collections.Generic.IEnumerable<string> MonthNames(bool abbreviated, bool standalone)
        {
            var dtf = locale.Culture.DateTimeFormat;
            var names = abbreviated
                ? dtf.AbbreviatedMonthNames.Concat(dtf.AbbreviatedMonthGenitiveNames)
                : dtf.MonthNames.Concat(dtf.MonthGenitiveNames);
            var set = new System.Collections.Generic.HashSet<string>(names.Where(s => s.Length > 0));
            if (abbreviated)
                foreach (var s in set.ToArray())
                {
                    set.Add(s.TrimEnd('.'));
                    if (!s.EndsWith(".")) set.Add(s + ".");
                }
            if (abbreviated && locale.getLanguage() == "de")
                foreach (var extra in new[] { "Mär", "Mrz", "Jun", "Jul", "Sep" }) set.Add(extra);
            return set;
        }

        private int Month(string text, bool abbreviated)
        {
            var dtf = locale.Culture.DateTimeFormat;
            for (int m = 0; m < 12; m++)
            {
                var candidates = abbreviated
                    ? new[] { dtf.AbbreviatedMonthNames[m], dtf.AbbreviatedMonthGenitiveNames[m] }
                    : new[] { dtf.MonthNames[m], dtf.MonthGenitiveNames[m] };
                foreach (var c in candidates)
                    if (c.Length > 0 && (string.Equals(c, text, StringComparison.OrdinalIgnoreCase) || string.Equals(c.TrimEnd('.'), text.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)))
                        return m + 1;
            }
            if (abbreviated && locale.getLanguage() == "de")
            {
                var t = text.TrimEnd('.').ToLowerInvariant();
                if (t is "mär" or "mrz") return 3;
                if (t == "jun") return 6;
                if (t == "jul") return 7;
                if (t == "sep") return 9;
            }
            throw new DateTimeParseException("Text '" + text + "' could not be parsed");
        }

        internal DateTime Parse(string text, bool needDate, bool needTime)
        {
            var m = regex.Match(text ?? throw new NullPointerException());
            if (!m.Success) throw new DateTimeParseException("Text '" + text + "' could not be parsed at index 0", text, 0);
            int day = 0, month = 0, year = 0, hour = 0, minute = 0, second = 0;
            bool hasDay = false, hasMonth = false, hasYear = false, hasHour = false;
            string ampm = null;
            foreach (var f in fields)
            {
                var v = m.Groups[f].Value;
                var name = f.Split('_')[0];
                switch (name)
                {
                    case "day": day = int.Parse(v); hasDay = true; break;
                    case "month": month = int.Parse(v); hasMonth = true; break;
                    case "monthShort": month = Month(v, true); hasMonth = true; break;
                    case "monthLong": month = Month(v, false); hasMonth = true; break;
                    case "year": year = int.Parse(v); hasYear = true; break;
                    case "yearTwo": year = 2000 + int.Parse(v); hasYear = true; break;
                    case "hour": hour = int.Parse(v); hasHour = true; break;
                    case "hour12": hour = int.Parse(v); hasHour = true; break;
                    case "minute": minute = int.Parse(v); break;
                    case "second": second = int.Parse(v); break;
                    case "ampm": ampm = v; break;
                    case "dow": break;
                }
            }
            if (ampm != null)
            {
                if (hour < 1 || hour > 12) throw new DateTimeParseException("Invalid hour");
                hour = hour % 12 + (ampm.Equals("PM", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
            }
            if (needDate && !(hasDay && hasMonth && hasYear)) throw new DateTimeParseException("Text '" + text + "' could not be parsed: no complete date");
            if (needTime && !hasHour) throw new DateTimeParseException("Text '" + text + "' could not be parsed: no time");
            try
            {
                return needDate ? new DateTime(year, month, day, hour, minute, second) : new DateTime(2000, 1, 1, hour, minute, second);
            }
            catch (ArgumentOutOfRangeException)
            {
                throw new DateTimeParseException("Text '" + text + "' could not be parsed: Invalid date");
            }
        }

        internal string Format(DateTime value)
        {
            var net = new StringBuilder();
            foreach (var c in pattern) net.Append(c == 'u' ? 'y' : c == 'L' ? 'M' : c);
            return value.ToString(net.ToString(), locale.Culture);
        }
    }

    /// <summary>java.time.temporal.ChronoUnit, as far as the readers use it: whole days between two dates.</summary>
    public sealed class ChronoUnit
    {
        public static readonly ChronoUnit DAYS = new();
        public long between(LocalDateTime start, LocalDateTime end) => (long)Math.Truncate((end.Value - start.Value).TotalDays);
        public long between(LocalDate start, LocalDate end) => (long)(end.Value - start.Value).TotalDays;
    }
}
