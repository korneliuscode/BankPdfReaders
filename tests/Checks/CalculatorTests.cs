// SPDX-License-Identifier: EPL-1.0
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

        const string Closing = """
            ABSCHLUSS FÜR KONTO 0123 456 789 VOM 31.12.2025 BIS 31.03.2026/EUR
            ZINSEN
            0,30000 % HABENZINS 31.12.25-07.03.26 2,78 H
            0,60000 % HABENZINS 07.03.26-31.03.26 1,91 H
            SUMME DER ABSCHLUSSPOSTEN 4,69 H
            25,000% KAPITALERTRAGSTEUER AUS EUR 4,69 H 1,17 S
            5,500% SOLIDARITAETSZUSCHLAG AUS EUR 1,17 S 0,06 S
            SUMME STEUERN 1,23 S
            RECHNUNGSABSCHLUSSSALDO PER 31.03.2026 4.974,78 H
            """;

        [Fact]
        public void FinalAmountTheDocumentGivesByGrossAndTaxes_Passes()
        {
            var interest = new Receipt(ReceiptKind.Interest, new DateTime(2026, 3, 31), 3.46m, "EUR", 0, null, null, null, 0, 1.23m, 4.69m, null, null, null, null);

            var checks = Calculator.Receipt(interest, Calculator.NumbersIn(Closing));

            Assert.All(checks, c => Assert.True(c.Passed, c.Name));
        }

        [Fact]
        public void FinalAmountThatNoPrintedNumbersGive_Fails()
        {
            var interest = new Receipt(ReceiptKind.Interest, new DateTime(2026, 3, 31), 3.50m, "EUR", 0, null, null, null, 0, 1.19m, 4.69m, null, null, null, null);

            var checks = Calculator.Receipt(interest, Calculator.NumbersIn(Closing));

            Assert.False(checks.Single(c => c.Name == "Endbetrag steht im Beleg").Passed);
        }
    }
}
