// SPDX-License-Identifier: EPL-1.0
// The depot statement reader reads every position of a Consorsbank depot statement, and the calculator
// checks number, total and quantity × price against what the statement prints. The statement here is
// made up, in the layout of 2026.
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
    public sealed class ConsorsbankDepotStatementTests
    {
        private readonly ITestOutputHelper output;

        public ConsorsbankDepotStatementTests(ITestOutputHelper output) => this.output = output;

        const string Statement = """
            Consorsbank • 90318 Nürnberg
            Depotnummer: 1234567890
            Nürnberg, 02.01.2026
            Bestandsaufstellung Wertpapiere per 31.12.2025 Depot 1234567890
            Sehr geehrte Damen und Herren,
            als Anlage zu diesem Schreiben erhalten Sie Ihren Depotauszug per 31.12.2025.
            Bestandsaufstellung Wertpapiere per 31.12.2025 Depot 1234567890
            Währung Anzahl / Nominale Wertpapier Wertpapier- Kurs/Kursdatum Kurswert Anteil-
            Kennnummer in % Verwahrart Devisenkurs in EUR depotwert
            ST 10,00 SAP SE INHABER-AKTIEN O.N. 716460 120,0000 EUR 1.200,00
            Aktie EUR (Xetra) 40,23
            Girosammelverwahrung Deutschland
            ST 25,50 ISHS-CORE MSCI WORLD DL A A0RPWH 70,2000 EUR 1.790,10
            Fondsanteil USD (Xetra) 60,00
            Wertpapierrechnung Irland
            NOM 1.000,00 BUND ANL 2034 113524 99,2500 EUR 992,50
            Anleihe EUR 0,00
            Girosammelverwahrung Deutschland
            ANZAHL POSTEN 03 GESAMTKURSWERT EUR 3.982,60
            """;

        [Fact]
        public void Positions_NumberTotalAndEachPositionAddUp()
        {
            var statement = ConsorsbankDepotStatement.Read(Statement);

            Assert.Equal("1234567890", statement.DepotNumber);
            Assert.Equal(new DateTime(2025, 12, 31), statement.Date);
            Assert.Equal(new[] { "716460", "A0RPWH", "113524" }, statement.Positions.Select(p => p.Wkn));
            Assert.Equal(new[] { false, false, true }, statement.Positions.Select(p => p.Nominal));
            Assert.All(Calculator.DepotStatement(statement), c => Assert.True(c.Passed, c.Name));
        }

        [Fact]
        public void PositionMissingFromTheText_FailsNumberAndTotal()
        {
            var statement = ConsorsbankDepotStatement.Read(Statement.Replace("ST 10,00 SAP SE INHABER-AKTIEN O.N. 716460 120,0000 EUR 1.200,00", "Position nicht lesbar"));

            var checks = Calculator.DepotStatement(statement);
            Assert.False(checks.Single(c => c.Name == "Anzahl Posten").Passed);
            Assert.False(checks.Single(c => c.Name.StartsWith("Summe")).Passed);
        }

        [Fact]
        public void PriceThatDoesNotFitTheValue_IsNamed()
        {
            var statement = ConsorsbankDepotStatement.Read(Statement.Replace("716460 120,0000 EUR", "716460 12,0000 EUR"));

            Assert.False(Calculator.DepotStatement(statement).Single(c => c.Name.StartsWith("Stück")).Passed);
        }

        [Fact]
        public void AccountStatement_IsNoDepotStatement()
        {
            Assert.Null(ConsorsbankDepotStatement.Read("Kontoauszug 3 Konto-Nr. 1234567890 Blatt 1 / 1\nZINS/DIVID. 15.03. 8809 17.03. 120,50+"));
        }

        /// <summary>Real depot statements from BANKPDF_BELEGE (never in the repository); prints counts only.</summary>
        [Fact]
        public void LocalDocuments_EveryDepotStatementAddsUp()
        {
            string folders = Environment.GetEnvironmentVariable("BANKPDF_BELEGE");
            if (string.IsNullOrEmpty(folders))
                return;
            var files = folders.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(f => Directory.EnumerateFiles(f, "*.pdf", SearchOption.AllDirectories)).ToList();
            int statements = 0, failed = 0;
            foreach (var file in files)
            {
                var statement = ConsorsbankDepotStatement.Read(PdfTextStripper.GetText(file));
                if (statement == null) continue;
                statements++;
                if (!Calculator.DepotStatement(statement).All(c => c.Passed)) failed++;
            }
            output.WriteLine($"{files.Count} PDFs, {statements} Depotauszüge, {failed} mit fehlgeschlagener Prüfung");
            Assert.Equal(0, failed);
        }
    }
}
