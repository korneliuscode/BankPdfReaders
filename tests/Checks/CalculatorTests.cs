// The calculator checks the numbers the readers delivered against each other and against the numbers a
// document prints. The documents here are made up.
using System;
using System.Linq;
using PdfBelege.Checks;
using PdfBelege.Import;
using Xunit;

namespace PdfBelege.Tests.Checks
{
    public sealed class CalculatorTests
    {
        const string Settlement = """
            ORDERABRECHNUNG
            KAUF AM 05.03.2026 UM 09:30:09 XETRA
            Bezeichnung WKN ISIN
            SAP SE INHABER-AKTIEN O.N. 716460 DE0007164600
            Einheit Umsatz
            ST 10
            Preis pro Anteil 120,500000 EUR
            Kurswert 1.205,00 EUR
            Provision 9,90 EUR
            zulasten Konto-Nr. 1234567890 1.214,90 EUR
            Valuta 07.03.2026
            """;

        static Receipt Buy(decimal amount, decimal fees, decimal gross, decimal shares) =>
            new(ReceiptKind.Buy, new DateTime(2026, 3, 5), -amount, "EUR", shares, "716460", "DE0007164600", "SAP SE", fees, 0, gross, null, null, null, null);

        [Fact]
        public void NumbersIn_ReadsGermanNumbersWithAndWithoutThousands()
        {
            var numbers = Calculator.NumbersIn(Settlement);

            Assert.Contains(1214.90m, numbers);
            Assert.Contains(1205.00m, numbers);
            Assert.Contains(9.90m, numbers);
            Assert.Contains(10m, numbers);
            Assert.Contains(120.5m, numbers);
        }

        [Fact]
        public void Receipt_WhoseNumbersStandInTheDocument_Passes()
        {
            var checks = Calculator.Receipt(Buy(1214.90m, 9.90m, 1205.00m, 10m), Calculator.NumbersIn(Settlement));

            Assert.All(checks, c => Assert.True(c.Passed, c.Name));
        }

        [Fact]
        public void FeeTakenForSomethingElse_LeavesAGrossThatTheDocumentDoesNotPrint()
        {
            // A reader that took 19,90 as the fee derives a market value of 1.195,00, which stands nowhere.
            var checks = Calculator.Receipt(Buy(1214.90m, 19.90m, 1195.00m, 10m), Calculator.NumbersIn(Settlement));

            Assert.False(checks.Single(c => c.Name.StartsWith("Kurswert")).Passed);
        }
    }
}
