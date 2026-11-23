// SPDX-License-Identifier: EPL-1.0
// Checks the numbers the readers delivered against each other. It reads no document itself: a check
// passes when the amounts a document prints add up the way the document says they do.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using PdfBelege.Extensions;
using PdfBelege.Import;

namespace PdfBelege.Checks
{
    /// <summary>The outcome of one check: what the document says, what the numbers give, and their difference.</summary>
    public sealed record Check(string Name, bool Passed, decimal Expected, decimal Actual)
    {
        public decimal Difference => Actual - Expected;
    }

    public static class Calculator
    {
        /// <summary>Tolerance of one cent for amounts a bank rounds per booking.</summary>
        public const decimal Cent = 0.01m;

        static readonly Regex GermanNumber = new(@"(?<![\d,.])\d{1,3}(?:\.\d{3})+(?:,\d+)?(?![\d,])|(?<![\d,.])\d+(?:,\d+)?(?![\d,])");

        /// <summary>Every number the text prints in German notation (1.234,56; 4,09855; 10).</summary>
        public static HashSet<decimal> NumbersIn(string text)
        {
            var set = new HashSet<decimal>();
            foreach (Match m in GermanNumber.Matches(text))
                if (decimal.TryParse(m.Value, NumberStyles.Number, CultureInfo.GetCultureInfo("de-DE"), out var v))
                    set.Add(v);
            return set;
        }

        /// <summary>
        /// A receipt of PP against the text of its document. PP derives the gross (market value of a trade,
        /// gross of an income) from the final amount, fees and taxes; that derived gross has to stand in the
        /// document, else a fee or a tax was taken for something it is not. Final amount and shares have to
        /// stand in it as well, and a gross in another currency times its rate has to give the gross.
        /// </summary>
        public static Check[] Receipt(Receipt receipt, HashSet<decimal> numbers)
        {
            var checks = new List<Check>();
            decimal amount = Math.Abs(receipt.Amount);
            if (amount != 0)
            {
                bool stands = numbers.Contains(amount) || Derived(receipt, numbers);
                checks.Add(new Check("Endbetrag steht im Beleg", stands, amount, stands ? amount : 0));
            }
            bool hasCosts = receipt.Fees != 0 || receipt.Taxes != 0;
            if (receipt.GrossValue != 0 && hasCosts)
                checks.Add(new Check("Kurswert bzw. Brutto (Endbetrag ∓ Kosten ∓ Steuern) steht im Beleg", numbers.Contains(Math.Abs(receipt.GrossValue)), Math.Abs(receipt.GrossValue), numbers.Contains(Math.Abs(receipt.GrossValue)) ? Math.Abs(receipt.GrossValue) : 0));
            if (receipt.Shares != 0)
                checks.Add(new Check("Stück stehen im Beleg", numbers.Contains(receipt.Shares), receipt.Shares, numbers.Contains(receipt.Shares) ? receipt.Shares : 0));
            if (receipt.ForexGross is decimal fx && receipt.ExchangeRate is decimal rate && rate != 0)
            {
                // PP keeps the rate as account currency per security currency; a bank may print either way round.
                decimal viaRate = fx * rate, viaInverse = fx / rate, gross = Math.Abs(receipt.GrossValue);
                bool ok = Math.Abs(viaRate - gross) <= Cent * 2 || Math.Abs(viaInverse - gross) <= Cent * 2;
                checks.Add(new Check("Brutto in Fremdwährung × Devisenkurs = Brutto", ok, gross, Math.Abs(viaRate - gross) < Math.Abs(viaInverse - gross) ? viaRate : viaInverse));
            }
            return checks.ToArray();
        }

        /// <summary>
        /// A final amount the document does not print but gives by its other numbers: gross, fees and taxes
        /// all stand in it and the gross less or plus the costs is the amount, as in a closing of an account
        /// that prints the interest and the taxes on it, then only the new balance.
        /// </summary>
        static bool Derived(Receipt receipt, HashSet<decimal> numbers)
        {
            decimal gross = Math.Abs(receipt.GrossValue), fees = Math.Abs(receipt.Fees), taxes = Math.Abs(receipt.Taxes);
            if (gross == 0 || fees + taxes == 0 || !numbers.Contains(gross)
                || (fees != 0 && !numbers.Contains(fees)) || (taxes != 0 && !numbers.Contains(taxes)))
                return false;
            decimal amount = Math.Abs(receipt.Amount);
            return gross - fees - taxes == amount || gross + fees + taxes == amount;
        }

        /// <summary>
        /// The positions of a depot statement against what it prints: their number, the sum of their values,
        /// and quantity × price = value for each (nominal in percent; a tenth of a percent for rounded prices).
        /// </summary>
        public static Check[] DepotStatement(DepotStatement statement)
        {
            var checks = new List<Check>();
            if (statement.PrintedCount != null)
                checks.Add(new Check("Anzahl Posten", statement.Positions.Count == statement.PrintedCount, statement.PrintedCount.Value, statement.Positions.Count));
            if (statement.PrintedTotal != null)
            {
                decimal sum = statement.Positions.Sum(p => p.Value);
                checks.Add(new Check("Summe der Kurswerte = Gesamtkurswert", Math.Abs(sum - statement.PrintedTotal.Value) < Cent, statement.PrintedTotal.Value, sum));
            }
            int wrong = 0;
            foreach (var p in statement.Positions)
            {
                decimal product = p.Quantity * p.Price * (p.Nominal ? 0.01m : 1m);
                if (Math.Abs(product - p.Value) > Math.Max(Cent, Math.Abs(p.Value) * 0.001m))
                    wrong++;
            }
            checks.Add(new Check("Stück × Kurs = Kurswert je Position", wrong == 0, 0, wrong));
            return checks.ToArray();
        }

        /// <summary>Old balance plus all bookings gives the new balance: no booking is missing or read twice.</summary>
        public static Check StatementBalance(AccountStatement statement)
        {
            decimal actual = statement.OpeningBalance + statement.Bookings.Sum(b => b.Amount);
            return new Check("Saldo alt + Buchungen = Saldo neu", Math.Abs(actual - statement.ClosingBalance) < Cent, statement.ClosingBalance, actual);
        }
    }
}
