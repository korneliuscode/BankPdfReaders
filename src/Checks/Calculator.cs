// Checks the numbers the readers delivered against each other. It reads no document itself: a check
// passes when the amounts a document prints add up the way the document says they do.
using System;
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

        /// <summary>Old balance plus all bookings gives the new balance: no booking is missing or read twice.</summary>
        public static Check StatementBalance(AccountStatement statement)
        {
            decimal actual = statement.OpeningBalance + statement.Bookings.Sum(b => b.Amount);
            return new Check("Saldo alt + Buchungen = Saldo neu", Math.Abs(actual - statement.ClosingBalance) < Cent, statement.ClosingBalance, actual);
        }
    }
}
