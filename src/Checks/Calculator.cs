// Checks the numbers the readers delivered against each other. It reads no document itself: a check
// passes when the amounts a document prints add up the way the document says they do.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfBelege.Extensions;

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
