// SPDX-License-Identifier: EPL-1.0
// The reconciliation holds statements, receipts and depot statements of one bank against each other.
// All data here is made up.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfBelege.Checks;
using PdfBelege.Extensions;
using PdfBelege.Import;
using Xunit;

namespace PdfBelege.Tests.Checks
{
    public sealed class ReconciliationTests
    {
        static StatementBooking Line(DateTime date, decimal amount, StatementBookingKind kind, string wkn, string trade = null) =>
            new(date, date.AddDays(2), amount, kind == StatementBookingKind.Income ? "ZINS/DIVID." : "EFFEKTEN", kind, Array.Empty<string>(), wkn, trade);

        static AccountStatement Statement(params StatementBooking[] bookings) =>
            new("1234567890", "Verrechnungskonto", "EUR", new DateTime(2026, 3, 31), 3, 0m, bookings.Sum(b => b.Amount), bookings);

        static Receipt Receipt(ReceiptKind kind, DateTime date, decimal amount, string wkn, string isin = null, decimal shares = 0) =>
            new(kind, date, amount, "EUR", shares, wkn, isin, "Wertpapier", 0, 0, Math.Abs(amount), null, null, null, null);

        [Fact]
        public void EveryBookingWithItsReceipt_NothingMissing()
        {
            var statement = Statement(
                Line(new DateTime(2026, 3, 15), 120.50m, StatementBookingKind.Income, "A0RPWH"),
                Line(new DateTime(2026, 3, 20), -500.00m, StatementBookingKind.Securities, "716460", "Kauf"));
            var receipts = new[]
            {
                Receipt(ReceiptKind.Dividend, new DateTime(2026, 3, 13), 120.50m, "A0RPWH"),
                // A German ISIN holds the WKN: DE000 7164600 → 716460.
                Receipt(ReceiptKind.Buy, new DateTime(2026, 3, 18), -500.00m, null, "DE0007164600", 10),
            };

            var result = Reconciliation.Run(new[] { statement }, receipts, Array.Empty<DepotStatement>());

            Assert.Empty(result.MissingReceipts);
            Assert.Empty(result.ReceiptsWithoutBooking);
        }

        [Fact]
        public void BookingWithoutReceipt_NamesTheMissingReceipt()
        {
            var statement = Statement(Line(new DateTime(2026, 3, 15), 120.50m, StatementBookingKind.Income, "A0RPWH"));

            var result = Reconciliation.Run(new[] { statement }, Array.Empty<Receipt>(), Array.Empty<DepotStatement>());

            var missing = Assert.Single(result.MissingReceipts);
            Assert.Equal("A0RPWH", missing.Booking.Wkn);
        }

        [Fact]
        public void ReceiptOfAnotherAmount_IsNotTakenForTheBooking()
        {
            var statement = Statement(Line(new DateTime(2026, 3, 15), 120.50m, StatementBookingKind.Income, "A0RPWH"));
            var receipts = new[] { Receipt(ReceiptKind.Dividend, new DateTime(2026, 3, 13), 102.50m, "A0RPWH") };

            var result = Reconciliation.Run(new[] { statement }, receipts, Array.Empty<DepotStatement>());

            Assert.Single(result.MissingReceipts);
            Assert.Single(result.ReceiptsWithoutBooking);
        }

        [Fact]
        public void PaymentsNeedNoReceipt()
        {
            var transfer = new StatementBooking(new DateTime(2026, 3, 2), new DateTime(2026, 3, 2), 1000m, "EURO-UEBERW.", StatementBookingKind.Payment, Array.Empty<string>(), null, null);

            var result = Reconciliation.Run(new[] { Statement(transfer) }, Array.Empty<Receipt>(), Array.Empty<DepotStatement>());

            Assert.Empty(result.Bookings);
        }

        [Fact]
        public void Holdings_SharesBoughtAndSoldUpToTheDateOfTheDepotStatement()
        {
            var depot = new DepotStatement("1234567890", new DateTime(2026, 3, 31), "EUR",
                new[] { new DepotPosition(7m, false, "SAP SE", "716460", 120m, "EUR", 840m, Array.Empty<string>()) }, 1, 840m);
            var receipts = new[]
            {
                Receipt(ReceiptKind.Buy, new DateTime(2026, 1, 10), -1200m, "716460", shares: 10),
                Receipt(ReceiptKind.Sell, new DateTime(2026, 2, 10), 360m, "716460", shares: 3),
                // After the date of the depot statement: not yet in its holdings.
                Receipt(ReceiptKind.Buy, new DateTime(2026, 4, 10), -600m, "716460", shares: 5),
            };

            var result = Reconciliation.Run(Array.Empty<AccountStatement>(), receipts, new[] { depot });

            var holding = Assert.Single(result.Holdings);
            Assert.Equal(7m, holding.SharesFromReceipts);
            Assert.True(holding.Equal);
        }
    }
}
