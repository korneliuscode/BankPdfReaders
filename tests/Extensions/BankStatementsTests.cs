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
        static string TestText(string path)
        {
            var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "TestData", path));
            int start = Array.FindIndex(lines, l => l.StartsWith("-----", StringComparison.Ordinal));
            return string.Join("\n", lines.Skip(start + 1));
        }

        [Theory]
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
        [InlineData("ingdiba/ExtraKontoauszug01.txt")]
        [InlineData("ingdiba/ExtraKontoauszug02.txt")]
        [InlineData("ingdiba/ExtraKontoauszug03.txt")]
        [InlineData("ingdiba/GiroKontoauszug01.txt")]
        [InlineData("ingdiba/GiroKontoauszug02.txt")]
        [InlineData("ingdiba/GiroKontoauszug08.txt")]
        [InlineData("ingdiba/GiroKontoauszug09.txt")]
        [InlineData("consorsbank/Kontoauszug01.txt")]
        [InlineData("consorsbank/Kontoauszug07.txt")]
        public void PublicStatements_AddUp(string path)
        {
            var result = BankStatements.ReadText(TestText(path), PdfBoxVersion.V3, Path.GetFileName(path));

            Assert.NotNull(result);
            Assert.True(result.Complete, $"{path}: {result.Missing} missing");
            Assert.NotEmpty(result.Statement.Bookings);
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
        public void Settlement_IsNoStatement()
        {
            Assert.Null(BankStatements.ReadText(TestText("dkb/Kauf01.txt")));
        }
    }
}
