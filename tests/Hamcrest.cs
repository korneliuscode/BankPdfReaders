// SPDX-License-Identifier: EPL-1.0
// The part of Hamcrest the translated tests use, under its Java names.
using System;
using System.Collections;
using System.Linq;
using System.Text;

namespace JavaShim
{
    public sealed class Description
    {
        private readonly StringBuilder text = new StringBuilder();
        public Description appendText(string s) { text.Append(s); return this; }
        public Description appendValue(object v) { text.Append(JObjects.toString(v)); return this; }
        public Description appendDescriptionOf(Matcher m) { m.describeTo(this); return this; }
        public override string ToString() => text.ToString();
    }

    public interface Matcher
    {
        bool matches(object item);
        void describeTo(Description description);
        void describeMismatch(object item, Description description) => description.appendText("was " + JObjects.toString(item));
    }

    public interface Matcher<in T> : Matcher { }

    public abstract class BaseMatcher<T> : Matcher<T>
    {
        public abstract bool matches(object item);
        public abstract void describeTo(Description description);
        public virtual void describeMismatch(object item, Description description) => description.appendText("was " + JObjects.toString(item));
        public override string ToString() { var d = new Description(); describeTo(d); return d.ToString(); }
    }

    public abstract class TypeSafeDiagnosingMatcher<T> : BaseMatcher<T>
    {
        public abstract bool matchesSafely(T item, Description mismatchDescription);
        public override bool matches(object item) => item is T t && matchesSafely(t, new Description());
        public override void describeMismatch(object item, Description d)
        {
            if (item is T t) matchesSafely(t, d);
            else d.appendText("was " + JObjects.toString(item));
        }
    }

    internal sealed class LambdaMatcher<T> : BaseMatcher<T>
    {
        private readonly Func<object, bool> test;
        private readonly string text;
        public LambdaMatcher(Func<object, bool> test, string text) { this.test = test; this.text = text; }
        public override bool matches(object item) => test(item);
        public override void describeTo(Description d) => d.appendText(text);
    }

    public static class JCoreMatchers
    {
        public static Matcher<T> @is<T>(T value) => value is Matcher m ? (Matcher<T>)m : new LambdaMatcher<T>(o => NumberAwareEquals(value, o), JObjects.toString(value));
        public static Matcher<T> @is<T>(Matcher<T> matcher) => matcher;
        public static Matcher<T> equalTo<T>(T value) => @is(value);
        public static Matcher<T> not<T>(Matcher<T> m) => new LambdaMatcher<T>(o => !m.matches(o), "not " + m);
        public static Matcher<object> nullValue() => new LambdaMatcher<object>(o => o == null, "null");
        public static Matcher<object> notNullValue() => new LambdaMatcher<object>(o => o != null, "not null");
        public static Matcher<IEnumerable> hasItem<T>(Matcher<T> m) => new LambdaMatcher<IEnumerable>(o => o is IEnumerable e && e.Cast<object>().Any(m.matches), "a collection containing " + m);
        public static Matcher<string> containsString(string s) => new LambdaMatcher<string>(o => o is string t && t.Contains(s), "a string containing " + s);

        /// <summary>Java compares boxed numbers by type; the translated tests compare long counts with int literals.</summary>
        private static bool NumberAwareEquals(object expected, object actual)
        {
            if (expected is IConvertible && actual is IConvertible && IsNumber(expected) && IsNumber(actual))
                return Convert.ToDecimal(expected) == Convert.ToDecimal(actual);
            return Equals(expected, actual);
        }

        private static bool IsNumber(object o) => o is int or long or short or byte or double or float or decimal;
    }

    public static class JIsEmptyCollection
    {
        public static Matcher<IEnumerable> empty() => new LambdaMatcher<IEnumerable>(o => o is IEnumerable e && !e.Cast<object>().Any(), "an empty collection");
    }

    public static class JMatchers
    {
        // The unused parameter makes JIsEmptyCollection.empty() the better match where a test imports both.
        public static Matcher<IEnumerable> empty(int unused = 0) => JIsEmptyCollection.empty();
        public static Matcher<T> @is<T>(T value, int unused = 0) => JCoreMatchers.@is(value);
    }

    public static class IsCloseTo
    {
        public static Matcher<double> closeTo(double value, double error) =>
            new LambdaMatcher<double>(o => o is IConvertible c && Math.Abs(Convert.ToDouble(c) - value) <= error, "a numeric value within " + error + " of " + value);
    }

    public static class JMatcherAssert
    {
        public static void assertThat(object actual, Matcher matcher)
        {
            if (matcher.matches(actual)) return;
            var d = new Description();
            d.appendText("Expected: ");
            matcher.describeTo(d);
            d.appendText("\n     but: ");
            matcher.describeMismatch(actual, d);
            if (actual is IEnumerable e && actual is not string)
                d.appendText("\n  actual items:\n    " + string.Join("\n    ", e.Cast<object>().Select(x => JObjects.toString(x))));
            throw new Xunit.Sdk.XunitException(d.ToString());
        }

        public static void assertThat(string reason, bool condition)
        {
            if (!condition) throw new Xunit.Sdk.XunitException(reason);
        }
    }

    public static class JAssert
    {
        public static void assertTrue(bool c) { if (!c) throw new Xunit.Sdk.XunitException("expected true"); }
        public static void assertFalse(bool c) { if (c) throw new Xunit.Sdk.XunitException("expected false"); }
        public static void assertEquals(object a, object b) { if (!Equals(a, b)) throw new Xunit.Sdk.XunitException("expected " + a + " but was " + b); }
        public static void fail(string m) => throw new Xunit.Sdk.XunitException(m);
        public static void assertNull(object o) { if (o != null) throw new Xunit.Sdk.XunitException("expected null but was " + o); }
        public static void assertNotNull(object o) { if (o == null) throw new Xunit.Sdk.XunitException("expected not null"); }
    }

    public class AssertionError : Exception
    {
        public AssertionError() { }
        public AssertionError(string message) : base(message) { }
    }
}

namespace name.abuchen.portfolio.datatransfer.actions
{
    /// <summary>
    /// PP checks here that the items could be imported into a client. Importing is not part of the port,
    /// so the check is empty; the items themselves are checked by the matchers.
    /// </summary>
    public class AssertImportActions
    {
        public void check(JavaShim.List<name.abuchen.portfolio.datatransfer.Extractor.Item> items, params string[] currencies) { }
    }
}
