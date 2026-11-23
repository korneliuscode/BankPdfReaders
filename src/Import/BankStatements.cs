// SPDX-License-Identifier: EPL-1.0
// Reads the statement of a bank account of any bank from its lines: the old and the new balance, named
// with the words statements use for them, and every booking between them. Old balance plus the bookings
// must give the new balance; a statement that does not add up is reported with the difference, so that
// no statement with a booking missing is taken. Nothing here belongs to one bank: the balance check is
// what makes reading by general rules safe.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using PdfBelege.Checks;
using PdfBelege.Extensions;
using PdfBelege.PdfText;

namespace PdfBelege.Import
{
    /// <summary>
    /// A statement read from a document, with the check of its bookings against its old and new balance.
    /// <see cref="Title"/> names the account when the document holds the statements of several accounts,
    /// as a report of all accounts of a customer does; it is empty for a document of one account.
    /// </summary>
    public sealed record StatementResult(string Reader, AccountStatement Statement, Check Balance, string Title = "")
    {
        /// <summary>The statement was read and its bookings give the new balance.</summary>
        public bool Complete => Balance.Passed;

        /// <summary>New balance minus what old balance and bookings give: the sum of the bookings the reader missed.</summary>
        public decimal Missing => Balance.Expected - Balance.Actual;
    }

    public static class BankStatements
    {
        static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        /// <summary>
        /// The words with which statements name their old and their new balance. They are the same for most
        /// banks, so no bank needs a list of its own; a line taken for a balance by mistake makes the
        /// statement not add up, and it is not taken. The second pair counts every "Kontostand am" line,
        /// the first being the old and the last the new balance.
        /// </summary>
        static readonly (Regex Opening, Regex Closing)[] BalanceWords =
        {
            (Words(@"(alter|bisheriger|letzter) (saldo|kontostand)|saldo alt\b|saldo letzte abrechnung|anfangssaldo|anfangsbestand|saldovortrag|saldo vortrag|kontostand am \d{2}\.\d{2}\.\d{2,4}, auszug"),
             Words(@"neuer (saldo|kontostand)|saldo neu\b|endsaldo|schlusssaldo|endbestand|kontostand am \d{2}\.\d{2}\.\d{2,4} um")),
            (Words(@"^\s*kontostand am \d{2}\.\d{2}\.\d{2,4}"), Words(@"^\s*kontostand am \d{2}\.\d{2}\.\d{2,4}")),
        };

        /// <summary>A heading over a row of totals that starts with the old and ends with the new balance.</summary>
        static readonly Regex SummaryHeading = Words(@"anfangssaldo.*endsaldo");

        static Regex Words(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>An amount anywhere in a line, with its sign in front or behind, or H and S for credit and debit.</summary>
        static readonly Regex AnyAmount = new(@"(?<![\d.,])(?:(?<lead>[+-])\s?)?(?<amount>\d{1,3}(?:\.\d{3})+,\d{2}|\d+,\d{2})(?![\d,])(?:\s?(?<sign>[+-]|[HS]\b))?");

        /// <summary>
        /// Reads the statements of a PDF, one per account it holds: from the text of PDFBox 3 and, when that
        /// does not add up, from that of PDFBox 1.8. Empty when the document prints no old and new balance.
        /// </summary>
        public static IReadOnlyList<StatementResult> ReadAll(string pdfPath)
        {
            using var document = UglyToad.PdfPig.PdfDocument.Open(pdfPath);
            return ReadAll(version => PdfTextStripper.GetText(document, int.MaxValue, version), System.IO.Path.GetFileName(pdfPath));
        }

        /// <summary>
        /// Reads the statements of a document <see cref="DocumentSet.ReadOne"/> read, from the texts it kept, so the
        /// PDF is not opened again.
        /// </summary>
        public static IReadOnlyList<StatementResult> ReadAll(ReadDocument document) =>
            ReadAll(version => version == PdfBoxVersion.V3 ? document.Text : document.LegacyText, System.IO.Path.GetFileName(document.Path));

        static IReadOnlyList<StatementResult> ReadAll(Func<PdfBoxVersion, string> textOf, string name)
        {
            IReadOnlyList<StatementResult> first = null;
            foreach (var version in new[] { PdfBoxVersion.V3, PdfBoxVersion.V1_8 })
            {
                var results = ReadAllText(textOf(version), version, name);
                if (results.Count > 0 && results.All(r => r.Complete))
                    return results;
                if (first == null || first.Count == 0)
                    first = results;
            }
            return first;
        }

        /// <summary>The statement of a PDF of one account, or the first of several; null when it prints no balance.</summary>
        public static StatementResult Read(string pdfPath) => ReadAll(pdfPath).FirstOrDefault();

        /// <summary>The statement of a text of one account, or the first of several; null when it prints no balance.</summary>
        public static StatementResult ReadText(string text, PdfBoxVersion version = PdfBoxVersion.V3, string name = "statement.pdf") =>
            ReadAllText(text, version, name).FirstOrDefault();

        /// <summary>Reads the statements of text that is already extracted, such as a test text of PP, one per account.</summary>
        public static IReadOnlyList<StatementResult> ReadAllText(string text, PdfBoxVersion version = PdfBoxVersion.V3, string name = "statement.pdf")
        {
            var consors = ConsorsbankStatement.Read(text);
            if (consors != null)
                return new[] { new StatementResult("Consorsbank", consors, Calculator.StatementBalance(consors)) };

            var lines = Lines(text);
            var balances = Balances(lines);
            if (balances == null)
                return Array.Empty<StatementResult>();
            var document = PdfImport.ReadText(name, text, version);
            var receipts = Receipts.From(document);
            string label = document.Reader?.Label ?? "";
            string currency = receipts.Select(r => r.Currency).FirstOrDefault(c => c != null) ?? "EUR";
            var context = ContextDate(lines);

            // A report of several accounts prints an old and a new balance for each; when every one of them
            // adds up, each account is a statement of its own. An account without bookings is left out.
            var sections = Sections(lines);
            if (sections.Count >= 2)
            {
                var read = sections
                    .Select(b => (Section: b, Statement: FromLines(lines, b, currency, context)))
                    .ToList();
                bool allAddUp = read.All(r => r.Statement == null
                    ? r.Section.Opening == r.Section.Closing
                    : Calculator.StatementBalance(r.Statement).Passed);
                if (allAddUp && read.Any(r => r.Statement != null))
                    return read.Where(r => r.Statement != null)
                        .Select(r => new StatementResult(label, r.Statement, Calculator.StatementBalance(r.Statement), Title(lines, r.Section)))
                        .ToList();
            }

            var candidates = new List<AccountStatement>();
            var fromLines = FromLines(lines, balances, currency, context);
            if (fromLines != null)
            {
                if (Calculator.StatementBalance(fromLines).Passed)
                    return new[] { new StatementResult(label, fromLines, Calculator.StatementBalance(fromLines)) };
                candidates.Add(fromLines);
            }

            // PP's readers leave out what a portfolio does not need, such as card payments or the income of
            // securities, but they may read a layout the general rules do not.
            if (receipts.Count > 0)
            {
                var bookings = receipts
                    .Select(r => new StatementBooking(r.Date, r.Date, r.Amount, r.Note ?? "", KindOf(r.Kind),
                        (r.Note ?? "").Split('\n'), r.Wkn, null))
                    .ToList();
                candidates.Add(Statement(bookings, currency, balances));
            }
            if (candidates.Count == 0)
                return Array.Empty<StatementResult>();
            var closest = candidates.OrderBy(s => Math.Abs(Calculator.StatementBalance(s).Difference)).First();
            return new[] { new StatementResult(label, closest, Calculator.StatementBalance(closest)) };
        }

        /// <summary>
        /// The statement the lines between two balances give, read in two ways: each booking with its own
        /// amount, or each booking with the balance after it, the amount being the difference. The first that
        /// adds up wins; when neither does, the one that comes closer. Null when no line is a booking.
        /// </summary>
        static AccountStatement FromLines(string[] lines, Balance balances, string currency, DateTime context)
        {
            var candidates = new[] { BookingLines(lines, balances, context), RunningBalanceLines(lines, balances, context) }
                .Where(b => b.Count > 0)
                .Select(b => Statement(b, currency, balances))
                .ToList();
            return candidates.FirstOrDefault(s => Calculator.StatementBalance(s).Passed)
                ?? candidates.OrderBy(s => Math.Abs(Calculator.StatementBalance(s).Difference)).FirstOrDefault();
        }

        /// <summary>
        /// The accounts of a report of several: each old balance with the last new balance before the next old
        /// balance. Empty when the text holds fewer than two.
        /// </summary>
        static List<Balance> Sections(string[] lines)
        {
            var (openingWords, closingWords) = BalanceWords[0];
            var openings = Enumerable.Range(0, lines.Length)
                .Select(i => AmountAt(lines, i, openingWords)).Where(a => a != null).Select(a => a.Value).ToList();
            var sections = new List<Balance>();
            for (int k = 0; k < openings.Count; k++)
            {
                int limit = k + 1 < openings.Count ? openings[k + 1].Above : lines.Length;
                var closing = Enumerable.Range(openings[k].Below, Math.Max(0, limit - openings[k].Below)).Reverse()
                    .Select(i => AmountAt(lines, i, closingWords)).FirstOrDefault(a => a != null);
                if (closing == null)
                    return new List<Balance>();
                sections.Add(new Balance(openings[k].Value, closing.Value.Value, openings[k].Below, closing.Value.Above));
            }
            return sections.Count >= 2 ? sections : new List<Balance>();
        }

        /// <summary>The headings of the columns of a list of bookings; the name of the account stands above them.</summary>
        static readonly Regex ColumnHeading = Words(@"^\s*(buchungstag|buchung|valuta|datum|umsatztag|wert)\b");

        /// <summary>The name of the account of a section: the first line above its old balance that is no column heading.</summary>
        static string Title(string[] lines, Balance section)
        {
            for (int i = section.First - 2; i >= 0 && i >= section.First - 6; i--)
            {
                string l = lines[i].Trim();
                if (l.Length == 0 || ColumnHeading.IsMatch(l))
                    continue;
                return l.Length > 40 ? l[..40].TrimEnd() : l;
            }
            return string.Empty;
        }

        static AccountStatement Statement(List<StatementBooking> bookings, string currency, Balance balances) =>
            new(null, null, currency, bookings.Max(b => b.BookingDate), null, balances.Opening, balances.Closing, bookings);

        /// <summary>The old and new balance and the lines of the text that lie between them.</summary>
        sealed record Balance(decimal Opening, decimal Closing, int First, int Last);

        /// <summary>The old and new balance the text prints and the lines between them, or null.</summary>
        static Balance Balances(string[] lines)
        {
            // A row of totals under a heading such as "Anfangssaldo Zahlungseingang Zahlungsausgang Endsaldo";
            // the bookings follow below it.
            int heading = Array.FindIndex(lines, l => SummaryHeading.IsMatch(l));
            if (heading >= 0 && heading + 1 < lines.Length)
            {
                var amounts = AnyAmount.Matches(lines[heading + 1]);
                if (amounts.Count >= 2)
                    return new Balance(Parse(amounts[0]), Parse(amounts[^1]), heading + 2, lines.Length);
            }
            foreach (var (openingWords, closingWords) in BalanceWords)
            {
                var opening = Enumerable.Range(0, lines.Length)
                    .Select(i => AmountAt(lines, i, openingWords)).FirstOrDefault(a => a != null);
                if (opening == null)
                    continue;
                var closing = Enumerable.Range(0, lines.Length).Reverse()
                    .Select(i => AmountAt(lines, i, closingWords)).FirstOrDefault(a => a != null);
                if (closing == null || closing.Value.Above < opening.Value.Below)
                    continue;
                return new Balance(opening.Value.Value, closing.Value.Value, opening.Value.Below, closing.Value.Above);
            }

            return null;
        }

        /// <summary>
        /// The amount of a balance line: the last amount after its words, or an amount alone on the line above,
        /// or the last amount of the line below, as some texts set the right-hand column apart. Below and Above
        /// bound the bookings around it, so that an amount that belongs to the balance is not taken for a
        /// booking. Null when the line does not name a balance or no amount goes with it.
        /// </summary>
        static (decimal Value, int Below, int Above)? AmountAt(string[] lines, int index, Regex words)
        {
            var w = words.Match(lines[index]);
            if (!w.Success)
                return null;
            var onLine = AnyAmount.Matches(lines[index][(w.Index + w.Length)..]).LastOrDefault();
            if (onLine != null)
                return (Parse(onLine), index + 1, index);
            if (index > 0 && LoneAmount.Match(lines[index - 1]) is { Success: true } above)
                return (Parse(above), index + 1, index - 1);
            if (index + 1 < lines.Length && AnyAmount.Matches(lines[index + 1]).LastOrDefault() is { } below
                && !DatedLine.IsMatch(lines[index + 1]))
                return (Parse(below), index + 2, index);
            return null;
        }

        static string[] Lines(string text) => text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).ToArray();

        /// <summary>A day in figures: with or without year, and without the closing dot when no year follows.</summary>
        const string Date = @"(?<day>\d ?\d)\.(?<month>\d{2})(?:\.(?<year>\d{4}|\d{2}(?!\d))?|(?=\s))";
        /// <summary>Space after a date; some texts glue the first word to the date.</summary>
        const string Gap = @"(\s+|(?=\p{L}))";
        const string BookingAmount = @"(?:(?<lead>[+-])\s?)?(?<amount>-?[\d.]+,\d{2})\s?(?<sign>[+-])?";

        /// <summary>A booking on one line: date, maybe a second date, text and the amount at its end.</summary>
        static readonly Regex BookingLine = new(@"^\s*" + Date + @"(\s+\d{2}\.\d{2}\.(\d{4}|\d{2})?)?" + Gap + @"(?<text>\S.*?)\s+" + BookingAmount + @"\s*$");
        /// <summary>An amount alone on a line; the date and text of its booking follow on the next line.</summary>
        static readonly Regex LoneAmount = new(@"^\s*" + BookingAmount + @"\s*$");
        /// <summary>A line that starts with a date and holds no amount: the text of a booking whose amount stands above.</summary>
        static readonly Regex DateText = new(@"^\s*" + Date + Gap + @"(?<text>\S.*)$");
        /// <summary>A line that starts with a date.</summary>
        static readonly Regex DatedLine = new(@"^\s*" + Date);
        /// <summary>Lines that are page furniture, never the text of a booking.</summary>
        static readonly Regex PageLine = new(@"Seite \d+ von \d+|^\s*(Datum|Bu\.Tag|Buchung)\b.*(Betrag|EUR)|^\s*Valuta\s*$|IBAN: |BIC: |Vorsitzende|Handelsregister|USt-I", RegexOptions.IgnoreCase);

        /// <summary>
        /// Every booking printed between the old and the new balance, each with its own amount: a line with a
        /// date and an amount, or an amount alone followed by a line with a date, and the lines of text below it.
        /// </summary>
        static List<StatementBooking> BookingLines(string[] lines, Balance balances, DateTime context)
        {
            var bookings = new List<StatementBooking>();
            int end = Math.Min(balances.Last, lines.Length);
            for (int i = balances.First; i < end; i++)
            {
                decimal amount;
                DateTime? date;
                string type;
                int next;
                var one = BookingLine.Match(lines[i]);
                if (one.Success && (date = DateOf(one, context)) != null)
                {
                    amount = Parse(one);
                    type = one.Groups["text"].Value.Trim();
                    next = i + 1;
                }
                else if (LoneAmount.Match(lines[i]) is { Success: true } lone && i + 1 < end
                    && DateText.Match(lines[i + 1]) is { Success: true } below && (date = DateOf(below, context)) != null)
                {
                    amount = Parse(lone);
                    type = below.Groups["text"].Value.Trim();
                    next = i + 2;
                }
                else
                    continue;

                var more = new List<string>();
                for (; next < end; next++)
                {
                    string l = lines[next];
                    if (l.Trim().Length == 0 || BookingLine.IsMatch(l) || LoneAmount.IsMatch(l))
                        break;
                    if (PageLine.IsMatch(l))
                        continue;
                    // The second date of a booking (its value date) starts its second line.
                    var dated = DateText.Match(l);
                    more.Add((dated.Success ? dated.Groups["text"].Value : l).Trim());
                }
                bookings.Add(new StatementBooking(date.Value, date.Value, amount, type, StatementBookingKind.Other, more, null, null));
                i = next - 1;
            }
            return bookings;
        }

        /// <summary>
        /// Every booking of a statement that prints the balance after each booking: a line whose last amount
        /// is the new balance and whose amount before it is the booking, which the balance before and after
        /// confirm. Its date stands on the line or the one above, in figures or with the name of the month.
        /// </summary>
        static List<StatementBooking> RunningBalanceLines(string[] lines, Balance balances, DateTime context)
        {
            var bookings = new List<StatementBooking>();
            decimal balance = balances.Opening;
            int end = Math.Min(balances.Last, lines.Length);
            for (int i = balances.First; i < end; i++)
            {
                var amounts = AnyAmount.Matches(lines[i]);
                if (amounts.Count < 2)
                    continue;
                decimal after = Parse(amounts[^1]);
                decimal amount = Math.Abs(Parse(amounts[^2]));
                if (Math.Abs(after - balance) != amount || amount == 0m)
                    continue;
                var date = AnyDate(lines[i], context) ?? (i > balances.First ? AnyDate(lines[i - 1] + " " + lines[i], context) : null);
                if (date == null)
                    continue;
                string type = lines[i][..amounts[^2].Index].Trim();
                bookings.Add(new StatementBooking(date.Value, date.Value, after - balance, type, StatementBookingKind.Other, Array.Empty<string>(), null, null));
                balance = after;
            }
            return bookings;
        }

        static readonly string[] MonthNames = { "jan", "feb", "m(ä|ae|a)r", "apr", "mai|may", "jun", "jul", "aug", "sep", "o[ck]t", "nov", "de[cz]" };
        static readonly Regex NamedDate = Words(@"\b(?<day>\d{1,2})\.? (?<month>" + string.Join("|", MonthNames.Select(m => "(" + m + ")")) + @")[a-zä]*\.?(\s+(?<year>\d{4}))?");
        static readonly Regex FigureDate = new(@"(?<!\d)" + Date);

        /// <summary>The first date in a line, in figures or with the name of the month.</summary>
        static DateTime? AnyDate(string line, DateTime context)
        {
            var figure = FigureDate.Match(line);
            if (figure.Success && DateOf(figure, context) is { } d)
                return d;
            var named = NamedDate.Match(line);
            if (!named.Success)
                return null;
            string monthName = named.Groups["month"].Value.ToLowerInvariant();
            int month = Array.FindIndex(MonthNames, m => Regex.IsMatch(monthName, "^(" + m + ")")) + 1;
            int day = int.Parse(named.Groups["day"].Value, CultureInfo.InvariantCulture);
            if (day < 1 || day > DateTime.DaysInMonth(context.Year, month))
                return null;
            int year = named.Groups["year"].Success ? int.Parse(named.Groups["year"].Value, CultureInfo.InvariantCulture) : context.Year;
            if (!named.Groups["year"].Success && new DateTime(year, month, 1) > context.AddMonths(1))
                year--;
            return new DateTime(year, month, day);
        }

        /// <summary>The latest full date of the text that is not in the future: the date a day without year belongs near.</summary>
        static DateTime ContextDate(string[] lines)
        {
            var dates = lines.SelectMany(l => FigureDate.Matches(l))
                .Where(m => m.Groups["year"].Value.Length == 4)
                .Select(m => DateOf(m, DateTime.Today))
                .Where(d => d != null && d <= DateTime.Today.AddDays(1))
                .Select(d => d.Value)
                .ToList();
            return dates.Count > 0 ? dates.Max() : DateTime.Today;
        }

        /// <summary>A date from its day, month and maybe year; without year it lies in the year before the context when it would lie after it.</summary>
        static DateTime? DateOf(Match m, DateTime context)
        {
            string day = m.Groups["day"].Value.Replace(" ", "");
            string year = m.Groups["year"].Value;
            if (year.Length == 0)
            {
                if (!DateTime.TryParseExact($"{day}.{m.Groups["month"].Value}.{context.Year}", "d.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var noYear))
                    return null;
                return noYear > context.AddDays(31) ? noYear.AddYears(-1) : noYear;
            }
            string format = year.Length == 2 ? "d.MM.yy" : "d.MM.yyyy";
            return DateTime.TryParseExact($"{day}.{m.Groups["month"].Value}.{year}", format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d : null;
        }

        static decimal Parse(Match m)
        {
            decimal value = decimal.Parse(m.Groups["amount"].Value, NumberStyles.Number | NumberStyles.AllowLeadingSign, German);
            string sign = m.Groups["sign"].Value;
            bool negative = sign is "-" or "S" || m.Groups["lead"].Value == "-";
            return negative ? -Math.Abs(value) : value;
        }

        static StatementBookingKind KindOf(ReceiptKind kind) => kind switch
        {
            ReceiptKind.Deposit or ReceiptKind.Removal => StatementBookingKind.Payment,
            ReceiptKind.Dividend or ReceiptKind.Interest => StatementBookingKind.Income,
            ReceiptKind.Tax or ReceiptKind.TaxRefund => StatementBookingKind.Tax,
            _ => StatementBookingKind.Other,
        };
    }
}
