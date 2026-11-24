// SPDX-License-Identifier: EPL-1.0
// Reads a statement of a Consorsbank or DAB settlement or overnight account completely: every booking,
// including those of securities that Portfolio Performance leaves to the settlements, and the old and
// new booking balance, so that a calculator can prove that no booking is missing.
// It reads the text of PDFBox 1.8, in which the kind of booking stands in front of date and amount.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PdfBelege.Extensions
{
    /// <summary>What a booking of a statement is, as far as its kind and its lines tell.</summary>
    public enum StatementBookingKind
    {
        /// <summary>A transfer, credit, standing order or direct debit.</summary>
        Payment,
        /// <summary>A purchase or sale of securities (EFFEKTEN); its settlement is a document of its own.</summary>
        Securities,
        /// <summary>Interest, dividend or distribution of a security (ZINS/DIVID.); its credit note is a document of its own.</summary>
        Income,
        /// <summary>A tax booked on its own, e.g. the Vorabpauschale or a tax adjustment.</summary>
        Tax,
        /// <summary>The closing of the account: interest and fees of the period.</summary>
        Closing,
        /// <summary>Any other kind of booking.</summary>
        Other,
    }

    /// <summary>One booking of a statement. The amount carries its sign: positive is a credit.</summary>
    public sealed record StatementBooking(
        DateTime BookingDate,
        DateTime ValueDate,
        decimal Amount,
        string Type,
        StatementBookingKind Kind,
        IReadOnlyList<string> Lines,
        string Wkn,
        string Trade);

    /// <summary>A statement: its account, date, old and new booking balance and all bookings.</summary>
    public sealed record AccountStatement(
        string AccountNumber,
        string AccountType,
        string Currency,
        DateTime Date,
        int? Number,
        decimal OpeningBalance,
        decimal ClosingBalance,
        IReadOnlyList<StatementBooking> Bookings);

    public static class ConsorsbankStatement
    {
        static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        static readonly Regex AccountType = new(@"^Kontotyp (?<type>\S.*)$");
        static readonly Regex AccountNumber = new(@"^Kontonummer (?<nr>[\d ]+)$");
        static readonly Regex StatementLine = new(@"^Kontoauszug (?<nr>\d+) Konto-Nr\. (?<account>[\d ]+?) Blatt");
        static readonly Regex DateLine = new(@"^Datum (?<date>\d{2}\.\d{2}\.\d{2}) .*Kontow.hrung (?<currency>[A-Z]{3})$");
        static readonly Regex OldBalance = new(@"^(Buchungs)?[Ss]aldo alt$");
        static readonly Regex NewBalance = new(@"^(Buchungs)?[Ss]aldo neu$");
        static readonly Regex Amount = new(@"^(?<amount>[\d.]+,\d{2})(?<sign>[+-])$");
        static readonly Regex Booking = new(@"^(?<type>\S.*?) (?<date>\d{2}\.\d{2}\.) (?<pn>\d+) (?<value>\d{2}\.\d{2}\.) (?<amount>[\d.]+,\d{2})(?<sign>[+-])$");
        static readonly Regex Wkn = new(@"WKN: (?<wkn>[A-Z0-9]{6})\b");
        static readonly Regex Trade = new(@"^\s*(?<trade>Kauf|Verkauf)\b");

        /// <summary>Lines that end the lines of a booking: balances, headings, notes and page footers.</summary>
        static readonly Regex EndOfBooking = new(@"^\s*\*\*\*|^Text/Verwendungszweck|^Hinweis f|^Kontoauszug \d+ Konto-Nr|^Soll Haben$|^Consorsbank ist|^Standort |^Fon \+|^Sitz der|^Pr.sident du|^Einwendungen|^Allgemeinen Gesch|^BNP Paribas");

        /// <summary>
        /// The statement in the text of PDFBox 1.8, or null when the text is no statement of an account
        /// of this bank: it needs the account type, the date with the currency and the old and new balance.
        /// </summary>
        public static AccountStatement Read(string text)
        {
            var lines = text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).ToList();
            string type = null, account = null, currency = null;
            DateTime? date = null;
            int? number = null;
            decimal? opening = null, closing = null;
            for (int i = 0; i < lines.Count; i++)
            {
                string l = lines[i].Trim();
                Match m;
                if (type == null && (m = AccountType.Match(l)).Success) type = m.Groups["type"].Value;
                else if (account == null && (m = AccountNumber.Match(l)).Success) account = m.Groups["nr"].Value.Replace(" ", "");
                else if ((m = StatementLine.Match(l)).Success)
                {
                    number ??= int.Parse(m.Groups["nr"].Value, CultureInfo.InvariantCulture);
                    account ??= m.Groups["account"].Value.Replace(" ", "");
                }
                else if (date == null && (m = DateLine.Match(l)).Success)
                {
                    date = DateTime.ParseExact(m.Groups["date"].Value, "dd.MM.yy", CultureInfo.InvariantCulture);
                    currency = m.Groups["currency"].Value;
                }
                else if (opening == null && OldBalance.IsMatch(l) && i + 1 < lines.Count) opening = ParseAmount(lines[i + 1].Trim());
                else if (closing == null && NewBalance.IsMatch(l) && i + 1 < lines.Count) closing = ParseAmount(lines[i + 1].Trim());
            }
            if (type == null || date == null || opening == null || closing == null)
                return null;

            var bookings = new List<StatementBooking>();
            for (int i = 0; i < lines.Count; i++)
            {
                var m = Booking.Match(lines[i].Trim());
                if (!m.Success || EndOfBooking.IsMatch(lines[i]))
                    continue;
                var more = new List<string>();
                for (int j = i + 1; j < lines.Count; j++)
                {
                    string next = lines[j];
                    if (next.Trim().Length == 0 || Booking.IsMatch(next.Trim()) || EndOfBooking.IsMatch(next))
                        break;
                    more.Add(next.Trim());
                }
                string bookingType = m.Groups["type"].Value;
                string all = string.Join("\n", more);
                var wkn = Wkn.Match(all);
                var trade = more.Select(x => Trade.Match(x)).FirstOrDefault(x => x.Success);
                decimal amount = decimal.Parse(m.Groups["amount"].Value, NumberStyles.Number, German) * (m.Groups["sign"].Value == "-" ? -1 : 1);
                bookings.Add(new StatementBooking(
                    DayOf(m.Groups["date"].Value, date.Value),
                    DayOf(m.Groups["value"].Value, date.Value),
                    amount,
                    bookingType,
                    KindOf(bookingType),
                    more,
                    wkn.Success ? wkn.Groups["wkn"].Value : null,
                    trade?.Groups["trade"].Value));
            }
            return new AccountStatement(account, type, currency, date.Value, number, opening.Value, closing.Value, bookings);
        }

        /// <summary>The kind of a booking from the words it starts with.</summary>
        public static StatementBookingKind KindOf(string type)
        {
            string t = type.ToUpperInvariant();
            if (t.StartsWith("EFFEKTEN", StringComparison.Ordinal)) return StatementBookingKind.Securities;
            if (t.StartsWith("ZINS/DIVID", StringComparison.Ordinal) || t.StartsWith("ERTRAG", StringComparison.Ordinal)) return StatementBookingKind.Income;
            if (t.StartsWith("STEUER", StringComparison.Ordinal)) return StatementBookingKind.Tax;
            if (t.StartsWith("ABSCHLUSS", StringComparison.Ordinal)) return StatementBookingKind.Closing;
            if (Regex.IsMatch(t, @"^(D-)?GUTSCHRIFT|^EURO-UEBERW|^UEBERWEISUNG|^DAUERAUFTRAG|^LASTSCHRIFT|^SEPA|^ECHTZEIT|^RUECK|^KARTE")) return StatementBookingKind.Payment;
            return StatementBookingKind.Other;
        }

        /// <summary>A day without year: the year of the statement, or the one before when the day lies after the statement.</summary>
        static DateTime DayOf(string dayMonth, DateTime statementDate)
        {
            var d = DateTime.ParseExact(dayMonth + statementDate.Year.ToString(CultureInfo.InvariantCulture), "dd.MM.yyyy", CultureInfo.InvariantCulture);
            return d > statementDate.AddDays(7) ? d.AddYears(-1) : d;
        }

        static decimal? ParseAmount(string line)
        {
            var m = Amount.Match(line);
            if (!m.Success) return null;
            return decimal.Parse(m.Groups["amount"].Value, NumberStyles.Number, German) * (m.Groups["sign"].Value == "-" ? -1 : 1);
        }
    }
}
