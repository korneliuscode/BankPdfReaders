// SPDX-License-Identifier: EPL-1.0
// java.util.regex on top of System.Text.RegularExpressions, with Java semantics for
// matches(), group(), replaceAll() and split().
using System;
using System.Collections.Concurrent;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;

namespace JavaShim
{
    public sealed class Pattern
    {
        public const int UNIX_LINES = 1;
        public const int CASE_INSENSITIVE = 2;
        public const int COMMENTS = 4;
        public const int MULTILINE = 8;
        public const int LITERAL = 16;
        public const int DOTALL = 32;
        public const int UNICODE_CASE = 64;
        public const int UNICODE_CHARACTER_CLASS = 256;

        // The readers compile most patterns while they parse, for every document, so compiled patterns are kept. A few
        // patterns are built from a document's text (DZ Bank's security names), so the cache stops growing at a
        // size the fixed patterns of all readers stay well below.
        private static readonly ConcurrentDictionary<(string, int), Pattern> Cache = new();
        private const int CacheLimit = 20000;

        private readonly string source;
        private readonly int flags;
        private readonly string net;
        private readonly RegexOptions options;
        internal readonly Regex Find;
        private Regex whole;

        private Pattern(string source, int flags)
        {
            this.source = source;
            this.flags = flags;
            net = (flags & LITERAL) != 0 ? Regex.Escape(source) : Translate(source, (flags & UNICODE_CHARACTER_CLASS) != 0);
            options = RegexOptions.CultureInvariant;
            if ((flags & CASE_INSENSITIVE) != 0) options |= RegexOptions.IgnoreCase;
            if ((flags & MULTILINE) != 0) options |= RegexOptions.Multiline;
            if ((flags & DOTALL) != 0) options |= RegexOptions.Singleline;
            if ((flags & COMMENTS) != 0) options |= RegexOptions.IgnorePatternWhitespace;
            Find = new Regex(net, options);
        }

        /// <summary>The pattern anchored at both ends, for matches(); built on first use, as most patterns only find.</summary>
        internal Regex Whole => whole ??= new Regex(@"\A(?:" + net + @")\z", options);

        public static Pattern compile(string regex) => compile(regex, 0);
        public static Pattern compile(string regex, int flags)
        {
            if (Cache.TryGetValue((regex, flags), out var cached))
                return cached;
            var pattern = new Pattern(regex, flags);
            return Cache.Count < CacheLimit ? Cache.GetOrAdd((regex, flags), pattern) : pattern;
        }
        public static bool matches(string regex, string input) => compile(regex).matcher(input).matches();
        public static string quote(string s) => Regex.Escape(s);

        public Matcher matcher(string input) => new Matcher(this, input ?? throw new NullPointerException());
        public string pattern() => source;
        public int flags_() => flags;
        public override string ToString() => source;

        /// <summary>Java split: trailing empty strings removed for limit 0, no empty leading string for a zero-width match at the start.</summary>
        public string[] split(string input) => split(input, 0);

        public string[] split(string input, int limit)
        {
            var parts = new System.Collections.Generic.List<string>();
            int index = 0;
            foreach (System.Text.RegularExpressions.Match m in Find.Matches(input))
            {
                if (limit > 0 && parts.Count == limit - 1) break;
                if (m.Length == 0 && m.Index == 0) continue;
                if (m.Length == 0 && m.Index == input.Length) continue;
                parts.Add(input.Substring(index, m.Index - index));
                index = m.Index + m.Length;
            }
            if (index == 0 && parts.Count == 0) return new[] { input };
            parts.Add(input.Substring(index));
            if (limit == 0)
                while (parts.Count > 0 && parts[parts.Count - 1].Length == 0) parts.RemoveAt(parts.Count - 1);
            return parts.ToArray();
        }

        // Java's \w, \d and \s are ASCII unless UNICODE_CHARACTER_CLASS is set, .NET's are Unicode (\w takes ü and ß);
        // since Java 19, \b follows \w. The translation keeps Java's meaning, so a reader matches what it matches in PP.
        const string Word = "a-zA-Z0-9_", Digit = "0-9", Space = @" \t\n\x0B\f\r";
        const string Horizontal = @" \t\u00A0\u1680\u180E\u2000-\u200A\u202F\u205F\u3000";

        /// <summary>The places where Java regex syntax or meaning differs from .NET.</summary>
        internal static string Translate(string java, bool unicode = false)
        {
            var sb = new StringBuilder(java.Length + 16);
            // Inside a character class a set is written without its brackets: [\w-] becomes [a-zA-Z0-9_-].
            bool inClass = false;
            for (int i = 0; i < java.Length; i++)
            {
                char c = java[i];
                if (c == '\\' && i + 1 < java.Length)
                {
                    char n = java[i + 1];
                    string set = n switch
                    {
                        'w' or 'W' when !unicode => Word,
                        'd' or 'D' when !unicode => Digit,
                        's' or 'S' when !unicode => Space,
                        'h' or 'H' => Horizontal,
                        _ => null,
                    };
                    if (set != null)
                    {
                        bool negated = char.IsUpper(n);
                        if (!inClass)
                            sb.Append(negated ? "[^" : "[").Append(set).Append(']');
                        else if (!negated)
                            sb.Append(set);
                        else
                            sb.Append('\\').Append(n); // a negated set inside a class: .NET's own, the nearest it has
                        i++;
                        continue;
                    }
                    switch (n)
                    {
                        case 'b' when !unicode && !inClass:
                            sb.Append("(?:(?<=[" + Word + "])(?![" + Word + "])|(?<![" + Word + "])(?=[" + Word + "]))"); i++; continue;
                        case 'B' when !unicode && !inClass:
                            sb.Append("(?:(?<=[" + Word + "])(?=[" + Word + "])|(?<![" + Word + "])(?![" + Word + "]))"); i++; continue;
                        case 'R': sb.Append(@"(?:\r\n|[\n\u000B\f\r\u0085\u2028\u2029])"); i++; continue;
                        case 'Q':
                            int end = java.IndexOf(@"\E", i + 2, StringComparison.Ordinal);
                            string literal = end < 0 ? java.Substring(i + 2) : java.Substring(i + 2, end - i - 2);
                            sb.Append(Regex.Escape(literal));
                            i = end < 0 ? java.Length : end + 1;
                            continue;
                        case 'p':
                        case 'P':
                            int close = java.IndexOf('}', i);
                            if (i + 2 < java.Length && java[i + 2] == '{' && close > 0)
                            {
                                string name = java.Substring(i + 3, close - i - 3);
                                string mapped = name switch
                                {
                                    "Alpha" => "a-zA-Z", "Digit" => "0-9", "Alnum" => "a-zA-Z0-9", "Upper" => "A-Z", "Lower" => "a-z",
                                    "Punct" => @"!-/:-@\[-`{-~", "Space" => Space, "IsAlphabetic" => @"\p{L}", "javaLetter" => @"\p{L}",
                                    _ => null,
                                };
                                if (mapped != null)
                                {
                                    if (!inClass)
                                        sb.Append(n == 'p' ? "[" + mapped + "]" : "[^" + mapped + "]");
                                    else if (n == 'p')
                                        sb.Append(mapped);
                                    else
                                        throw new NotSupportedException("negated class \\P{" + name + "} inside a character class: " + java);
                                    i = close;
                                    continue;
                                }
                            }
                            break;
                    }
                    sb.Append(c).Append(n);
                    i++;
                    continue;
                }
                if (c == '[' && !inClass)
                {
                    inClass = true;
                    sb.Append(c);
                    // A ] right after [ or [^ is a literal in Java, not the end of the class.
                    if (i + 1 < java.Length && java[i + 1] == '^') { sb.Append('^'); i++; }
                    if (i + 1 < java.Length && java[i + 1] == ']') { sb.Append(@"\]"); i++; }
                    continue;
                }
                if (c == '[' && inClass)
                    throw new NotSupportedException("nested character class, which .NET does not have: " + java);
                if (c == ']' && inClass)
                    inClass = false;
                sb.Append(c);
            }
            return sb.ToString();
        }
    }

    public sealed class Matcher
    {
        private readonly Pattern pattern;
        private readonly string input;
        private System.Text.RegularExpressions.Match current;
        private int searchFrom;

        internal Matcher(Pattern pattern, string input) { this.pattern = pattern; this.input = input; }

        public bool matches()
        {
            current = pattern.Whole.Match(input);
            return current.Success;
        }

        public bool lookingAt()
        {
            var m = pattern.Find.Match(input);
            current = m.Success && m.Index == 0 ? m : System.Text.RegularExpressions.Match.Empty;
            return current.Success;
        }

        public bool find()
        {
            if (searchFrom > input.Length) return false;
            current = pattern.Find.Match(input, searchFrom);
            if (!current.Success) { searchFrom = input.Length + 1; return false; }
            searchFrom = current.Length == 0 ? current.Index + 1 : current.Index + current.Length;
            return true;
        }

        public bool find(int start) { searchFrom = start; return find(); }

        public Matcher reset() { searchFrom = 0; current = null; return this; }

        private System.Text.RegularExpressions.Match Current => current is { Success: true } ? current : throw new IllegalStateException("No match found");

        public string group() => Current.Value;
        public string group(int i) { var g = Current.Groups[i]; return g.Success ? g.Value : null; }
        public string group(string name)
        {
            var g = Current.Groups[name];
            if (!pattern.Find.GetGroupNames().Contains(name)) throw new IllegalArgumentException("No group with name <" + name + ">");
            return g.Success ? g.Value : null;
        }
        public int groupCount() => pattern.Find.GetGroupNumbers().Length - 1;
        public int start() => Current.Index;
        public int start(int group) => Current.Groups[group].Success ? Current.Groups[group].Index : -1;
        public int start(string group) => Current.Groups[group].Success ? Current.Groups[group].Index : -1;
        public int end() => Current.Index + Current.Length;
        public int end(int group) => Current.Groups[group].Success ? Current.Groups[group].Index + Current.Groups[group].Length : -1;
        public int end(string group) => Current.Groups[group].Success ? Current.Groups[group].Index + Current.Groups[group].Length : -1;
        public bool hitEnd() => current != null && current.Success && current.Index + current.Length == input.Length;

        public string replaceAll(string replacement) => pattern.Find.Replace(input, TranslateReplacement(replacement));
        public string replaceFirst(string replacement) => pattern.Find.Replace(input, TranslateReplacement(replacement), 1);

        /// <summary>Java replacement: $1, ${name}, backslash escapes. .NET: $1, ${name}, $$ for a literal dollar.</summary>
        private static string TranslateReplacement(string java)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < java.Length; i++)
            {
                char c = java[i];
                if (c == '\\' && i + 1 < java.Length) { char n = java[++i]; sb.Append(n == '$' ? "$$" : n.ToString()); }
                else if (c == '$' && i + 1 < java.Length && java[i + 1] == '{')
                {
                    int close = java.IndexOf('}', i);
                    sb.Append(java, i, close - i + 1);
                    i = close;
                }
                else if (c == '$') { int j = i + 1; while (j < java.Length && char.IsDigit(java[j])) j++; sb.Append("${").Append(java, i + 1, j - i - 1).Append('}'); i = j - 1; }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
