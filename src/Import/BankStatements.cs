// Reads the statement of a bank account of any bank whose reader handles statements: the bookings come
// from Portfolio Performance's reader, the old and new balance from the lines every statement prints.
// Old balance plus the bookings must give the new balance; a statement that does not add up is reported
// with the difference, because the reader then left out a booking it does not know.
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
    /// </summary>
    public sealed record StatementResult(string Reader, AccountStatement Statement, Check Balance)
    {
        /// <summary>The statement was read and its bookings give the new balance.</summary>
        public bool Complete => Balance.Passed;

        /// <summary>New balance minus what old balance and bookings give: the sum of the bookings the reader missed.</summary>
        public decimal Missing => Balance.Expected - Balance.Actual;
    }

    public static class BankStatements
    {
        static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        const string Amount = @"(?<amount>-?[\d.]+,\d{2})\s*(?<sign>[+-]|[HS](?= ))?";

        /// <summary>
        /// The lines with the old and the new balance, as the banks print them. A statement uses the first
        /// pair of which it holds both lines; the old balance is its first match, the new balance its last.
        /// </summary>
        static readonly (Regex Opening, Regex Closing)[] BalanceLines =
        {
            // DKB up to 2023: ALTER KONTOSTAND 1.234,56 H EUR
            (new(@"ALTER KONTOSTAND " + Amount), new(@"NEUER KONTOSTAND " + Amount)),
            // DKB from 2023: Kontostand am 04.02.2025, Auszug Nr. 2   585,61 / Kontostand am 04.03.2025 um 18:04 Uhr   81,61
            // Some texts put the amount alone on the line above.
            (new(@"^\s*Kontostand am \d{2}\.\d{2}\.\d{4}, Auszug Nr\.\s+\d+(\s+" + Amount + @")?\s*$"),
             new(@"^\s*Kontostand am \d{2}\.\d{2}\.\d{4} um \d{2}:\d{2} Uhr(\s+" + Amount + @")?\s*$")),
            // DKB credit card: 22.01.21 Saldo letzte Abrechnung 192,40+ / Neuer Saldo 418,97+
            (new(@"Saldo letzte Abrechnung " + Amount), new(@"^\s*Neuer Saldo " + Amount)),
            // ING: Alter Saldo 0,00 Euro / Neuer Saldo 40,01 Euro
            (new(@"Alter Saldo " + Amount), new(@"Neuer Saldo " + Amount)),
        };

        /// <summary>
        /// Reads a statement from a PDF: from the text of PDFBox 3 and, when no reader takes it, from that of
        /// PDFBox 1.8. Null when the document prints no old and new balance this package knows.
        /// </summary>
        public static StatementResult Read(string pdfPath)
        {
            StatementResult first = null;
            foreach (var version in new[] { PdfBoxVersion.V3, PdfBoxVersion.V1_8 })
            {
                var result = ReadText(PdfTextStripper.GetText(pdfPath, int.MaxValue, version), version, System.IO.Path.GetFileName(pdfPath));
                if (result?.Complete == true)
                    return result;
                first ??= result;
            }
            return first;
        }

        /// <summary>Reads a statement from text that is already extracted, such as a test text of PP.</summary>
        public static StatementResult ReadText(string text, PdfBoxVersion version = PdfBoxVersion.V3, string name = "statement.pdf")
        {
            var consors = ConsorsbankStatement.Read(text);
            if (consors != null)
                return new StatementResult("Consorsbank", consors, Calculator.StatementBalance(consors));

            var balances = Balances(text);
            if (balances == null)
                return null;
            var document = PdfImport.ReadText(name, text, version);
            var receipts = Receipts.From(document);
            // A settlement may print a balance too; a statement moves no shares.
            if (receipts.Any(r => r.Kind is ReceiptKind.Buy or ReceiptKind.Sell or ReceiptKind.DeliveryInbound or ReceiptKind.DeliveryOutbound))
                return null;
            string label = document.Reader?.Label ?? "";
            string currency = receipts.Select(r => r.Currency).FirstOrDefault(c => c != null) ?? "EUR";

            // PP's readers leave out what a portfolio does not need, such as card payments or the income of
            // securities. The lines of the statement hold every booking; when they add up, they are complete.
            var lines = BookingLines(text, balances);
            if (lines.Count > 0)
            {
                var full = Statement(lines, currency, balances);
                var check = Calculator.StatementBalance(full);
                if (check.Passed || receipts.Count == 0)
                    return new StatementResult(label, full, check);
            }
            if (receipts.Count == 0)
                return null;

            var bookings = receipts
                .Select(r => new StatementBooking(r.Date, r.Date, r.Amount, r.Note ?? "", KindOf(r.Kind),
                    (r.Note ?? "").Split('\n'), r.Wkn, null))
                .ToList();
            var statement = Statement(bookings, currency, balances);
            return new StatementResult(label, statement, Calculator.StatementBalance(statement));
        }

        static AccountStatement Statement(List<StatementBooking> bookings, string currency, Balance balances) =>
            new(null, null, currency, bookings.Max(b => b.BookingDate), null, balances?.Opening ?? 0m, balances?.Closing ?? 0m, bookings);

        /// <summary>The old and new balance and the lines of the text that lie between them.</summary>
        sealed record Balance(decimal Opening, decimal Closing, int First, int Last);

        /// <summary>The old and new balance the text prints and the lines between them, or null.</summary>
        static Balance Balances(string text)
        {
            var lines = Lines(text);
            foreach (var (openingLine, closingLine) in BalanceLines)
            {
                int first = Array.FindIndex(lines, l => openingLine.IsMatch(l));
                int last = Array.FindLastIndex(lines, l => closingLine.IsMatch(l));
                if (first < 0 || last <= first)
                    continue;
                var opening = AmountAt(lines, first, openingLine);
                var closing = AmountAt(lines, last, closingLine);
                if (opening == null || closing == null)
                    continue;
                // An amount printed on the line above its balance belongs to the balance, not to a booking.
                return new Balance(opening.Value.Value, closing.Value.Value, opening.Value.Below, closing.Value.Above);
            }
            return null;
        }

        /// <summary>
        /// The amount of a balance line: on the line itself, or alone on the line above, as some texts put the
        /// right-hand column of a statement above its line. Below and Above bound the bookings around it.
        /// </summary>
        static (decimal Value, int Below, int Above)? AmountAt(string[] lines, int index, Regex pattern)
        {
            var m = pattern.Match(lines[index]);
            if (m.Groups["amount"].Success)
                return (Parse(m), index + 1, index);
            if (index > 0 && LoneAmount.Match(lines[index - 1]) is { Success: true } lone)
                return (Parse(lone), index + 1, index - 1);
            return null;
        }

        static string[] Lines(string text) => text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).ToArray();

        const string Date = @"(?<day>\d ?\d)\.(?<month>\d{2})\.(?<year>\d{4}|\d{2})";
        /// <summary>Space after a date; some texts glue the first word to the date.</summary>
        const string Gap = @"(\s+|(?=\p{L}))";
        const string BookingAmount = @"(?<amount>-?[\d.]+,\d{2})\s?(?<sign>[+-])?";

        /// <summary>A booking on one line: date, maybe a second date, text and the amount at its end.</summary>
        static readonly Regex BookingLine = new(@"^\s*" + Date + @"(\s+\d{2}\.\d{2}\.(\d{4}|\d{2}))?" + Gap + @"(?<text>\S.*?)\s+" + BookingAmount + @"\s*$");
        /// <summary>An amount alone on a line; the date and text of its booking follow on the next line.</summary>
        static readonly Regex LoneAmount = new(@"^\s*" + BookingAmount + @"\s*$");
        /// <summary>A line that starts with a date and holds no amount: the text of a booking whose amount stands above.</summary>
        static readonly Regex DateText = new(@"^\s*" + Date + Gap + @"(?<text>\S.*)$");
        /// <summary>Lines that are page furniture, never the text of a booking.</summary>
        static readonly Regex PageLine = new(@"Seite \d+ von \d+|^\s*(Datum|Bu\.Tag|Buchung)\b.*(Betrag|EUR)|^\s*Valuta\s*$|IBAN: |BIC: |Vorsitzende|Handelsregister|USt-I", RegexOptions.IgnoreCase);

        /// <summary>
        /// Every booking printed between the old and the new balance, read from the lines alone: a line with a
        /// date and an amount, or an amount alone followed by a line with a date, and the lines of text below it.
        /// </summary>
        static List<StatementBooking> BookingLines(string text, Balance balances)
        {
            var bookings = new List<StatementBooking>();
            if (balances == null)
                return bookings;
            var lines = Lines(text);
            int end = Math.Min(balances.Last, lines.Length);
            for (int i = balances.First; i < end; i++)
            {
                decimal amount;
                DateTime? date;
                string type;
                int next;
                var one = BookingLine.Match(lines[i]);
                if (one.Success && (date = DateOf(one)) != null)
                {
                    amount = Parse(one);
                    type = one.Groups["text"].Value.Trim();
                    next = i + 1;
                }
                else if (LoneAmount.Match(lines[i]) is { Success: true } lone && i + 1 < end
                    && DateText.Match(lines[i + 1]) is { Success: true } below && (date = DateOf(below)) != null)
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

        static DateTime? DateOf(Match m)
        {
            string day = m.Groups["day"].Value.Replace(" ", "");
            string year = m.Groups["year"].Value;
            string format = year.Length == 2 ? "d.MM.yy" : "d.MM.yyyy";
            return DateTime.TryParseExact($"{day}.{m.Groups["month"].Value}.{year}", format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d : null;
        }

        static decimal Parse(Match m)
        {
            decimal value = decimal.Parse(m.Groups["amount"].Value, NumberStyles.Number | NumberStyles.AllowLeadingSign, German);
            string sign = m.Groups["sign"].Value;
            return sign is "-" or "S" ? -value : value;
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
