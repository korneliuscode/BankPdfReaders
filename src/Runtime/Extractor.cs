// SPDX-License-Identifier: EPL-1.0
// Copyright (c) Andreas Buchen and the Portfolio Performance contributors; ported to C# by the BankPdfReaders contributors.
// The extraction contract of Portfolio Performance (EPL-1.0), ported by hand: the extractor interface,
// the result items, the input file, the security cache and the one-of section of PDFParser.
using System;
using System.IO;
using System.Linq;
using JavaShim;
using name.abuchen.portfolio.model;
using name.abuchen.portfolio.money;
using name.abuchen.portfolio.datatransfer.pdf;

namespace name.abuchen.portfolio.datatransfer
{
    /// <summary>Applying items to a client is not part of the port; the type exists for the signatures.</summary>
    public interface ImportAction
    {
        /// <summary>The outcome of a check of an item, as Portfolio Performance's import checks report it.</summary>
        public sealed class Status
        {
            public enum Code { OK, SKIP, WARNING, ERROR }
            public static readonly Status OK_STATUS = new(Code.OK, null);
            private readonly Code code;
            private readonly string message;
            public Status(Code code, string message) { this.code = code; this.message = message; }
            public Code getCode() => code;
            public string getMessage() => message;
            public override string ToString() => code + (message == null ? "" : ": " + message);
        }
        public interface Context { }
    }

    public class DuplicateSecurityException : IllegalArgumentException
    {
        public DuplicateSecurityException(string message) : base(message) { }
    }

    public interface Extractor
    {
        string getLabel();

        List<Item> extract(SecurityCache securityCache, InputFile inputFile, List<Exception> errors);

        void postProcessing(List<Item> result) { }

        /// <summary>Extracts the given files with a fresh security cache and adds an item for every new security.</summary>
        List<Item> extract(List<InputFile> files, List<Exception> errors) => ExtractAll(this, files, errors);

        /// <summary>The default extract of PP; classes call it as well, since C# does not inherit default methods into the class.</summary>
        public static List<Item> ExtractAll(Extractor extractor, List<InputFile> files, List<Exception> errors)
        {
            var client = extractor is AbstractPDFExtractor pdf ? pdf.getClient() : throw new IllegalArgumentException("can't evaluate client");
            var cache = new SecurityCache(client);
            var result = new ArrayList<Item>();
            foreach (var f in files) result.addAll(extractor.extract(cache, f, errors));
            extractor.postProcessing(result);
            cache.addMissingSecurityItems(result);
            return result;
        }

        public class InputFile
        {
            private readonly string name;
            public InputFile(string name) { this.name = name; }
            public JFile getFile() => new JFile(name);
            public string getName() => name;
        }

        public abstract class Item
        {
            private readonly HashMap<string, object> data = new HashMap<string, object>();
            private string failureMessage;
            private bool investmentPlanItem;

            public abstract Annotated getSubject();
            public abstract Security getSecurity();
            public abstract void setSecurity(Security security);
            public abstract string getTypeInformation();
            public abstract LocalDateTime getDate();
            public virtual Money getAmount() => null;
            public virtual long getShares() => 0;
            public string getFailureMessage() => failureMessage;
            public void setFailureMessage(string m) => failureMessage = m;
            public bool isFailure() => failureMessage != null;
            public bool isSkipped() => this is SkippedItem;
            public virtual string getSource() => null;
            public abstract void setNote(string note);
            public virtual ImportAction.Status apply(ImportAction action, ImportAction.Context context) => throw new UnsupportedOperationException();
            public object getData(string key) => data.get(key);
            public void setData(string key, object value) => data.put(key, value);
            private Account accountPrimary, accountSecondary;
            private Portfolio portfolioPrimary, portfolioSecondary;
            public Account getAccountPrimary() => accountPrimary;
            public void setAccountPrimary(Account a) => accountPrimary = a;
            public Account getAccountSecondary() => accountSecondary;
            public void setAccountSecondary(Account a) => accountSecondary = a;
            public Portfolio getPortfolioPrimary() => portfolioPrimary;
            public void setPortfolioPrimary(Portfolio p) => portfolioPrimary = p;
            public Portfolio getPortfolioSecondary() => portfolioSecondary;
            public void setPortfolioSecondary(Portfolio p) => portfolioSecondary = p;
            public bool isInvestmentPlanItem() => investmentPlanItem;
            public void setInvestmentPlanItem(bool flag) => investmentPlanItem = flag;
            public override string ToString() => getDate() + " " + getTypeInformation() + " " + getAmount() + " " + getSecurity()?.getName() + " " + getSource();
        }

        public class TransactionItem : Item
        {
            private readonly name.abuchen.portfolio.model.Transaction transaction;

            public TransactionItem(AccountTransaction transaction)
            {
                if (transaction.getType() is AccountTransaction.Type.BUY or AccountTransaction.Type.SELL or AccountTransaction.Type.TRANSFER_IN or AccountTransaction.Type.TRANSFER_OUT)
                    throw new UnsupportedOperationException();
                this.transaction = transaction;
            }

            public TransactionItem(PortfolioTransaction transaction)
            {
                if (transaction.getType() is PortfolioTransaction.Type.BUY or PortfolioTransaction.Type.SELL or PortfolioTransaction.Type.TRANSFER_IN or PortfolioTransaction.Type.TRANSFER_OUT)
                    throw new UnsupportedOperationException();
                this.transaction = transaction;
            }

            /// <summary>Java resolves the overload at compile time; the translated lambdas pass the base type.</summary>
            public TransactionItem(object transaction)
            {
                switch (transaction)
                {
                    case AccountTransaction at:
                        if (at.getType() is AccountTransaction.Type.BUY or AccountTransaction.Type.SELL or AccountTransaction.Type.TRANSFER_IN or AccountTransaction.Type.TRANSFER_OUT)
                            throw new UnsupportedOperationException();
                        this.transaction = at;
                        break;
                    case PortfolioTransaction pt:
                        if (pt.getType() is PortfolioTransaction.Type.BUY or PortfolioTransaction.Type.SELL or PortfolioTransaction.Type.TRANSFER_IN or PortfolioTransaction.Type.TRANSFER_OUT)
                            throw new UnsupportedOperationException();
                        this.transaction = pt;
                        break;
                    default: throw new UnsupportedOperationException();
                }
            }

            public override Annotated getSubject() => transaction;
            public override string getTypeInformation() => transaction is AccountTransaction at ? at.getType().ToString() : ((PortfolioTransaction)transaction).getType().ToString();
            public override LocalDateTime getDate() => transaction.getDateTime();
            public override Money getAmount() => transaction.getCurrencyCode() != null ? Money.of(transaction.getCurrencyCode(), transaction.getAmount()) : null;
            public override long getShares() => transaction.getShares();
            public override Security getSecurity() => transaction.getSecurity();
            public override void setSecurity(Security s) => transaction.setSecurity(s);
            public override void setNote(string note) => transaction.setNote(note);
            public override string getSource() => transaction.getSource();
        }

        public class BuySellEntryItem : Item
        {
            private readonly BuySellEntry entry;
            public BuySellEntryItem(BuySellEntry entry) { this.entry = entry; }
            public BuySellEntryItem(object entry) { this.entry = (BuySellEntry)entry; }
            public override Annotated getSubject() => entry;
            public override string getTypeInformation() => entry.getAccountTransaction().getType().ToString();
            public override LocalDateTime getDate() => entry.getAccountTransaction().getDateTime();
            public override Money getAmount() => Money.of(entry.getAccountTransaction().getCurrencyCode(), entry.getAccountTransaction().getAmount());
            public override long getShares() => entry.getPortfolioTransaction().getShares();
            public override Security getSecurity() => entry.getPortfolioTransaction().getSecurity();
            public override void setSecurity(Security s) => entry.setSecurity(s);
            public override void setNote(string note) => entry.setNote(note);
            public override string getSource() => entry.getSource();
        }

        public class AccountTransferItem : Item
        {
            private readonly AccountTransferEntry entry;
            private readonly bool isOutbound;
            public AccountTransferItem(AccountTransferEntry entry, bool isOutbound) { this.entry = entry; this.isOutbound = isOutbound; }
            public override Annotated getSubject() => entry;
            public override string getTypeInformation() => "TRANSFER";
            public override LocalDateTime getDate() => entry.getSourceTransaction().getDateTime();
            public override Money getAmount() => entry.getSourceTransaction().getMonetaryAmount();
            public override Security getSecurity() => null;
            public override void setSecurity(Security s) => throw new UnsupportedOperationException();
            public override void setNote(string note) => entry.setNote(note);
            public override string getSource() => entry.getSource();
        }

        public class PortfolioTransferItem : Item
        {
            private readonly PortfolioTransferEntry entry;
            public PortfolioTransferItem(PortfolioTransferEntry entry) { this.entry = entry; }
            public override Annotated getSubject() => entry;
            public override string getTypeInformation() => "TRANSFER";
            public override LocalDateTime getDate() => entry.getSourceTransaction().getDateTime();
            public override Money getAmount() => entry.getSourceTransaction().getMonetaryAmount();
            public override long getShares() => entry.getSourceTransaction().getShares();
            public override Security getSecurity() => entry.getSourceTransaction().getSecurity();
            public override void setSecurity(Security s) { entry.getSourceTransaction().setSecurity(s); entry.getTargetTransaction().setSecurity(s); }
            public override void setNote(string note) => entry.setNote(note);
            public override string getSource() => entry.getSource();
        }

        public class SecurityItem : Item
        {
            private readonly Security security;
            public SecurityItem(Security security) { this.security = security; }
            public override Annotated getSubject() => security;
            public override string getTypeInformation() => Messages.LabelSecurity;
            public override LocalDateTime getDate() => null;
            public override Security getSecurity() => security;
            public override void setSecurity(Security s) => throw new UnsupportedOperationException();
            public override void setNote(string note) => security.setNote(note);
        }

        public class SkippedItem : Item
        {
            private sealed class SkippedSubject : Annotated
            {
                private string note;
                public string getNote() => note;
                public void setNote(string n) => note = n;
            }

            private readonly string skipReason;
            private readonly Item originalItem;
            private readonly LocalDateTime dateTime;
            private readonly Money amount;
            private readonly long shares;
            private readonly string typeInformation;
            private readonly string source;
            private readonly Security security;
            private readonly SkippedSubject subject = new SkippedSubject();

            public SkippedItem(Item item, string reason)
            {
                skipReason = reason;
                originalItem = item;
                dateTime = item.getDate();
                amount = item.getAmount();
                shares = item.getShares();
                typeInformation = item.getTypeInformation();
                source = item.getSource();
                security = item.getSecurity();
            }

            public string getSkipReason() => skipReason;
            public Item getOriginalItem() => originalItem;
            public override Annotated getSubject() => subject;
            public override string getTypeInformation() => typeInformation;
            public override LocalDateTime getDate() => dateTime;
            public override Money getAmount() => amount;
            public override long getShares() => shares;
            public override Security getSecurity() => security;
            public override void setSecurity(Security s) => throw new UnsupportedOperationException();
            public override void setNote(string note) => subject.setNote(note);
            public override string getSource() => source;
        }
    }

    /// <summary>The name of a file, as java.io.File.getName() returns it.</summary>
    public sealed class JFile
    {
        private readonly string path;
        public JFile(string path) { this.path = path; }
        public string getName() => Path.GetFileName(path);
        public string getPath() => path;
    }

    public class SecurityCache
    {
        private static readonly Security DUPLICATE_SECURITY_MARKER = new Security(null, null);
        private static readonly string[] MESSAGES = { Messages.MsgErrorDuplicateISIN, Messages.MsgErrorDuplicateTicker, Messages.MsgErrorDuplicateWKN, Messages.MsgErrorDuplicateName };

        private readonly Client client;
        private readonly System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, Security>> localMaps = new();
        private readonly System.Collections.Generic.HashSet<Security> created = new();

        public SecurityCache(Client client)
        {
            this.client = client;
            System.Collections.Generic.Dictionary<string, Security> Build(Func<Security, string> key)
            {
                var map = new System.Collections.Generic.Dictionary<string, Security>();
                foreach (var s in client.getSecurities())
                {
                    var k = key(s);
                    if (string.IsNullOrEmpty(k)) continue;
                    if (!map.TryGetValue(k, out var l)) { map[k] = s; continue; }
                    // Same merge as PP: a retired security yields to an active one, two active ones are a duplicate.
                    if (l == DUPLICATE_SECURITY_MARKER) map[k] = s.isRetired() ? DUPLICATE_SECURITY_MARKER : s;
                    else if (l.isRetired() ^ s.isRetired()) map[k] = !l.isRetired() ? l : s;
                    else map[k] = DUPLICATE_SECURITY_MARKER;
                }
                return map;
            }
            localMaps.Add(Build(s => s.getIsin()));
            localMaps.Add(Build(s => s.getTickerSymbolWithoutStockMarket()));
            localMaps.Add(Build(s => s.getWkn()));
            localMaps.Add(Build(s => s.getName()));
        }

        public Security lookup(string isin, string tickerSymbol, string wkn, string name, Supplier<Security> creationFunction)
        {
            var attributes = new[] { isin, Prefix(tickerSymbol), wkn, name };
            int duplicate = -1;
            for (int ii = 0; ii < 3; ii++)
            {
                if (attributes[ii] == null) continue;
                localMaps[ii].TryGetValue(attributes[ii], out var security);
                if (security != null && security != DUPLICATE_SECURITY_MARKER) return security;
                if (duplicate < 0 && security == DUPLICATE_SECURITY_MARKER) duplicate = ii;
            }
            if (duplicate >= 0) throw new DuplicateSecurityException(MessageFormat.format(MESSAGES[duplicate], attributes[duplicate]));

            var byName = LookupByName(isin, tickerSymbol, wkn, name);
            if (byName != null) return byName;

            var created1 = creationFunction();
            created.Add(created1);
            created1.setIsin(isin);
            created1.setWkn(wkn);
            created1.setTickerSymbol(tickerSymbol);
            created1.setName(name);
            for (int ii = 0; ii < localMaps.Count; ii++)
                if (attributes[ii] != null) localMaps[ii][attributes[ii]] = created1;
            return created1;
        }

        private static string Prefix(string ticker)
        {
            if (string.IsNullOrEmpty(ticker)) return null;
            int p = ticker.IndexOf('.');
            return p >= 0 ? ticker.Substring(0, p) : ticker;
        }

        private Security LookupByName(string isin, string ticker, string wkn, string name)
        {
            if (name == null || !localMaps[3].TryGetValue(name, out var s) || s == DUPLICATE_SECURITY_MARKER) return null;
            static bool Differ(string a, string b) => a != null && b != null && !a.Equals(b, StringComparison.OrdinalIgnoreCase);
            if (Differ(isin, s.getIsin()) || Differ(ticker, s.getTickerSymbol()) || Differ(Prefix(ticker), Prefix(s.getTickerSymbol())) || Differ(wkn, s.getWkn())) return null;
            return s;
        }

        public bool wasCreated(Security security) => created.Contains(security);

        public void addMissingSecurityItems(List<Extractor.Item> items)
        {
            var available = new System.Collections.Generic.HashSet<Security>(client.getSecurities());
            foreach (var i in items) if (i is Extractor.SecurityItem) available.Add(i.getSecurity());
            foreach (var item in items.ToArray())
            {
                if (item is Extractor.SecurityItem || item.getSecurity() == null) continue;
                if (available.Add(item.getSecurity())) items.add(new Extractor.SecurityItem(item.getSecurity()));
            }
        }
    }
}

namespace name.abuchen.portfolio.datatransfer.pdf
{
    /// <summary>Text of a PDF document; for tests, the extracted text kept as a file next to the test.</summary>
    public class PDFInputFile : name.abuchen.portfolio.datatransfer.Extractor.InputFile
    {
        private readonly string text;

        public PDFInputFile(string name, string extractedText) : base(name)
        {
            // Horizontal whitespace becomes a plain blank, carriage returns go.
            text = Pattern.compile("\\h").matcher(extractedText).replaceAll(" ").Replace("\r", "");
        }

        public string getText() => text;

        /// <summary>Test files live in TestData/&lt;last namespace segment&gt;/ next to the test assembly.</summary>
        public static List<name.abuchen.portfolio.datatransfer.Extractor.InputFile> loadTestCase(JClass testCase, params string[] filenames)
        {
            var answer = new ArrayList<name.abuchen.portfolio.datatransfer.Extractor.InputFile>();
            foreach (var f in filenames) answer.add(loadSingleTestCase(testCase, f));
            return answer;
        }

        public static PDFInputFile loadSingleTestCase(JClass testCase, string filename)
        {
            var ns = testCase.Namespace;
            var folder = ns.Substring(ns.LastIndexOf('.') + 1);
            var path = Path.Combine(AppContext.BaseDirectory, "TestData", folder, filename);
            return new PDFInputFile(filename, File.ReadAllText(path));
        }

        public static List<name.abuchen.portfolio.datatransfer.Extractor.InputFile> createTestCase(string filename, string text)
        {
            var answer = new ArrayList<name.abuchen.portfolio.datatransfer.Extractor.InputFile>();
            answer.add(new PDFInputFile(filename, text));
            return answer;
        }
    }

    public sealed partial class PDFParser
    {
        /// <summary>
        /// The section that tries its alternatives in order and takes the first that parses. In PP this is an
        /// anonymous subclass inside Transaction.internalOneOf.
        /// </summary>
        public sealed class OneOfSection<T> : Section<T>
        {
            private readonly List<Section<T>> subSections;
            private readonly bool isOptional;

            public OneOfSection(Transaction<T> owner, List<Section<T>> subSections, bool isOptional) : base(owner, null)
            {
                this.subSections = subSections;
                this.isOptional = isOptional;
            }

            public override List<string> getIds() => subSections.stream().filter(s => s.id_ != null).map(s => s.id_).toList();

            public override void parse(string filename, name.abuchen.portfolio.datatransfer.DocumentContext documentContext, string[] lines, int lineNo, int lineNoEnd, TransactionContext ctx, T target)
            {
                var errors = new ArrayList<string>();
                foreach (var section in subSections)
                {
                    try
                    {
                        section.parse(filename, documentContext, lines, lineNo, lineNoEnd, ctx, target);
                        return;
                    }
                    catch (name.abuchen.portfolio.datatransfer.DuplicateSecurityException) { throw; }
                    catch (IllegalArgumentException e) { errors.add(e.Message); }
                }
                if (!isOptional)
                    throw new IllegalArgumentException(MessageFormat.format(Messages.MsgErrorNoneOfSubSectionsMatched,
                        JString.valueOf(subSections.size()), string.Join(";\n", errors), lineNo + 1, lineNoEnd + 1));
            }
        }
    }
}

namespace name.abuchen.portfolio.datatransfer.pdf
{
    public abstract partial class AbstractPDFExtractor
    {
        /// <summary>
        /// The crypto currency of a document. Portfolio Performance first looks the coin up in its online
        /// services; the port has none, so it takes the branch Portfolio Performance takes when the lookup
        /// finds nothing: the security by ticker symbol or name, or a new one in the document's currency.
        /// </summary>
        protected internal Security getOrCreateCryptoCurrency(JavaShim.Map<string, string> values) =>
            getOrCreateSecurity(values, () => new Security(null, asCurrencyCode(values.get("currency"))));
    }
}
