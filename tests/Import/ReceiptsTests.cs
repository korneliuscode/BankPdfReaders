// Deliveries that PP reads but does not import come through as deliveries, so an application can book them.
using System;
using System.IO;
using System.Linq;
using PdfBelege.Import;
using Xunit;

namespace PdfBelege.Tests.Import
{
    public sealed class ReceiptsTests
    {
        static string TestText(string bank, string name)
        {
            var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "TestData", bank, name));
            int start = Array.FindIndex(lines, l => l.StartsWith("-----", StringComparison.Ordinal));
            return string.Join("\n", lines.Skip(start + 1));
        }

        static Receipt Single(string bank, string name) =>
            Assert.Single(Receipts.From(PdfImport.ReadText(name, TestText(bank, name))));

        [Fact]
        public void TheExchangeOfAFundMerger_IsADeliveryOutAndIn()
        {
            var outbound = Single("consorsbank", "UebertragAusgang02.txt");
            var inbound = Single("consorsbank", "UebertragEingang02.txt");

            Assert.Equal(ReceiptKind.DeliveryOutbound, outbound.Kind);
            Assert.Equal("ETF110", outbound.Wkn);
            Assert.Equal(20.37254m, outbound.Shares);
            Assert.Equal(new DateTime(2023, 4, 26), outbound.Date);
            Assert.Equal(0m, outbound.Amount);

            Assert.Equal(ReceiptKind.DeliveryInbound, inbound.Kind);
            Assert.Equal("ETF018", inbound.Wkn);
            Assert.Equal(20.37254m, inbound.Shares);
            Assert.Equal(outbound.Date, inbound.Date);
        }

        [Fact]
        public void TheCostBroughtIn_KeepsIsinAndValue()
        {
            var inbound = Single("consorsbank", "Anschaffung01.txt");

            Assert.Equal(ReceiptKind.DeliveryInbound, inbound.Kind);
            Assert.False(string.IsNullOrEmpty(inbound.Isin));
            Assert.Equal(333m, inbound.Shares);
            Assert.Equal(1261.51m, inbound.GrossValue);
        }
    
        [Fact]
        public void ACancelledDividend_IsTheDividendWithEveryAmountTurnedRound()
        {
            var r = Single("consorsbank", "DividendeStorno01.txt");

            Assert.Equal(ReceiptKind.Dividend, r.Kind);
            Assert.True(r.Amount < 0m);
            Assert.True(r.GrossValue < 0m);
            Assert.True(r.Taxes <= 0m);
        }
    }
}
