// SPDX-License-Identifier: EPL-1.0
// Reads the depot statement of Consorsbank (Wertpapiere per <date> Depot <number>): every position
// with quantity or nominal, name, WKN, price and market value, and the number and total the statement
// prints, so that a calculator can prove that no position is missing. Portfolio Performance reads no
// depot statement of this bank; this is the anchor of the holdings at a date.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PdfBelege.Extensions
{
    /// <summary>A position of a depot statement. Nominal positions (bonds) are quoted in percent of the nominal.</summary>
    public sealed record DepotPosition(
        decimal Quantity,
        bool Nominal,
        string Name,
        string Wkn,
        decimal Price,
        string PriceCurrency,
        decimal Value,
        IReadOnlyList<string> Lines);

    /// <summary>A depot statement: the depot, the date of the holdings, its positions, and the number and total it prints.</summary>
    public sealed record DepotStatement(
        string DepotNumber,
        DateTime Date,
        string Currency,
        IReadOnlyList<DepotPosition> Positions,
        int? PrintedCount,
        decimal? PrintedTotal);

    public static class ConsorsbankDepotStatement
    {
        static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        static readonly Regex Title = new(@"Wertpapiere per (?<date>\d{2}\.\d{2}\.\d{4}) Depot (?<depot>\d+)");
        static readonly Regex Position = new(@"^(?<unit>ST|NOM) (?<qty>[\d.]+(?:,\d+)?) (?<name>.+) (?<wkn>[A-Z0-9]{6}) (?<price>[\d.]+,\d+) (?<cur>[A-Z]{3}) (?<value>[\d.]+,\d{2})$");
        static readonly Regex Total = new(@"^ANZAHL POSTEN (?<count>\d+) .*?(?<cur>[A-Z]{3}) (?<total>[\d.]+,\d{2})$");

        /// <summary>The depot statement in the text, or null when the text is none: it needs the title and at least one position.</summary>
        public static DepotStatement Read(string text)
        {
            var lines = text.Replace("\r", "").Split('\n').Select(l => l.Trim()).ToList();
            string depot = null, currency = null;
            DateTime? date = null;
            int? count = null;
            decimal? total = null;
            var positions = new List<DepotPosition>();
            for (int i = 0; i < lines.Count; i++)
            {
                Match m;
                if (date == null && (m = Title.Match(lines[i])).Success)
                {
                    date = DateTime.ParseExact(m.Groups["date"].Value, "dd.MM.yyyy", CultureInfo.InvariantCulture);
                    depot = m.Groups["depot"].Value;
                }
                else if ((m = Position.Match(lines[i])).Success)
                {
                    // The two lines below a position name its currency, share, custody and country.
                    var more = lines.Skip(i + 1).Take(2).Where(l => !Position.IsMatch(l) && !Total.IsMatch(l)).ToList();
                    positions.Add(new DepotPosition(
                        Number(m.Groups["qty"].Value),
                        m.Groups["unit"].Value == "NOM",
                        m.Groups["name"].Value,
                        m.Groups["wkn"].Value,
                        Number(m.Groups["price"].Value),
                        m.Groups["cur"].Value,
                        Number(m.Groups["value"].Value),
                        more));
                }
                else if ((m = Total.Match(lines[i])).Success)
                {
                    count = int.Parse(m.Groups["count"].Value, CultureInfo.InvariantCulture);
                    total = Number(m.Groups["total"].Value);
                    currency = m.Groups["cur"].Value;
                }
            }
            if (date == null || positions.Count == 0)
                return null;
            return new DepotStatement(depot, date.Value, currency ?? positions[0].PriceCurrency, positions, count, total);
        }

        static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, German);
    }
}
