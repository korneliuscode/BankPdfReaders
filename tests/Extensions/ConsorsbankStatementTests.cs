// SPDX-License-Identifier: EPL-1.0
// The statement reader reads every booking of a Consorsbank or DAB account statement, and the
// calculator proves with the old and new booking balance that none is missing. The statements here
// are the public test texts of Portfolio Performance and made-up statements in today's layout.
using System;
using System.IO;
using System.Linq;
using PdfBelege.Checks;
using PdfBelege.Extensions;
using PdfBelege.PdfText;
using Xunit;
using Xunit.Abstractions;

namespace PdfBelege.Tests.Extensions
{
    public sealed class ConsorsbankStatementTests
    {
        private readonly ITestOutputHelper output;

        public ConsorsbankStatementTests(ITestOutputHelper output) => this.output = output;

        static string TestText(string name)
        {
            var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "TestData", "consorsbank", name));
            int start = Array.FindIndex(lines, l => l.StartsWith("-----", StringComparison.Ordinal));
            return string.Join("\n", lines.Skip(start + 1));
        }

        [Theory]
        [InlineData("Kontoauszug01.txt")]
        [InlineData("Kontoauszug02.txt")]
        [InlineData("Kontoauszug03.txt")]
        [InlineData("Kontoauszug04.txt")]
        [InlineData("Kontoauszug05.txt")]
        [InlineData("Kontoauszug06.txt")]
        [InlineData("Kontoauszug07.txt")]
        public void PublicStatements_BalanceAddsUp(string name)
        {
            var statement = ConsorsbankStatement.Read(TestText(name));

            Assert.NotNull(statement);
            Assert.True(Calculator.StatementBalance(statement).Passed);
        }

        [Fact]
        public void PublicStatement_ReadsTheBookingsThatPortfolioPerformanceLeavesToTheSettlements()
        {
            var statement = ConsorsbankStatement.Read(TestText("Kontoauszug01.txt"));

            var securities = statement.Bookings.Where(b => b.Kind == StatementBookingKind.Securities).ToList();
            Assert.NotEmpty(securities);
            Assert.All(securities, b => Assert.NotNull(b.Wkn));
            Assert.Contains(securities, b => b.Trade == "Verkauf" && b.Wkn == "659990" && b.Amount == 13166.19m);
            Assert.Contains(securities, b => b.Trade == "Kauf" && b.Wkn == "DE4FY1" && b.Amount == -6080.10m);
        }

        [Fact]
        public void PublicStatement_HeaderAndBalances()
        {
            var statement = ConsorsbankStatement.Read(TestText("Kontoauszug07.txt"));

            Assert.Equal("Tagesgeldkonto", statement.AccountType);
            Assert.Equal("0123456789", statement.AccountNumber);
            Assert.Equal("EUR", statement.Currency);
            Assert.Equal(new DateTime(2023, 9, 29), statement.Date);
            Assert.Equal(2, statement.Number);
            Assert.Equal(10000.00m, statement.OpeningBalance);
            Assert.Equal(39412.01m, statement.ClosingBalance);
            Assert.Equal(new[] { 10000.00m, 19850.00m, 9500.00m, -10000.00m, -22.20m, 84.21m }, statement.Bookings.Select(b => b.Amount));
            Assert.Equal(StatementBookingKind.Tax, statement.Bookings[4].Kind);
            Assert.Equal(StatementBookingKind.Closing, statement.Bookings[5].Kind);
        }

        // A made-up statement in the layout of 2026: income and trades of securities, the balance per day between them.
        const string Today = """
            Consorsbank • 90318 Nürnberg
            Kontonummer 1234567890
            Kontotyp Verrechnungskonto
            Kontoinhaber Erika Mustermann
            Erika Mustermann
            Musterweg 1 Vermerk der Bank 1000
            12345 Musterstadt 1234567890/00
            Soll Haben
            Buchungssaldo alt
            1.000,00+
            Buchungssaldo neu
            1.250,00+
            Kontostand zum 31.03.26
            1.250,00+
            Kontoauszug 3 Konto-Nr. 1234567890 Blatt 1 / 1
            Datum 31.03.26 Bankleitzahl 760 300 80 Kontowährung EUR
            BIC CSDBDE71XXX
            IBAN DE89370400440532013000
            Text/Verwendungszweck Datum PNNr Wert Soll Haben
            ZINS/DIVID. 15.03. 8809 17.03. 120,50+
            ISHS-CORE MSCI WORLD DL A
            WKN: A0RPWH
            *** Kontostand zum 15.03. *** 1.120,50+
            EFFEKTEN NR.1234567890123 20.03. 8808 22.03. 500,00-
            WP-ABRECHNUNG 1234567890123
            Kauf WKN: A0RPWH
            ISHS-CORE MSCI WORLD DL A
            EFFEKTEN NR.1234567890124 25.03. 8808 27.03. 629,50+
            WP-ABRECHNUNG 1234567890124
            Verkauf WKN: 716460
            SAP SE O.N.
            *** Kontostand zum 27.03. *** 1.250,00+
            Hinweis für Kontoauszüge
            Einwendungen wegen Unrichtigkeit oder Unvollständigkeit dieser Mitteilung müssen unverzüglich erhoben werden.
            """;

        [Fact]
        public void TodaysLayout_EveryBookingWithItsSecurity()
        {
            var statement = ConsorsbankStatement.Read(Today);

            Assert.True(Calculator.StatementBalance(statement).Passed);
            Assert.Equal(new[] { StatementBookingKind.Income, StatementBookingKind.Securities, StatementBookingKind.Securities }, statement.Bookings.Select(b => b.Kind));
            Assert.Equal(new[] { "A0RPWH", "A0RPWH", "716460" }, statement.Bookings.Select(b => b.Wkn));
            Assert.Equal(new[] { null, "Kauf", "Verkauf" }, statement.Bookings.Select(b => b.Trade));
            Assert.Equal(new DateTime(2026, 3, 17), statement.Bookings[0].ValueDate);
        }

        [Fact]
        public void BalanceLinesBetweenBookings_AreNoBookings()
        {
            var statement = ConsorsbankStatement.Read(Today);

            Assert.Equal(3, statement.Bookings.Count);
            Assert.DoesNotContain(statement.Bookings.SelectMany(b => b.Lines), l => l.Contains("Kontostand"));
        }

        [Fact]
        public void MissingBooking_FailsTheBalance()
        {
            var statement = ConsorsbankStatement.Read(Today.Replace("ZINS/DIVID. 15.03. 8809 17.03. 120,50+", "Zinsgutschrift folgt"));

            var check = Calculator.StatementBalance(statement);
            Assert.False(check.Passed);
            Assert.Equal(-120.50m, check.Difference);
        }

        [Fact]
        public void BookingAtTheEndOfTheYear_OnAStatementOfJanuary_BelongsToTheYearBefore()
        {
            var statement = ConsorsbankStatement.Read(Today.Replace("Datum 31.03.26", "Datum 05.01.26").Replace("ZINS/DIVID. 15.03. 8809 17.03.", "ZINS/DIVID. 30.12. 8809 02.01."));

            Assert.Equal(new DateTime(2025, 12, 30), statement.Bookings[0].BookingDate);
            Assert.Equal(new DateTime(2026, 1, 2), statement.Bookings[0].ValueDate);
        }

        [Fact]
        public void ClosingOfTheAccount_IsNoStatement()
        {
            Assert.Null(ConsorsbankStatement.Read(TestText("Kontoabschluss01.txt")));
        }

        /// <summary>
        /// Real statements, which never go into the repository: BANKPDF_BELEGE names local folders of
        /// PDFs (separated by ;). Every statement among them has to balance. Prints counts only.
        /// </summary>
        [Fact]
        public void LocalDocuments_EveryStatementBalances()
        {
            string folders = Environment.GetEnvironmentVariable("BANKPDF_BELEGE");
            if (string.IsNullOrEmpty(folders))
                return;
            var files = folders.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(f => Directory.EnumerateFiles(f, "*.pdf", SearchOption.AllDirectories)).OrderBy(f => f, StringComparer.Ordinal).ToList();
            int statements = 0, failed = 0;
            foreach (var file in files)
            {
                var statement = ConsorsbankStatement.Read(PdfTextStripper.GetText(file, int.MaxValue, PdfBoxVersion.V1_8));
                if (statement == null) continue;
                statements++;
                if (!Calculator.StatementBalance(statement).Passed) failed++;
            }
            output.WriteLine($"{files.Count} PDFs, {statements} Kontoauszüge, {failed} ohne aufgehenden Saldo");
            Assert.Equal(0, failed);
        }
    }
}
