// SPDX-License-Identifier: EPL-1.0
// Reads two notices of Consorsbank that Portfolio Performance reads not at all: shares put into the
// depot (WERTPAPIER EINGANG), as after a fund merger that was taxed, and the taxed exchange of a fund
// merger as a settlement (ORDERABRECHNUNG UMT.AUSGANG STEUERR.), which takes the shares out at their
// market value and charges the tax on it. Both become deliveries; the taxes of the exchange are
// money that left the account.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using PdfBelege.Import;

namespace PdfBelege.Extensions
{
    public static class ConsorsbankDeliveries
    {
        static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
        const string Number = @"(\d{1,3}(?:\.\d{3})*(?:,\d+)?)";

        static readonly Regex Date = new(@"^(\d{2}\.\d{2}\.\d{4})$");
        static readonly Regex Inbound = new(@"^WERTPAPIER EINGANG(?: (\d{2}\.\d{2}\.\d{4}))?$");
        static readonly Regex NameWkn = new(@"^(?<name>.+) (?<wkn>[A-Z0-9]{6})$");
        static readonly Regex Shares = new(@"^ST " + Number + @"(?: .*)?$");
        static readonly Regex Exchange = new(@"^UMT\.AUSGANG STEUERR\. AM (\d{2}\.\d{2}\.\d{4})");
        static readonly Regex NameWknIsin = new(@"^(?<name>.+) (?<wkn>[A-Z0-9]{6}) (?<isin>[A-Z]{2}[A-Z0-9]{9}[0-9])$");
        static readonly Regex Price = new(@"^Preis pro Anteil " + Number + " (?<cur>[A-Z]{3})");
        static readonly Regex MarketValue = new(@"^Kurswert " + Number + " (?<cur>[A-Z]{3})$");
        static readonly Regex Tax = new(@"^abzgl\. (?:Kapitalertrags?steuer|Solidaritätszuschlag|Kirchensteuer)\b.* " + Number + " [A-Z]{3}$");
        static readonly Regex Account = new(@"^(?<dir>zulasten|zugunsten) Konto-Nr\. \d+ " + Number + " (?<cur>[A-Z]{3})$");

        /// <summary>The delivery the text of Consorsbank tells, or none when it is no such notice.</summary>
        public static IReadOnlyList<Receipt> Read(string text)
        {
            if (!text.Contains("Consorsbank", StringComparison.Ordinal))
                return Array.Empty<Receipt>();
            var lines = text.Replace("\r", "").Split('\n').Select(l => l.Trim()).ToList();
            return ReadInbound(lines) is Receipt inbound ? new[] { inbound }
                : ReadExchange(lines) is Receipt exchange ? new[] { exchange }
                : Array.Empty<Receipt>();
        }

        // WERTPAPIER EINGANG: the date before the title or behind it, the name with the WKN below
        // "Bezeichnung WKN", the shares after ST.
        static Receipt ReadInbound(List<string> lines)
        {
            int title = lines.FindIndex(l => Inbound.IsMatch(l));
            if (title < 0)
                return null;
            string date = Inbound.Match(lines[title]).Groups[1].Value;
            if (date.Length == 0)
                date = lines.Take(title).Select(l => Date.Match(l)).LastOrDefault(m => m.Success)?.Groups[1].Value ?? "";
            int head = lines.FindIndex(title, l => l == "Bezeichnung WKN");
            if (date.Length == 0 || head < 0 || head + 1 >= lines.Count || NameWkn.Match(lines[head + 1]) is not { Success: true } security)
                return null;
            decimal shares = lines.Skip(head + 2).Select(l => Shares.Match(l)).FirstOrDefault(m => m.Success) is Match m ? Parse(m.Groups[1].Value) : 0m;
            if (shares <= 0m)
                return null;
            return new Receipt(ReceiptKind.DeliveryInbound, Day(date), 0m, "EUR", shares, security.Groups["wkn"].Value, null,
                security.Groups["name"].Value, 0m, 0m, 0m, null, null, null, Note(lines));
        }

        // ORDERABRECHNUNG UMT.AUSGANG STEUERR.: the shares out at their market value, the taxes on it charged
        // to the account (zulasten) or refunded (zugunsten).
        static Receipt ReadExchange(List<string> lines)
        {
            int title = lines.FindIndex(l => Exchange.IsMatch(l));
            if (title < 0)
                return null;
            string date = Exchange.Match(lines[title]).Groups[1].Value;
            int head = lines.FindIndex(title, l => l == "Bezeichnung WKN ISIN");
            if (head < 0 || head + 1 >= lines.Count || NameWknIsin.Match(lines[head + 1]) is not { Success: true } security)
                return null;
            decimal shares = lines.Skip(head + 2).Select(l => Shares.Match(l)).FirstOrDefault(m => m.Success) is Match s ? Parse(s.Groups[1].Value) : 0m;
            decimal value = lines.Select(l => MarketValue.Match(l)).FirstOrDefault(m => m.Success) is Match v ? Parse(v.Groups[1].Value) : 0m;
            decimal taxes = lines.Select(l => Tax.Match(l)).Where(m => m.Success).Sum(m => Parse(m.Groups[1].Value));
            Match account = lines.Select(l => Account.Match(l)).FirstOrDefault(m => m.Success);
            if (shares <= 0m || value <= 0m)
                return null;
            decimal amount = account == null ? -taxes
                : account.Groups["dir"].Value == "zulasten" ? -Parse(account.Groups[1].Value) : Parse(account.Groups[1].Value);
            return new Receipt(ReceiptKind.DeliveryOutbound, Day(date), amount, account?.Groups["cur"].Value ?? "EUR", shares,
                security.Groups["wkn"].Value, security.Groups["isin"].Value, security.Groups["name"].Value,
                0m, Math.Abs(amount), value, null, null, null, Note(lines));
        }

        // The line that tells why the shares moved, such as "FONDSFUSION I.V. 1:1 AUS WKN ETF123".
        static string Note(List<string> lines) =>
            lines.FirstOrDefault(l => l.Contains("FONDSFUSION", StringComparison.OrdinalIgnoreCase)) ?? "";

        static DateTime Day(string text) => DateTime.ParseExact(text, "dd.MM.yyyy", CultureInfo.InvariantCulture);

        static decimal Parse(string text) => decimal.Parse(text, NumberStyles.Number, German);
    }
}
