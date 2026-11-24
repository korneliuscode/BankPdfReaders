// SPDX-License-Identifier: EPL-1.0
// The statements of bank accounts: the lines of a statement give every booking, and its old and new
// balance prove that none is missing. The texts are the public test texts of Portfolio Performance;
// those left out here are shortened in a way that their balances no longer fit their bookings.
using System;
using System.IO;
using System.Linq;
using PdfBelege.Import;
using PdfBelege.PdfText;
using Xunit;

namespace PdfBelege.Tests.Extensions
{
    public sealed class BankStatementsTests
    {
        static PdfBoxVersion VersionOf(string path) =>
            File.ReadLines(Path.Combine(AppContext.BaseDirectory, "TestData", path)).First().Contains("1.8") ? PdfBoxVersion.V1_8 : PdfBoxVersion.V3;

        static string TestText(string path)
        {
            var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "TestData", path));
            int start = Array.FindIndex(lines, l => l.StartsWith("-----", StringComparison.Ordinal));
            return string.Join("\n", lines.Skip(start + 1));
        }

        [Theory]
        [InlineData("comdirect/Finanzreport03.txt")]
        [InlineData("comdirect/Finanzreport04.txt")]
        [InlineData("comdirect/Finanzreport05.txt")]
        [InlineData("comdirect/Finanzreport06.txt")]
        [InlineData("comdirect/Finanzreport08MitAuslandsueberweisung.txt")]
        [InlineData("comdirect/Finanzreport09MitSteuerverrechnungNegativ.txt")]
        [InlineData("comdirect/Finanzreport10MitSteuerverrechnungPositiv.txt")]
        [InlineData("comdirect/Finanzreport11.txt")]
        [InlineData("comdirect/Finanzreport12.txt")]
        [InlineData("comdirect/Finanzreport13.txt")]
        [InlineData("comdirect/Finanzreport14.txt")]
        [InlineData("comdirect/Finanzreport15.txt")]
        [InlineData("consorsbank/Kontoauszug01.txt")]
        [InlineData("consorsbank/Kontoauszug02.txt")]
        [InlineData("consorsbank/Kontoauszug03.txt")]
        [InlineData("consorsbank/Kontoauszug04.txt")]
        [InlineData("consorsbank/Kontoauszug05.txt")]
        [InlineData("consorsbank/Kontoauszug06.txt")]
        [InlineData("consorsbank/Kontoauszug07.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug01.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug02.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug03.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug04.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug05.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug06.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug07.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug09.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug10.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug11.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug12.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug14.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug15.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug16.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug17.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug18.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug20.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug21.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug22.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug24.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug27.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug28.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug29.txt")]
        [InlineData("dadatbankenhaus/Kontoauszug30.txt")]
        [InlineData("dadatbankenhaus/StornoKontoauszug01.txt")]
        [InlineData("deutschebank/GiroKontoauszug05.txt")]
        [InlineData("deutschebank/GiroKontoauszug08.txt")]
        [InlineData("deutschebank/GiroKontoauszug09.txt")]
        [InlineData("deutschebank/GiroKontoauszug10.txt")]
        [InlineData("deutschebank/GiroKontoauszug11.txt")]
        [InlineData("direkt1822bank/Kontoauszug01.txt")]
        [InlineData("dkb/GiroKontoauszug07.txt")]
        [InlineData("dkb/GiroKontoauszug08.txt")]
        [InlineData("dkb/GiroKontoauszug09.txt")]
        [InlineData("dkb/GiroKontoauszug17.txt")]
        [InlineData("dkb/GiroKontoauszug20.txt")]
        [InlineData("dkb/GiroKontoauszug21.txt")]
        [InlineData("dkb/GiroKontoauszug23.txt")]
        [InlineData("dkb/GiroKontoauszug25.txt")]
        [InlineData("dkb/GiroKontoauszug28.txt")]
        [InlineData("dkb/GiroKontoauszug29.txt")]
        [InlineData("dkb/GiroKontoauszug30.txt")]
        [InlineData("dkb/GiroKontoauszug31.txt")]
        [InlineData("dkb/GiroKontoauszug33.txt")]
        [InlineData("dkb/GiroKontoauszug37.txt")]
        [InlineData("dkb/GiroKontoauszug38.txt")]
        [InlineData("dkb/KreditKontoauszug02.txt")]
        [InlineData("dkb/KreditKontoauszug03.txt")]
        [InlineData("dkb/KreditKontoauszug04.txt")]
        [InlineData("dkb/KreditKontoauszug07.txt")]
        [InlineData("dkb/KreditKontoauszug08.txt")]
        [InlineData("dkb/KreditKontoauszug09.txt")]
        [InlineData("dkb/KreditKontoauszug10.txt")]
        [InlineData("dkb/TagesgeldKontoauszug01.txt")]
        [InlineData("dkb/TagesgeldKontoauszug02.txt")]
        [InlineData("dkb/TagesgeldKontoauszug04.txt")]
        [InlineData("fintechgroupbank/FinTechKontoauszug02.txt")]
        [InlineData("fintechgroupbank/FinTechKontoauszug04.txt")]
        [InlineData("fintechgroupbank/FinTechKontoauszug05.txt")]
        [InlineData("fintechgroupbank/FinTechKontoauszug06.txt")]
        [InlineData("fintechgroupbank/FlatExDegiroKontoauszug03.txt")]
        [InlineData("fintechgroupbank/FlatExDegiroKontoauszug06.txt")]
        [InlineData("fintechgroupbank/FlatExKontoauszug02.txt")]
        [InlineData("fintechgroupbank/FlatExKontoauszug04.txt")]
        [InlineData("fintechgroupbank/biwAGKontoauszug02.txt")]
        [InlineData("fintechgroupbank/biwAGKontoauszug03.txt")]
        [InlineData("ingdiba/ExtraKontoauszug01.txt")]
        [InlineData("ingdiba/ExtraKontoauszug02.txt")]
        [InlineData("ingdiba/ExtraKontoauszug03.txt")]
        [InlineData("ingdiba/GiroKontoauszug01.txt")]
        [InlineData("ingdiba/GiroKontoauszug02.txt")]
        [InlineData("ingdiba/GiroKontoauszug08.txt")]
        [InlineData("ingdiba/GiroKontoauszug09.txt")]
        [InlineData("ingdiba/VLKontoauszug01.txt")]
        [InlineData("ingdiba/VLKontoauszug02.txt")]
        [InlineData("ingdiba/VLKontoauszug03.txt")]
        [InlineData("merkurprivatbank/Kontoauszug01.txt")]
        [InlineData("merkurprivatbank/Kontoauszug02.txt")]
        [InlineData("oldenburgischelandesbankag/Kontoauszug01.txt")]
        [InlineData("oldenburgischelandesbankag/Kontoauszug02.txt")]
        [InlineData("oldenburgischelandesbankag/Kontoauszug03.txt")]
        [InlineData("onvista/Kontoauszug01.txt")]
        [InlineData("onvista/Kontoauszug02.txt")]
        [InlineData("onvista/Kontoauszug03.txt")]
        [InlineData("onvista/Kontoauszug04.txt")]
        [InlineData("onvista/Kontoauszug06.txt")]
        [InlineData("onvista/Kontoauszug07.txt")]
        [InlineData("onvista/Kontoauszug08.txt")]
        [InlineData("onvista/Kontoauszug09.txt")]
        [InlineData("onvista/Kontoauszug10.txt")]
        [InlineData("onvista/Kontoauszug11.txt")]
        [InlineData("onvista/Kontoauszug12.txt")]
        [InlineData("onvista/Kontoauszug13.txt")]
        [InlineData("onvista/Kontoauszug15.txt")]
        [InlineData("onvista/Kontoauszug17.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug03.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug04.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug05.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug06.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug08.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug09.txt")]
        [InlineData("raiffeisenbankgruppe/Kontoauszug10.txt")]
        [InlineData("sbroker/GiroKontoauszug01.txt")]
        [InlineData("sbroker/GiroKontoauszug02.txt")]
        [InlineData("sbroker/GiroKontoauszug03.txt")]
        [InlineData("sbroker/GiroKontoauszug04.txt")]
        [InlineData("sbroker/GiroKontoauszug07.txt")]
        [InlineData("sbroker/GiroKontoauszug16.txt")]
        [InlineData("sbroker/GiroKontoauszug17.txt")]
        [InlineData("sbroker/GiroKontoauszug29.txt")]
        [InlineData("sbroker/GiroKontoauszug30.txt")]
        [InlineData("sbroker/GiroKontoauszug35.txt")]
        [InlineData("sbroker/GiroKontoauszug36.txt")]
        [InlineData("sbroker/GiroKontoauszug38.txt")]
        [InlineData("sbroker/GiroKontoauszug43.txt")]
        [InlineData("sbroker/GiroKontoauszug45.txt")]
        [InlineData("sbroker/GiroKontoauszug46.txt")]
        [InlineData("sbroker/KreditKontoauszug05.txt")]
        [InlineData("scalablecapital/Kontoauszug05.txt")]
        [InlineData("scalablecapital/Kontoauszug07.txt")]
        [InlineData("tradegateag/Kontoauszug01.txt")]
        [InlineData("tradegateag/Kontoauszug02.txt")]
        [InlineData("traderepublic/Kontoauszug06.txt")]
        [InlineData("traderepublic/Kontoauszug09.txt")]
        [InlineData("traderepublic/Kontoauszug10.txt")]
        [InlineData("traderepublic/Kontoauszug12.txt")]
        [InlineData("traderepublic/Kontoauszug16.txt")]
        [InlineData("traderepublic/Kontoauszug17.txt")]
        [InlineData("traderepublic/Kontoauszug18.txt")]
        [InlineData("traderepublic/Kontoauszug21.txt")]
        [InlineData("traderepublic/Kontoauszug23.txt")]
        [InlineData("traderepublic/Kontoauszug24.txt")]
        [InlineData("traderepublic/Kontoauszug25.txt")]
        [InlineData("traderepublic/Kontoauszug27.txt")]
        [InlineData("traderepublic/Kontoauszug28.txt")]
        [InlineData("traderepublic/Kontoauszug30.txt")]
        [InlineData("traderepublic/Kontoauszug32.txt")]
        [InlineData("traderepublic/Kontoauszug33.txt")]
        [InlineData("traderepublic/Kontoauszug34.txt")]
        [InlineData("traderepublic/Kontoauszug37.txt")]
        [InlineData("traderepublic/Kontoauszug38.txt")]
        [InlineData("traderepublic/Kontoauszug39.txt")]
        [InlineData("traderepublic/Kontoauszug41.txt")]
        [InlineData("traderepublic/Kontoauszug42.txt")]
        [InlineData("umweltbankag/Kontoauszug01.txt")]
        public void PublicStatements_AddUp(string path)
        {
            var results = BankStatements.ReadAllText(TestText(path), VersionOf(path), Path.GetFileName(path));

            Assert.NotEmpty(results);
            Assert.All(results, r => Assert.True(r.Complete, $"{path}: {r.Missing} missing"));
            Assert.All(results, r => Assert.NotEmpty(r.Statement.Bookings));
        }

        [Fact]
        public void ADocumentReadBefore_IsReadFromTheTextsItKept()
        {
            string text = TestText("ingdiba/GiroKontoauszug02.txt");
            var document = new ReadDocument("GiroKontoauszug02.pdf", DocumentKind.Unknown, Array.Empty<Receipt>(), null, null, Array.Empty<PdfBelege.Checks.Check>(), null)
            {
                Text = text,
                LegacyText = "",
            };

            var result = Assert.Single(BankStatements.ReadAll(document));

            Assert.True(result.Complete);
            Assert.Equal(BankStatements.ReadText(text).Statement.Bookings.Count, result.Statement.Bookings.Count);
        }

        [Fact]
        public void IncomeOfSecurities_IsABookingOfTheStatementToo()
        {
            // PP leaves these to the credit notes of the securities; the account still received the money.
            var result = BankStatements.ReadText(TestText("ingdiba/GiroKontoauszug02.txt"));

            Assert.True(result.Complete);
            Assert.Contains(result.Statement.Bookings, b => b.Type.StartsWith("Zins/Dividende", StringComparison.Ordinal) && b.Amount == 155.24m);
            var tax = result.Statement.Bookings.Single(b => b.Type == "Kapitalertragsteuer");
            Assert.Equal(-1.38m, tax.Amount);
            Assert.Equal(new DateTime(2016, 12, 30), tax.BookingDate);
        }

        [Fact]
        public void CardPayment_KeepsItsTextLines()
        {
            var result = BankStatements.ReadText(TestText("dkb/GiroKontoauszug30.txt"));

            var card = result.Statement.Bookings.First();
            Assert.Equal(-460.00m, card.Amount);
            Assert.Equal("Kartenzahlung onl", card.Type);
            Assert.StartsWith("WOKO.GMBH", card.Lines[0], StringComparison.Ordinal);
            // The day is split in this text ("1 7.02.2025") and still read.
            Assert.Contains(result.Statement.Bookings, b => b.BookingDate == new DateTime(2025, 2, 17) && b.Amount == -44.00m);
        }

        [Fact]
        public void AmountAboveItsLine_IsRead()
        {
            // In this text the right-hand column stands above the date and text of each booking.
            var result = BankStatements.ReadText(TestText("dkb/TagesgeldKontoauszug02.txt"));

            Assert.True(result.Complete);
            Assert.Equal(3219.26m, result.Statement.OpeningBalance);
            Assert.Equal(20000.00m, result.Statement.ClosingBalance);
            Assert.Contains(result.Statement.Bookings, b => b.Type == "Überweisung" && b.Amount == -2000.00m);
        }

        [Fact]
        public void StatementWhoseBalancesDoNotFit_TellsWhatIsMissing()
        {
            // This text keeps two bookings of a longer statement.
            var result = BankStatements.ReadText(TestText("dkb/GiroKontoauszug34.txt"));

            Assert.NotNull(result);
            Assert.False(result.Complete);
            Assert.NotEqual(0m, result.Missing);
        }

        [Fact]
        public void ReportOfSeveralAccounts_GivesAStatementPerAccount()
        {
            var results = BankStatements.ReadAllText(TestText("comdirect/Finanzreport04.txt"));

            Assert.Equal(3, results.Count);
            Assert.All(results, r => Assert.True(r.Complete));
            Assert.StartsWith("Girokonto", results[0].Title, StringComparison.Ordinal);
            Assert.Equal("Tagesgeld PLUS-Konto", results[1].Title);
        }

        [Fact]
        public void BalanceAfterEachBooking_GivesTheAmounts()
        {
            // Trade Republic prints the balance after each booking and the day with the name of the month.
            var result = BankStatements.ReadText(TestText("traderepublic/Kontoauszug06.txt"));

            Assert.True(result.Complete);
            Assert.Contains(result.Statement.Bookings, b => b.BookingDate == new DateTime(2024, 4, 1) && b.Amount == 147.34m);
            Assert.Contains(result.Statement.Bookings, b => b.BookingDate == new DateTime(2024, 4, 3) && b.Amount == -5.00m);
        }

        [Fact]
        public void SignInFrontAndDayWithoutYear_AreRead()
        {
            // Deutsche Bank: "15.10. 15.10. SEPA Überweisung von + 400,00", the old balance on the line below its words.
            var result = BankStatements.ReadText(TestText("deutschebank/GiroKontoauszug10.txt"));

            Assert.True(result.Complete);
            Assert.Contains(result.Statement.Bookings, b => b.BookingDate == new DateTime(2025, 10, 15) && b.Amount == 400.00m);
            Assert.Contains(result.Statement.Bookings, b => b.BookingDate == new DateTime(2025, 10, 21) && b.Amount == -200.00m);
        }

        [Fact]
        public void Settlement_IsNoStatement()
        {
            Assert.Null(BankStatements.ReadText(TestText("dkb/Kauf01.txt")));
        }
    }
}
