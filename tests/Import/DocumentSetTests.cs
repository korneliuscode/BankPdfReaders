// The account a receipt belongs to, read from its text. The texts here are made up.
using PdfBelege.Import;
using Xunit;

namespace PdfBelege.Tests.Import
{
    public sealed class DocumentSetTests
    {
        [Fact]
        public void AccountOf_ASettlement_IsItsDepot()
        {
            const string text = """
                Depotnummer 0123456789
                zulasten Konto-Nr. 0987654321 1.214,90 EUR
                """;

            Assert.Equal(("0123456789", true), DocumentSet.AccountOf(text));
        }

        [Fact]
        public void AccountOf_AClosingOfAnAccount_IsTheAccount()
        {
            const string text = """
                Kontonummer                         0811223344
                Kontotyp                            Tagesgeldkonto
                ** ABSCHLUSS FÜR KONTO 0811 223 344 VOM 31.12.2025 BIS 31.03.2026/EUR **
                """;

            Assert.Equal(("0811223344", false), DocumentSet.AccountOf(text));
        }

        [Fact]
        public void AccountOf_ATextWithoutNumbers_IsEmpty()
        {
            Assert.Equal(("", false), DocumentSet.AccountOf("Ertragsgutschrift"));
        }
    }
}
