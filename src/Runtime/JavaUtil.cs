// SPDX-License-Identifier: EPL-1.0
// java.util collections, Optional, streams and the functional interfaces, under their Java names.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sys = System.Collections.Generic;

namespace JavaShim
{
    // Functional interfaces are delegates, so lambdas convert to them directly.
    public delegate void Consumer<in T>(T t);
    public delegate void BiConsumer<in T, in U>(T t, U u);
    public delegate R Function<in T, out R>(T t);
    public delegate R BiFunction<in T, in U, out R>(T t, U u);
    public delegate T Supplier<out T>();
    public delegate T UnaryOperator<T>(T t);
    public delegate bool Predicate<in T>(T t);
    public delegate bool BiPredicate<in T, in U>(T t, U u);
    public delegate void Runnable();

    public static class FunctionalExtensions
    {
        public static void accept<T>(this Consumer<T> c, T t) => c(t);
        public static void accept<T, U>(this BiConsumer<T, U> c, T t, U u) => c(t, u);
        public static R apply<T, R>(this Function<T, R> f, T t) => f(t);
        public static R apply<T, U, R>(this BiFunction<T, U, R> f, T t, U u) => f(t, u);
        public static T apply<T>(this UnaryOperator<T> f, T t) => f(t);
        public static T get<T>(this Supplier<T> s) => s();
        public static bool test<T>(this Predicate<T> p, T t) => p(t);
        public static bool test<T, U>(this BiPredicate<T, U> p, T t, U u) => p(t, u);
        public static void run(this Runnable r) => r();
        public static Consumer<T> andThen<T>(this Consumer<T> a, Consumer<T> b) => t => { a(t); b(t); };
        public static Function<T, V> andThen<T, R, V>(this Function<T, R> a, Function<R, V> b) => t => b(a(t));
        public static Predicate<T> negate<T>(this Predicate<T> p) => t => !p(t);
    }

    public interface Iterator<T>
    {
        bool hasNext();
        T next();
        void remove() => throw new UnsupportedOperationException();
    }

    internal sealed class EnumeratorIterator<T> : Iterator<T>
    {
        private readonly Sys.IEnumerator<T> e;
        private bool peeked, has;
        public EnumeratorIterator(Sys.IEnumerable<T> source) { e = source.GetEnumerator(); }
        public bool hasNext() { if (!peeked) { has = e.MoveNext(); peeked = true; } return has; }
        public T next() { if (!hasNext()) throw new InvalidOperationException(); peeked = false; return e.Current; }
    }

    public interface Iterable<T> : Sys.IEnumerable<T>
    {
        Iterator<T> iterator() => new EnumeratorIterator<T>(this);
        void forEach(Consumer<T> action) { foreach (var x in this) action(x); }
    }

    public interface Collection<T> : Iterable<T>
    {
        int size();
        bool add(T item);
        bool remove(object item);
        void clear();
        bool isEmpty() => size() == 0;
        bool contains(object item) { foreach (var x in this) if (Equals(x, item)) return true; return false; }
        bool addAll(Collection<T> other) { bool changed = false; foreach (var x in other.ToArray()) changed |= add(x); return changed; }
        bool removeIf(Predicate<T> filter) { var gone = this.Where(x => filter(x)).ToArray(); foreach (var x in gone) remove(x); return gone.Length > 0; }
        Stream<T> stream() => new Stream<T>(this);
        object[] toArray() => this.Cast<object>().ToArray();
    }

    public interface List<T> : Collection<T>
    {
        T get(int index);
        T set(int index, T item);
        void add(int index, T item);
        bool addAll(int index, Collection<T> other) { var add = other.ToArray(); for (int i = 0; i < add.Length; i++) this.add(index + i, add[i]); return add.Length > 0; }
        T remove(int index);
        int indexOf(object item) { int i = 0; foreach (var x in this) { if (Equals(x, item)) return i; i++; } return -1; }
        List<T> subList(int from, int to) => new ArrayList<T>(this.Skip(from).Take(to - from));
        void sort(Comparator<T> comparator);
        T getFirst() => get(0);
        T getLast() => get(size() - 1);

        public static List<T> of(params T[] items) => new ImmutableList<T>(items);
        public static List<T> copyOf(Collection<T> items) => new ImmutableList<T>(items);
    }

    public delegate int Comparator<in T>(T a, T b);

    public static class ComparatorExtensions
    {
        public static int compare<T>(this Comparator<T> c, T a, T b) => c(a, b);
    }

    public class ArrayList<T> : List<T>
    {
        protected readonly Sys.List<T> items;
        public ArrayList() { items = new Sys.List<T>(); }
        public ArrayList(int capacity) { items = new Sys.List<T>(capacity); }
        public ArrayList(Sys.IEnumerable<T> source) { items = new Sys.List<T>(source); }
        public virtual int size() => items.Count;
        public virtual bool add(T item) { items.Add(item); return true; }
        public virtual void add(int index, T item) => items.Insert(index, item);
        public virtual bool remove(object item) { if (item is T t) return items.Remove(t); return false; }
        public virtual T remove(int index) { var x = items[index]; items.RemoveAt(index); return x; }
        public virtual void clear() => items.Clear();
        public virtual T get(int index) => index >= 0 && index < items.Count ? items[index] : throw new IndexOutOfBoundsException("Index " + index + " out of bounds for length " + items.Count);
        public virtual T set(int index, T item) { var old = items[index]; items[index] = item; return old; }
        public virtual void sort(Comparator<T> comparator) => items.Sort((a, b) => comparator(a, b));
        // Java default methods, callable on the class type as well.
        public bool isEmpty() => items.Count == 0;
        public bool contains(object item) => item is T t ? items.Contains(t) : item == null && items.Contains(default);
        public bool addAll(Collection<T> other) { var add = other.ToArray(); items.AddRange(add); return add.Length > 0; }
        public bool removeIf(Predicate<T> filter) => items.RemoveAll(x => filter(x)) > 0;
        public Stream<T> stream() => new Stream<T>(items.ToArray());
        public object[] toArray() => items.Cast<object>().ToArray();
        public int indexOf(object item) => item is T t ? items.IndexOf(t) : -1;
        public List<T> subList(int from, int to) => new ArrayList<T>(items.GetRange(from, to - from));
        public T getFirst() => get(0);
        public T getLast() => get(items.Count - 1);
        public void forEach(Consumer<T> action) { foreach (var x in items.ToArray()) action(x); }
        public Iterator<T> iterator() => new EnumeratorIterator<T>(items);
        public Sys.IEnumerator<T> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => "[" + string.Join(", ", items.Select(i => JObjects.toString(i))) + "]";
        public override bool Equals(object obj) => obj is List<T> other && items.SequenceEqual(other);
        public override int GetHashCode() => items.Aggregate(1, (h, v) => 31 * h + (v?.GetHashCode() ?? 0));
    }

    public sealed class ImmutableList<T> : ArrayList<T>
    {
        public ImmutableList(Sys.IEnumerable<T> source) : base(source) { }
        public override bool add(T item) => throw new UnsupportedOperationException();
        public override void add(int index, T item) => throw new UnsupportedOperationException();
        public override bool remove(object item) => throw new UnsupportedOperationException();
        public override T remove(int index) => throw new UnsupportedOperationException();
        public override void clear() => throw new UnsupportedOperationException();
        public override T set(int index, T item) => throw new UnsupportedOperationException();
    }

    public class LinkedList<T> : ArrayList<T>
    {
        public LinkedList() { }
        public LinkedList(Sys.IEnumerable<T> source) : base(source) { }
        public void addFirst(T item) => add(0, item);
        public void addLast(T item) => add(item);
        public T removeFirst() => remove(0);
        public T removeLast() => remove(size() - 1);
        public T peek() => size() == 0 ? default : get(0);
        public T poll() => size() == 0 ? default : remove(0);
        public void push(T item) => add(0, item);
        public T pop() => remove(0);
    }

    public interface Set<T> : Collection<T>
    {
        public static Set<T> of(params T[] items) => new LinkedHashSet<T>(items);
    }

    public class HashSet<T> : Set<T>
    {
        // Insertion order is kept, so iteration is deterministic.
        protected readonly Sys.List<T> order = new Sys.List<T>();
        protected readonly Sys.HashSet<T> lookup = new Sys.HashSet<T>();
        public HashSet() { }
        public HashSet(Sys.IEnumerable<T> source) { foreach (var x in source) add(x); }
        public int size() => order.Count;
        public bool add(T item) { if (!lookup.Add(item)) return false; order.Add(item); return true; }
        public bool remove(object item) { if (item is T t && lookup.Remove(t)) { order.Remove(t); return true; } return false; }
        public void clear() { order.Clear(); lookup.Clear(); }
        public bool contains(object item) => item is T t && lookup.Contains(t);
        public bool isEmpty() => order.Count == 0;
        public bool addAll(Collection<T> other) { bool changed = false; foreach (var x in other.ToArray()) changed |= add(x); return changed; }
        public bool removeIf(Predicate<T> filter) { var gone = order.Where(x => filter(x)).ToArray(); foreach (var x in gone) remove(x); return gone.Length > 0; }
        public Stream<T> stream() => new Stream<T>(order.ToArray());
        public void forEach(Consumer<T> action) { foreach (var x in order.ToArray()) action(x); }
        public Iterator<T> iterator() => new EnumeratorIterator<T>(order);
        public Sys.IEnumerator<T> GetEnumerator() => order.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => "[" + string.Join(", ", order.Select(i => JObjects.toString(i))) + "]";
    }

    public class LinkedHashSet<T> : HashSet<T>
    {
        public LinkedHashSet() { }
        public LinkedHashSet(Sys.IEnumerable<T> source) : base(source) { }
    }

    public class TreeSet<T> : HashSet<T>
    {
        public TreeSet() { }
        public TreeSet(Sys.IEnumerable<T> source) : base(source.OrderBy(x => x)) { }
    }

    public sealed class EnumSet
    {
        public static Set<T> of<T>(params T[] items) => new LinkedHashSet<T>(items);
    }

    public interface MapEntry<K, V>
    {
        K getKey();
        V getValue();
        V setValue(V value) => throw new UnsupportedOperationException();
    }

    public sealed class SimpleEntry<K, V> : MapEntry<K, V>
    {
        private readonly K key;
        private V value;
        public SimpleEntry(K key, V value) { this.key = key; this.value = value; }
        public K getKey() => key;
        public V getValue() => value;
        public V setValue(V v) { var old = value; value = v; return old; }
        public override string ToString() => JObjects.toString(key) + "=" + JObjects.toString(value);
    }

    /// <summary>java.util.Map with exactly the abstract methods of Java, so translated classes can implement it.</summary>
    public interface Map<K, V>
    {
        int size();
        bool isEmpty();
        bool containsKey(object key);
        bool containsValue(object value);
        V get(object key);
        V put(K key, V value);
        V remove(object key);
        void putAll(Map<K, V> other);
        void clear();
        Set<K> keySet();
        Collection<V> values();
        Set<MapEntry<K, V>> entrySet();

        /// <summary>putAll(Map&lt;? extends K, ? extends V&gt;) of Java.</summary>
        void putAll<V2>(Map<K, V2> other) where V2 : V { foreach (var e in other.entrySet()) put(e.getKey(), e.getValue()); }
        V getOrDefault(object key, V defaultValue) => containsKey(key) ? get(key) : defaultValue;
        V putIfAbsent(K key, V value) { var v = get(key); if (v == null) v = put(key, value); return v; }
        V computeIfAbsent(K key, Function<K, V> f) { var v = get(key); if (v == null) { v = f(key); if (v != null) put(key, v); } return v; }
        void forEach(BiConsumer<K, V> action) { foreach (var e in entrySet()) action(e.getKey(), e.getValue()); }

        public static Map<K, V> of() => new LinkedHashMap<K, V>();
        public static Map<K, V> of(K k1, V v1) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); return m; }
        public static Map<K, V> of(K k1, V v1, K k2, V v2) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); return m; }
        public static Map<K, V> of(K k1, V v1, K k2, V v2, K k3, V v3) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); return m; }
        public static Map<K, V> ofEntries(params MapEntry<K, V>[] entries) { var m = new LinkedHashMap<K, V>(); foreach (var e in entries) m.put(e.getKey(), e.getValue()); return m; }
        public static MapEntry<K, V> entry(K k, V v) => new SimpleEntry<K, V>(k, v);
    }

    public class HashMap<K, V> : Map<K, V>
    {
        // Insertion order is kept, so iteration is deterministic.
        private readonly Sys.List<K> order = new Sys.List<K>();
        private readonly Sys.Dictionary<object, V> store = new Sys.Dictionary<object, V>();
        private bool hasNullKey;
        private V nullValue;

        public HashMap() { }
        public HashMap(int capacity) { }
        public HashMap(Map<K, V> other) { putAll(other); }

        public virtual int size() => order.Count;
        public virtual bool isEmpty() => order.Count == 0;
        public virtual bool containsKey(object key) => key == null ? hasNullKey : store.ContainsKey(key);
        public virtual bool containsValue(object value) => store.Values.Any(v => Equals(v, value)) || (hasNullKey && Equals(nullValue, value));
        public virtual V get(object key) => key == null ? (hasNullKey ? nullValue : default) : store.TryGetValue(key, out var v) ? v : default;

        public virtual V put(K key, V value)
        {
            if (key == null)
            {
                var old = nullValue;
                if (!hasNullKey) order.Add(key);
                hasNullKey = true;
                nullValue = value;
                return old;
            }
            if (store.TryGetValue(key, out var previous)) { store[key] = value; return previous; }
            store[key] = value;
            order.Add(key);
            return default;
        }

        public virtual V remove(object key)
        {
            if (key == null)
            {
                if (!hasNullKey) return default;
                hasNullKey = false;
                order.Remove(default);
                var old = nullValue;
                nullValue = default;
                return old;
            }
            if (!store.TryGetValue(key, out var v)) return default;
            store.Remove(key);
            order.Remove((K)key);
            return v;
        }

        public virtual void putAll(Map<K, V> other) { foreach (var e in other.entrySet()) put(e.getKey(), e.getValue()); }
        public V getOrDefault(object key, V defaultValue) => containsKey(key) ? get(key) : defaultValue;
        public V putIfAbsent(K key, V value) { var v = get(key); if (v == null) v = put(key, value); return v; }
        public V computeIfAbsent(K key, Function<K, V> f) { var v = get(key); if (v == null) { v = f(key); if (v != null) put(key, v); } return v; }
        public void forEach(BiConsumer<K, V> action) { foreach (var k in order.ToArray()) action(k, get(k)); }
        public virtual void clear() { order.Clear(); store.Clear(); hasNullKey = false; nullValue = default; }
        public virtual Set<K> keySet() => new LinkedHashSet<K>(order);
        public virtual Collection<V> values() => new ArrayList<V>(order.Select(k => get(k)));
        public virtual Set<MapEntry<K, V>> entrySet() => new LinkedHashSet<MapEntry<K, V>>(order.Select(k => (MapEntry<K, V>)new SimpleEntry<K, V>(k, get(k))));
        public override string ToString() => "{" + string.Join(", ", order.Select(k => JObjects.toString(k) + "=" + JObjects.toString(get(k)))) + "}";
    }

    public class LinkedHashMap<K, V> : HashMap<K, V>
    {
        public LinkedHashMap() { }
        public LinkedHashMap(Map<K, V> other) : base(other) { }
    }

    public class TreeMap<K, V> : HashMap<K, V>
    {
        public override Set<K> keySet() => new LinkedHashSet<K>(base.keySet().OrderBy(k => k));
        public override Set<MapEntry<K, V>> entrySet() => new LinkedHashSet<MapEntry<K, V>>(base.entrySet().OrderBy(e => e.getKey()));
    }

    public static class MapExtensions
    {
        public static Sys.IEnumerable<MapEntry<K, V>> AsEnumerable<K, V>(this Map<K, V> map) => map.entrySet();
    }

    public sealed class Optional<T>
    {
        private static readonly Optional<T> EMPTY = new Optional<T>(default, false);
        private readonly T value;
        private readonly bool present;
        private Optional(T value, bool present) { this.value = value; this.present = present; }

        public static Optional<T> of(T value) => value == null ? throw new NullPointerException() : new Optional<T>(value, true);
        public static Optional<T> ofNullable(T value) => value == null ? EMPTY : new Optional<T>(value, true);
        public static Optional<T> empty() => EMPTY;

        public bool isPresent() => present;
        public bool isEmpty() => !present;
        public T get() => present ? value : throw new InvalidOperationException("No value present");
        public T orElse(T other) => present ? value : other;
        public T orElseGet(Supplier<T> other) => present ? value : other();
        public T orElseThrow() => get();
        public T orElseThrow(Supplier<Exception> ex) => present ? value : throw ex();
        public void ifPresent(Consumer<T> action) { if (present) action(value); }
        public void ifPresentOrElse(Consumer<T> action, Runnable other) { if (present) action(value); else other(); }
        public Optional<R> map<R>(Function<T, R> f) => present ? Optional<R>.ofNullable(f(value)) : Optional<R>.empty();
        public Optional<R> flatMap<R>(Function<T, Optional<R>> f) => present ? f(value) : Optional<R>.empty();
        public Optional<T> filter(Predicate<T> p) => present && p(value) ? this : EMPTY;
        public Optional<T> or(Supplier<Optional<T>> other) => present ? this : other();
        public Stream<T> stream() => new Stream<T>(present ? new[] { value } : Array.Empty<T>());
        public override bool Equals(object obj) => obj is Optional<T> o && o.present == present && Equals(o.value, value);
        public override int GetHashCode() => present ? value.GetHashCode() : 0;
        public override string ToString() => present ? "Optional[" + JObjects.toString(value) + "]" : "Optional.empty";
    }

    /// <summary>Optional.empty() and friends where Java infers the type argument.</summary>
    public static class Optional
    {
        public static Optional<T> of<T>(T value) => Optional<T>.of(value);
        public static Optional<T> ofNullable<T>(T value) => Optional<T>.ofNullable(value);
        public static Optional<T> empty<T>() => Optional<T>.empty();
    }

    public sealed class Stream<T> : Sys.IEnumerable<T>
    {
        private readonly Sys.IEnumerable<T> source;
        public Stream(Sys.IEnumerable<T> source) { this.source = source; }
        public static Stream<T> of(params T[] items) => new Stream<T>(items);
        public Stream<T> filter(Predicate<T> p) => new Stream<T>(source.Where(x => p(x)));
        public Iterator<T> iterator() => new EnumeratorIterator<T>(source);
        public Stream<R> map<R>(Function<T, R> f) => new Stream<R>(source.Select(x => f(x)));
        public Stream<R> flatMap<R>(Function<T, Stream<R>> f) => new Stream<R>(source.SelectMany(x => f(x)));
        public LongStream mapToLong(Func<T, long> f) => new LongStream(source.Select(f));
        public Stream<T> distinct() => new Stream<T>(source.Distinct());
        public Stream<T> sorted() => new Stream<T>(source.OrderBy(x => x));
        public Stream<T> sorted(Comparator<T> c) => new Stream<T>(source.OrderBy(x => x, Comparer<T>.Create((a, b) => c(a, b))));
        public Stream<T> limit(long n) => new Stream<T>(source.Take((int)n));
        public Stream<T> skip(long n) => new Stream<T>(source.Skip((int)n));
        public Stream<T> peek(Consumer<T> c) => new Stream<T>(source.Select(x => { c(x); return x; }));
        public List<T> toList() => new ImmutableList<T>(source);
        public R collect<R>(Collector<T, R> collector) => collector.Collect(source);
        public Optional<T> findFirst() { foreach (var x in source) return Optional<T>.ofNullable(x); return Optional<T>.empty(); }
        public Optional<T> findAny() => findFirst();
        public bool anyMatch(Predicate<T> p) => source.Any(x => p(x));
        public bool allMatch(Predicate<T> p) => source.All(x => p(x));
        public bool noneMatch(Predicate<T> p) => !source.Any(x => p(x));
        public long count() => source.LongCount();
        public void forEach(Consumer<T> c) { foreach (var x in source) c(x); }
        public Optional<T> min(Comparator<T> c) => source.Any() ? Optional<T>.of(source.OrderBy(x => x, Comparer<T>.Create((a, b) => c(a, b))).First()) : Optional<T>.empty();
        public Optional<T> max(Comparator<T> c) => source.Any() ? Optional<T>.of(source.OrderByDescending(x => x, Comparer<T>.Create((a, b) => c(a, b))).First()) : Optional<T>.empty();
        public T reduce(T identity, BinaryOperator<T> op) => source.Aggregate(identity, (a, b) => op(a, b));
        public object[] toArray() => source.Cast<object>().ToArray();
        public Sys.IEnumerator<T> GetEnumerator() => source.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public delegate T BinaryOperator<T>(T a, T b);

    public sealed class LongStream
    {
        private readonly Sys.IEnumerable<long> source;
        public LongStream(Sys.IEnumerable<long> source) { this.source = source; }
        public long sum() => source.Sum();
        public long count() => source.LongCount();
    }

    public sealed class Collector<T, R>
    {
        public readonly Func<Sys.IEnumerable<T>, R> Collect;
        public Collector(Func<Sys.IEnumerable<T>, R> collect) { Collect = collect; }
    }

    public static class Collectors
    {
        public static Collector<T, List<T>> toList<T>() => new Collector<T, List<T>>(s => new ArrayList<T>(s));
        public static Collector<T, Set<T>> toSet<T>() => new Collector<T, Set<T>>(s => new LinkedHashSet<T>(s));
        public static Collector<string, string> joining() => new Collector<string, string>(s => string.Concat(s));
        public static Collector<string, string> joining(string sep) => new Collector<string, string>(s => string.Join(sep, s));
    }

    public static class JCollections
    {
        public static List<T> emptyList<T>() => new ImmutableList<T>(Array.Empty<T>());
        public static Set<T> emptySet<T>() => new LinkedHashSet<T>();
        public static Map<K, V> emptyMap<K, V>() => new LinkedHashMap<K, V>();
        public static List<T> singletonList<T>(T item) => new ImmutableList<T>(new[] { item });
        public static List<T> unmodifiableList<T>(List<T> list) => new ImmutableList<T>(list);
        public static void sort<T>(List<T> list, Comparator<T> c) => list.sort(c);
        public static void reverse<T>(List<T> list) { var items = list.Reverse().ToArray(); list.clear(); foreach (var x in items) list.add(x); }
    }

    public static class JArrays
    {
        public static List<T> asList<T>(params T[] items) => new ArrayList<T>(items);
        public static Stream<T> stream<T>(T[] items) => new Stream<T>(items);
        public static string toString<T>(T[] items) => items == null ? "null" : "[" + string.Join(", ", items.Select(i => JObjects.toString(i))) + "]";
        public static T[] copyOfRange<T>(T[] items, int from, int to) => items.Skip(from).Take(to - from).ToArray();
    }

    /// <summary>Java names on .NET enumerables, so foreach-style Java calls on any collection work.</summary>
    public static class EnumerableExtensions
    {
        public static Stream<T> stream<T>(this Sys.IEnumerable<T> source) => new Stream<T>(source);
    }
}

namespace JavaShim
{
    /// <summary>Static factories of List, Set, Map and Optional; C# cannot call static members of a generic type without its type arguments.</summary>
    public static class JList
    {
        public static List<T> of<T>(params T[] items) => new ImmutableList<T>(items);
        public static List<T> copyOf<T>(Collection<T> items) => new ImmutableList<T>(items);
    }

    public static class JSet
    {
        public static Set<T> of<T>(params T[] items) => new LinkedHashSet<T>(items);
    }

    public static class JMap
    {
        public static void putAll<K, V>(Map<K, V> target, Map<K, V> source) => target.putAll(source);
        public static Map<K, V> of<K, V>() => new LinkedHashMap<K, V>();
        public static Map<K, V> of<K, V>(K k1, V v1) => Map<K, V>.of(k1, v1);
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2) => Map<K, V>.of(k1, v1, k2, v2);
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3) => Map<K, V>.of(k1, v1, k2, v2, k3, v3);
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); return m; }
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4, K k5, V v5) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); m.put(k5, v5); return m; }
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4, K k5, V v5, K k6, V v6) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); m.put(k5, v5); m.put(k6, v6); return m; }
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4, K k5, V v5, K k6, V v6, K k7, V v7) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); m.put(k5, v5); m.put(k6, v6); m.put(k7, v7); return m; }
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4, K k5, V v5, K k6, V v6, K k7, V v7, K k8, V v8) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); m.put(k5, v5); m.put(k6, v6); m.put(k7, v7); m.put(k8, v8); return m; }
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4, K k5, V v5, K k6, V v6, K k7, V v7, K k8, V v8, K k9, V v9) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); m.put(k5, v5); m.put(k6, v6); m.put(k7, v7); m.put(k8, v8); m.put(k9, v9); return m; }
        public static Map<K, V> of<K, V>(K k1, V v1, K k2, V v2, K k3, V v3, K k4, V v4, K k5, V v5, K k6, V v6, K k7, V v7, K k8, V v8, K k9, V v9, K k10, V v10) { var m = new LinkedHashMap<K, V>(); m.put(k1, v1); m.put(k2, v2); m.put(k3, v3); m.put(k4, v4); m.put(k5, v5); m.put(k6, v6); m.put(k7, v7); m.put(k8, v8); m.put(k9, v9); m.put(k10, v10); return m; }
        public static Map<K, V> ofEntries<K, V>(params MapEntry<K, V>[] entries) => Map<K, V>.ofEntries(entries);
        public static MapEntry<K, V> entry<K, V>(K k, V v) => new SimpleEntry<K, V>(k, v);
    }

    public static class JOptional
    {
        public static Optional<T> of<T>(T value) => Optional<T>.of(value);
        public static Optional<T> ofNullable<T>(T value) => Optional<T>.ofNullable(value);
        public static Optional<T> empty<T>() => Optional<T>.empty();
    }
}
