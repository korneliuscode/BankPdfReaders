// SPDX-License-Identifier: EPL-1.0
// The translation of Java regular expressions keeps Java's meaning where .NET differs.
using JavaShim;
using Xunit;

namespace PdfBelege.Tests.Runtime
{
    public sealed class JavaRegexTests
    {
        static bool Matches(string regex, string input, int flags = 0) => Pattern.compile(regex, flags).matcher(input).matches();

        [Theory]
        [InlineData(@"[\w]+", "Müller", false)]
        [InlineData(@"\w+", "Abc_09", true)]
        [InlineData(@"\d+", "١٢٣", false)]
        [InlineData(@"\s", " ", false)]
        [InlineData(@"[\w\s]+", "Abc 09", true)]
        [InlineData(@"[^\d]+", "abc", true)]
        public void ClassesAreAsciiAsInJava(string regex, string input, bool expected) =>
            Assert.Equal(expected, Matches(regex, input));

        [Fact]
        public void UnicodeCharacterClass_MakesThemUnicode() =>
            Assert.True(Matches(@"\w+", "Müller", Pattern.UNICODE_CHARACTER_CLASS));

        [Fact]
        public void WordBoundary_FollowsAsciiWords()
        {
            // Java 19 and later: \b between ü and l is a boundary, since ü is no word character.
            Assert.True(Pattern.compile(@"\bller").matcher("Müller").find());
            Assert.False(Pattern.compile(@"\bbc").matcher("abc").find());
        }

        [Theory]
        [InlineData(@"[\p{Alpha}\-]+", "Abc-def", true)]
        [InlineData(@"[\p{Alpha}\-]+", "Abc-d3f", false)]
        [InlineData(@"\p{Alpha}+", "Abc", true)]
        [InlineData(@"\P{Digit}+", "Abc", true)]
        [InlineData(@"[\p{L}]+", "Müller", true)]
        [InlineData(@"\h", " ", true)]
        public void PosixClasses_InsideAndOutsideAClass(string regex, string input, bool expected) =>
            Assert.Equal(expected, Matches(regex, input));

        [Fact]
        public void ClosingBracketFirstInAClass_IsALiteral() =>
            Assert.True(Matches(@"[]a]+", "a]a"));
    }
}
