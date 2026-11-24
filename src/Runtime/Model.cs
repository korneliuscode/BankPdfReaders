// SPDX-License-Identifier: EPL-1.0
// Copyright (c) Andreas Buchen and the Portfolio Performance contributors; ported to C# by the BankPdfReaders contributors.
// The part of the Portfolio Performance model (EPL-1.0) that the extractors and their tests use,
// ported by hand with the same behaviour: transactions with units, buy/sell entries, money, securities.
using System;
using System.Linq;
using JavaShim;
using name.abuchen.portfolio.money;
using name.abuchen.portfolio.util;

namespace name.abuchen.portfolio.money
{
    public sealed class Money : IComparable<Money>
    {
        private readonly string currencyCode;
        private readonly long amount;
        private Money(string currencyCode, long amount) { this.currencyCode = JObjects.requireNonNull(currencyCode); this.amount = amount; }
        public static Money of(string currencyCode, long amount) => new Money(currencyCode, amount);
        public string getCurrencyCode() => currencyCode;
        public long getAmount() => amount;
        public bool isZero() => amount == 0;
        public bool isPositive() => amount > 0;
        public bool isNegative() => amount < 0;
        public bool isGreaterThan(Money o) => Check(o).amount < amount;
        public bool isGreaterOrEqualTo(Money o) => Check(o).amount <= amount;
        public bool isLessThan(Money o) => Check(o).amount > amount;
        public bool isLessOrEqualTo(Money o) => Check(o).amount >= amount;
        public Money add(Money o) => of(currencyCode, amount + Check(o).amount);
        public Money subtract(Money o) => of(currencyCode, amount - Check(o).amount);
        public Money divide(long d) => of(currencyCode, (long)Math.Round(amount / (double)d, MidpointRounding.AwayFromZero));
        public Money multiply(long m) => of(currencyCode, amount * m);
        public Money multiplyAndRound(double m) => of(currencyCode, JMath.round(amount * m));
        public Money absolute() => amount >= 0 ? this : of(currencyCode, -amount);
        private Money Check(Money o) => o.currencyCode == currencyCode ? o : throw new IllegalArgumentException("Currency mismatch: " + currencyCode + " vs " + o.currencyCode);
        public int compareTo(Money o) => Check(o).amount.CompareTo(amount) * -1;
        public int CompareTo(Money o) => compareTo(o);
        public override bool Equals(object obj) => obj is Money m && m.currencyCode == currencyCode && m.amount == amount;
        public override int GetHashCode() => HashCode.Combine(currencyCode, amount);
        public override string ToString() => currencyCode + " " + (amount / 100m).ToString("#,##0.00", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
    }

    public sealed partial class CurrencyUnit
    {
        public const string EUR = "EUR";
        public const string USD = "USD";
        private static readonly System.Collections.Generic.Dictionary<string, CurrencyUnit> Cache =
            Data.ToDictionary(d => d.Code, d => new CurrencyUnit(d.Code, d.Name, d.Symbol));
        private readonly string code, displayName, symbol;
        private CurrencyUnit(string code, string displayName, string symbol) { this.code = code; this.displayName = displayName; this.symbol = symbol; }
        public static CurrencyUnit getInstance(string code) => code != null && Cache.TryGetValue(code, out var u) ? u : null;
        public static CurrencyUnit getInstanceBySymbol(string symbol) => symbol == null ? null : Data.Where(d => d.Symbol == symbol).Select(d => Cache[d.Code]).FirstOrDefault();
        public static CurrencyUnit getInstanceByDisplayName(string name) => name == null ? null : Data.Where(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)).Select(d => Cache[d.Code]).FirstOrDefault();
        public static bool containsCurrencyCode(string code) => code != null && Cache.ContainsKey(code);
        public string getCurrencyCode() => code;
        public string getDisplayName() => displayName;
        public string getCurrencySymbol() => symbol;
        public override string ToString() => code;
    }

    /// <summary>Precision of stored values: amounts in cents, shares and quotes with 8 decimals.</summary>
    public class Values<E>
    {
        private readonly int factorValue;
        private readonly int precisionValue;
        internal Values(int precision) { precisionValue = precision; factorValue = (int)Math.Pow(10, precision); }
        public int factor() => factorValue;
        public double divider() => factorValue;
        public int precision() => precisionValue;
        public BigDecimal getBigDecimalFactor() => BigDecimal.valueOf((long)factorValue);
        public long factorize(double value) => JMath.round(value * factorValue);
        public virtual string format(E value) => JObjects.toString(value);
    }

    public static class Values
    {
        public static readonly MathContext MC = new MathContext(10, RoundingMode.HALF_UP);
        public static readonly Values<long> Amount = new Values<long>(2);
        public static readonly Values<Money> Money = new Values<Money>(2);
        public static readonly Values<long> AmountFraction = new Values<long>(5);
        public static readonly Values<long> Share = new Values<long>(8);
        public static readonly Values<long> Quote = new Values<long>(8);
        public static readonly Values<BigDecimal> ExchangeRate = new Values<BigDecimal>(0);
        public static readonly Values<int> Index = new Values<int>(2);
    }

    /// <summary>The term and base currency of a rate, as PP's CurrencyConverter names them.</summary>
    public interface CurrencyConverter
    {
        string getTermCurrency();
    }
}

namespace name.abuchen.portfolio.model
{
    public interface Annotated
    {
        string getNote();
        void setNote(string note);
    }

    public interface CrossEntry
    {
        void setSource(string source);
        string getSource();
    }

    public class Security : Annotated
    {
        private string name, currencyCode, targetCurrencyCode, isin, tickerSymbol, wkn, feed, note;
        private bool retired;
        private readonly string uuid = Guid.NewGuid().ToString();
        public Security() { }
        public Security(string name, string currencyCode) { this.name = name; this.currencyCode = currencyCode; }
        public Security(string name, string isin, string tickerSymbol, string feed) { this.name = name; this.isin = isin; this.tickerSymbol = tickerSymbol; this.feed = feed; }
        public string getUUID() => uuid;
        public string getName() => name;
        public void setName(string v) => name = v;
        public string getCurrencyCode() => currencyCode;
        public void setCurrencyCode(string v) => currencyCode = v;
        public string getTargetCurrencyCode() => targetCurrencyCode;
        public void setTargetCurrencyCode(string v) => targetCurrencyCode = v;
        public string getIsin() => isin;
        public void setIsin(string v) => isin = v;
        public string getTickerSymbol() => tickerSymbol;
        public void setTickerSymbol(string v) => tickerSymbol = v;
        public string getTickerSymbolWithoutStockMarket() { if (tickerSymbol == null) return null; int p = tickerSymbol.IndexOf('.'); return p >= 0 ? tickerSymbol.Substring(0, p) : tickerSymbol; }
        public string getWkn() => wkn;
        public void setWkn(string v) => wkn = v;
        public string getFeed() => feed;
        public string getNote() => note;
        public void setNote(string v) => note = v;
        private readonly System.Collections.Generic.List<SecurityProperty> properties = new();
        public void addProperty(SecurityProperty p) => properties.Add(p);
        public Optional<string> getPropertyValue(SecurityProperty.Type type, string name)
        {
            foreach (var p in properties) if (p.getType() == type && p.getName() == name) return Optional<string>.ofNullable(p.getValue());
            return Optional<string>.empty();
        }
        public bool isRetired() => retired;
        public void setRetired(bool v) => retired = v;
        public override string ToString() => name;
    }

    public sealed class SecurityProperty
    {
        public enum Type { MARKET, FEED, FEATURE, DATA }
        private readonly Type type;
        private readonly string name, value;
        public SecurityProperty(Type type, string name, string value) { this.type = type; this.name = name; this.value = value; }
        public Type getType() => type;
        public string getName() => name;
        public string getValue() => value;
    }

    public class Client
    {
        private string baseCurrency = CurrencyUnit.EUR;
        private readonly ArrayList<Security> securities = new ArrayList<Security>();
        public string getBaseCurrency() => baseCurrency;
        public void setBaseCurrency(string v) => baseCurrency = v;
        public List<Security> getSecurities() => JCollections.unmodifiableList(securities);
        public void addSecurity(Security s) => securities.add(s);
    }

    public class Account
    {
        private string currencyCode = CurrencyUnit.EUR;
        public string getCurrencyCode() => currencyCode;
        public void setCurrencyCode(string code) => currencyCode = code;
    }

    public class Portfolio { }

    public abstract class Transaction : Annotated
    {
        public sealed class Unit
        {
            public enum Type { GROSS_VALUE, TAX, FEE }

            private readonly Type type;
            private readonly Money amount;
            private readonly Money forex;
            private readonly BigDecimal exchangeRate;

            public Unit(Type type, Money amount)
            {
                this.type = type;
                this.amount = JObjects.requireNonNull(amount);
                if (type == Type.GROSS_VALUE) throw new IllegalArgumentException("Gross value without forex: " + amount);
            }

            public Unit(Type type, Money amount, Money forex, BigDecimal exchangeRate) : this(type, amount, forex, exchangeRate, true) { }

            private Unit(Type type, Money amount, Money forex, BigDecimal exchangeRate, bool doValidityCheck)
            {
                this.type = type;
                this.amount = JObjects.requireNonNull(amount);
                this.forex = JObjects.requireNonNull(forex);
                this.exchangeRate = JObjects.requireNonNull(exchangeRate);
                if (doValidityCheck && !isWithinRoundingTolerance(amount, forex, exchangeRate))
                    throw new IllegalArgumentException(MessageFormat.format(Messages.MsgErrorIllegalForexUnit, type.ToString(), forex, exchangeRate, amount));
            }

            public static bool isWithinRoundingTolerance(Money amount, Money forex, BigDecimal exchangeRate)
            {
                long upper = JMath.round(exchangeRate.add(BigDecimal.valueOf(0.003)).multiply(BigDecimal.valueOf(forex.getAmount())).doubleValue());
                long lower = JMath.round(exchangeRate.add(BigDecimal.valueOf(-0.003)).multiply(BigDecimal.valueOf(forex.getAmount())).doubleValue());
                if (lower > upper) (lower, upper) = (upper, lower);
                if (amount.getAmount() < lower || amount.getAmount() > upper)
                {
                    upper = BigDecimal.valueOf(amount.getAmount() + 1).divide(exchangeRate, Values.MC).setScale(0, RoundingMode.HALF_EVEN).longValue();
                    lower = BigDecimal.valueOf(amount.getAmount() - 1).divide(exchangeRate, Values.MC).setScale(0, RoundingMode.HALF_EVEN).longValue();
                    if (lower > upper) (lower, upper) = (upper, lower);
                    if (forex.getAmount() < lower || forex.getAmount() > upper) return false;
                }
                return true;
            }

            public Type getType() => type;
            public Money getAmount() => amount;
            public Money getForex() => forex;
            public BigDecimal getExchangeRate() => exchangeRate;
            public override string ToString() => type + " " + amount + (forex != null ? " (" + forex + " @ " + exchangeRate + ")" : "");
        }

        private LocalDateTime date;
        private string currencyCode;
        private long amount;
        private Security security;
        private long shares;
        private string note;
        private string source;
        private ArrayList<Unit> units;
        private CrossEntry crossEntry;

        public LocalDateTime getDateTime() => date;
        public void setDateTime(LocalDateTime d) => date = d;
        public string getCurrencyCode() => currencyCode;
        public void setCurrencyCode(string c) => currencyCode = c;
        public long getAmount() => amount;
        public void setAmount(long a) => amount = a;
        public Money getMonetaryAmount() => Money.of(currencyCode, amount);
        public void setMonetaryAmount(Money m) { currencyCode = m.getCurrencyCode(); amount = m.getAmount(); }
        public Security getSecurity() => security;
        public Optional<Security> getOptionalSecurity() => Optional<Security>.ofNullable(security);
        public void setSecurity(Security s) => security = s;
        public long getShares() => shares;
        public void setShares(long s) => shares = s;
        public string getNote() => note;
        public void setNote(string n) => note = n;
        public string getSource() => source;
        public void setSource(string s) => source = s;
        public CrossEntry getCrossEntry() => crossEntry;
        public void setCrossEntry(CrossEntry e) => crossEntry = e;

        public Stream<Unit> getUnits() => new Stream<Unit>(units != null ? units.ToArray() : Array.Empty<Unit>());
        public Optional<Unit> getUnit(Unit.Type type) => getUnits().filter(u => u.getType() == type).findAny();
        public void clearUnits() => units = null;

        public void addUnit(Unit unit)
        {
            JObjects.requireNonNull(unit.getAmount());
            if (unit.getAmount().getCurrencyCode() != currencyCode)
                throw new IllegalArgumentException(MessageFormat.format(Messages.MsgErrorUnitCurrencyMismatch, unit.getType().ToString(), unit.getAmount().getCurrencyCode(), currencyCode));
            (units ??= new ArrayList<Unit>()).add(unit);
        }

        public void removeUnit(Unit unit) => (units ??= new ArrayList<Unit>()).remove(unit);
        public void removeUnits(Unit.Type type) => (units ??= new ArrayList<Unit>()).removeIf(u => u.getType() == type);

        public Money getUnitSum(Unit.Type type) => Money.of(currencyCode, getUnits().filter(u => u.getType() == type).Sum(u => u.getAmount().getAmount()));
        public Money getUnitSum(Unit.Type first, params Unit.Type[] rest) => Money.of(currencyCode, getUnits().filter(u => u.getType() == first || rest.Contains(u.getType())).Sum(u => u.getAmount().getAmount()));

        public abstract Money getGrossValue();
    }

    public class AccountTransaction : Transaction
    {
        public enum Type { DEPOSIT, REMOVAL, INTEREST, INTEREST_CHARGE, DIVIDENDS, FEES, FEES_REFUND, TAXES, TAX_REFUND, BUY, SELL, TRANSFER_IN, TRANSFER_OUT }

        private Type type;
        public AccountTransaction() { }
        public AccountTransaction(Type type) { this.type = type; }
        private LocalDateTime exDate;
        public LocalDateTime getExDate() => exDate;
        public void setExDate(LocalDateTime d) => exDate = d;
        public Type getType() => type;
        public void setType(Type t) => type = t;

        public long getGrossValueAmount()
        {
            long taxAndFees = getUnits().filter(u => u.getType() == Unit.Type.TAX || u.getType() == Unit.Type.FEE).Sum(u => u.getAmount().getAmount());
            return getAmount() + (type.isCredit() ? taxAndFees : -taxAndFees);
        }

        public override Money getGrossValue() => Money.of(getCurrencyCode(), getGrossValueAmount());
    }

    public class PortfolioTransaction : Transaction
    {
        public enum Type { BUY, SELL, TRANSFER_IN, TRANSFER_OUT, DELIVERY_INBOUND, DELIVERY_OUTBOUND }

        private Type type;
        public PortfolioTransaction() { }
        public PortfolioTransaction(Type type) { this.type = type; }
        public Type getType() => type;
        public void setType(Type t) => type = t;

        public override Money getGrossValue()
        {
            long taxAndFees = getUnits().filter(u => u.getType() == Unit.Type.TAX || u.getType() == Unit.Type.FEE).Sum(u => u.getAmount().getAmount());
            return Money.of(getCurrencyCode(), getAmount() + (type.isPurchase() ? -taxAndFees : taxAndFees));
        }

        public Money getGrossPricePerShare() => getShares() == 0 ? Money.of(getCurrencyCode(), 0) : Money.of(getCurrencyCode(), (long)Math.Round(getGrossValue().getAmount() * Values.Share.divider() / getShares()));
    }

    public static class TypeExtensions
    {
        public static bool isDebit(this AccountTransaction.Type t) => t is AccountTransaction.Type.REMOVAL or AccountTransaction.Type.INTEREST_CHARGE or AccountTransaction.Type.FEES or AccountTransaction.Type.TAXES or AccountTransaction.Type.BUY or AccountTransaction.Type.TRANSFER_OUT;
        public static bool isCredit(this AccountTransaction.Type t) => !t.isDebit();
        public static bool isPurchase(this PortfolioTransaction.Type t) => t is PortfolioTransaction.Type.BUY or PortfolioTransaction.Type.TRANSFER_IN or PortfolioTransaction.Type.DELIVERY_INBOUND;
        public static bool isLiquidation(this PortfolioTransaction.Type t) => !t.isPurchase();
        public static string name(this Enum e) => e.ToString();
        public static int ordinal(this Enum e) => Convert.ToInt32(e);
    }

    public class BuySellEntry : CrossEntry, Annotated
    {
        private readonly PortfolioTransaction portfolioTransaction;
        private readonly AccountTransaction accountTransaction;

        public BuySellEntry()
        {
            portfolioTransaction = new PortfolioTransaction();
            portfolioTransaction.setCrossEntry(this);
            accountTransaction = new AccountTransaction();
            accountTransaction.setCrossEntry(this);
        }

        public BuySellEntry(PortfolioTransaction.Type type) : this() { setType(type); }

        public PortfolioTransaction getPortfolioTransaction() => portfolioTransaction;
        public AccountTransaction getAccountTransaction() => accountTransaction;
        // Importing into a client is not part of the port: an entry has no portfolio and no account yet.
        public Portfolio getPortfolio() => null;
        public Account getAccount() => null;
        public void setDate(LocalDateTime d) { portfolioTransaction.setDateTime(d); accountTransaction.setDateTime(d); }
        public void setType(PortfolioTransaction.Type t) { portfolioTransaction.setType(t); accountTransaction.setType(Enum.Parse<AccountTransaction.Type>(t.ToString())); }
        public void setSecurity(Security s) { portfolioTransaction.setSecurity(s); accountTransaction.setSecurity(s); }
        public void setShares(long s) => portfolioTransaction.setShares(s);
        public void setAmount(long a) { portfolioTransaction.setAmount(a); accountTransaction.setAmount(a); }
        public void setCurrencyCode(string c) { portfolioTransaction.setCurrencyCode(c); accountTransaction.setCurrencyCode(c); }
        public void setMonetaryAmount(Money m) { portfolioTransaction.setMonetaryAmount(m); accountTransaction.setMonetaryAmount(m); }
        public string getNote() => portfolioTransaction.getNote();
        public void setNote(string n) { portfolioTransaction.setNote(n); accountTransaction.setNote(n); }
        public string getSource() => portfolioTransaction.getSource();
        public void setSource(string s) { portfolioTransaction.setSource(s); accountTransaction.setSource(s); }
    }

    public class AccountTransferEntry : CrossEntry, Annotated
    {
        private readonly AccountTransaction source = new AccountTransaction(AccountTransaction.Type.TRANSFER_OUT);
        private readonly AccountTransaction target = new AccountTransaction(AccountTransaction.Type.TRANSFER_IN);
        public AccountTransaction getSourceTransaction() => source;
        public AccountTransaction getTargetTransaction() => target;
        public void setDate(LocalDateTime d) { source.setDateTime(d); target.setDateTime(d); }
        public void setAmount(long a) { source.setAmount(a); target.setAmount(a); }
        public void setCurrencyCode(string c) { source.setCurrencyCode(c); target.setCurrencyCode(c); }
        public string getNote() => source.getNote();
        public void setNote(string n) { source.setNote(n); target.setNote(n); }
        public string getSource() => source.getSource();
        public void setSource(string s) { source.setSource(s); target.setSource(s); }
    }

    public class PortfolioTransferEntry : CrossEntry, Annotated
    {
        private readonly PortfolioTransaction source = new PortfolioTransaction();
        private readonly PortfolioTransaction target = new PortfolioTransaction();
        public PortfolioTransaction getSourceTransaction() => source;
        public PortfolioTransaction getTargetTransaction() => target;
        public string getNote() => source.getNote();
        public void setNote(string n) { source.setNote(n); target.setNote(n); }
        public string getSource() => source.getSource();
        public void setSource(string s) { source.setSource(s); target.setSource(s); }
    }

    /// <summary>A map of string keys to values with typed accessors, as PP's TypedMap.</summary>
    public class TypedMap : HashMap<string, object>
    {
        public bool getBoolean(string key) => get(key) is bool b && b;
        public void putBoolean(string key, bool value) => put(key, value);
        public string getString(string key) => get(key) as string;
        public void putString(string key, string value) => put(key, value);
        /// <summary>putAll(Map&lt;? extends String, ? extends Object&gt;) of Java: any value type.</summary>
        public void putAll<V2>(Map<string, V2> other) where V2 : class { foreach (var e in other.entrySet()) put(e.getKey(), e.getValue()); }
    }
}

namespace name.abuchen.portfolio.util
{
    public static class TextUtil
    {
        private const string VALID_NUM_CHARACTERS = "0123456789,.'-";

        public static string trim(string value)
        {
            if (value == null) return null;
            int len = value.Length, st = 0;
            while (st < len && isWhitespace(value[st])) st++;
            while (st < len && isWhitespace(value[len - 1])) len--;
            return st > 0 || len < value.Length ? value.Substring(st, len - st) : value;
        }

        public static bool isWhitespace(char c) => JCharacter.isWhitespace(c) || JCharacter.isSpaceChar(c) || c == '﻿';
        public static string[] trim(string[] values) => values == null ? Array.Empty<string>() : values.Select(trim).ToArray();
        public static string stripBlanks(string input) => input == null ? null : Pattern.compile("\\s").matcher(input).replaceAll("");
        public static string stripBlanksAndUnderscores(string input) => input == null ? null : Pattern.compile("[\\s_]").matcher(input).replaceAll("");
        public static string replaceSingleBlank(string input) => input?.replaceAll("(?<!\\s)\\s(?!\\s)", "");
        public static string replaceMultipleBlanks(string input) => input == null ? null : Pattern.compile("\\s+").matcher(input).replaceAll(" ");

        public static string stripNonNumberCharacters(string value)
        {
            int start = 0, len = value.Length;
            while (start < len && VALID_NUM_CHARACTERS.IndexOf(value[start]) < 0) start++;
            while (start < len && VALID_NUM_CHARACTERS.IndexOf(value[len - 1]) < 0) len--;
            return start > 0 || len < value.Length ? value.Substring(start, len - start) : value;
        }

        public static string concatenate(string first, string second, string separator)
        {
            if (first == null && second == null) return null;
            if (first != null && second == null) return trim(first);
            if (first != null && first == second) return trim(first);
            return first == null ? trim(second) : trim(first) + separator + trim(second);
        }
    }

    public static class AdditionalLocales
    {
        public static readonly Locale SPAIN = Locale.forLanguageTag("es-ES");
        public static readonly Locale MEXICO = Locale.forLanguageTag("es-MX");
        public static readonly Locale BELGIAN = Locale.forLanguageTag("nl");
    }

    /// <summary>new Pair&lt;&gt;(a, b) where Java infers the type arguments from the target.</summary>
    public static class Pair
    {
        public static Pair<K, V> of<K, V>(K left, V right) => new(left, right);
    }

    public sealed class Pair<K, V>
    {
        private readonly K left;
        private readonly V right;
        public Pair(K left, V right) { this.left = left; this.right = right; }
        public K getKey() => left;
        public V getValue() => right;
        public K getLeft() => left;
        public V getRight() => right;
        public override bool Equals(object o) => o is Pair<K, V> other && Equals(left, other.left) && Equals(right, other.right);
        public override int GetHashCode() => System.HashCode.Combine(left, right);
        public override string ToString() => "(" + left + ", " + right + ")";
    }
}

namespace name.abuchen.portfolio
{
    public static class PortfolioLog
    {
        public static void error(Exception e) => Console.Error.WriteLine(e);
        public static void error(string message) => Console.Error.WriteLine(message);
        public static void warning(string message) => Console.Error.WriteLine(message);
    }
}
