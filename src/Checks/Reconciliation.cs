// SPDX-License-Identifier: EPL-1.0
// Holds the documents of one bank against each other. Every securities booking of a statement has a
// receipt of its own (settlement, credit note, tax notice); a booking without one names the receipt that
// is missing, a receipt without its booking the statement that is. The holdings of a depot statement are
// compared with the shares the receipts bought and sold up to its date.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfBelege.Extensions;
using PdfBelege.Import;

namespace PdfBelege.Checks
{
    /// <summary>A statement booking and the receipt that books the same money, if one was found.</summary>
    public sealed record BookingMatch(AccountStatement Statement, StatementBooking Booking, Receipt Receipt);

    /// <summary>A position of a depot statement and the shares the receipts give for it at the same date.</summary>
    public sealed record HoldingComparison(DepotStatement Statement, DepotPosition Position, decimal SharesFromReceipts, int ReceiptCount)
    {
        public bool Equal => ReceiptCount > 0 && SharesFromReceipts == Position.Quantity;
    }

    public sealed record ReconciliationResult(
        IReadOnlyList<BookingMatch> Bookings,
        IReadOnlyList<Receipt> ReceiptsWithoutBooking,
        IReadOnlyList<HoldingComparison> Holdings)
    {
        /// <summary>Securities bookings of the statements for which no receipt is there: these documents are missing.</summary>
        public IEnumerable<BookingMatch> MissingReceipts => Bookings.Where(b => b.Receipt == null);
    }

    public static class Reconciliation
    {
        /// <summary>Days a statement may book a receipt before or after its date (trade date against value date).</summary>
        public const int Days = 10;

        /// <summary>Statement bookings that a receipt of their own describes in detail.</summary>
        public static bool NeedsReceipt(StatementBooking b) =>
            b.Kind is StatementBookingKind.Securities or StatementBookingKind.Income or StatementBookingKind.Tax;

        public static ReconciliationResult Run(IEnumerable<AccountStatement> statements, IEnumerable<Receipt> receipts, IEnumerable<DepotStatement> depots)
        {
            var open = receipts.ToList();
            var all = open.ToList();
            var matches = new List<BookingMatch>();
            foreach (var statement in statements)
                foreach (var booking in statement.Bookings.Where(NeedsReceipt))
                {
                    // Same security, same money with the same sign, near in time; the nearest wins.
                    var receipt = open
                        .Where(r => r.Amount == booking.Amount && SameSecurity(r, booking.Wkn) && Near(r.Date, booking))
                        .OrderBy(r => Math.Min(Math.Abs((r.Date - booking.BookingDate).TotalDays), Math.Abs((r.Date - booking.ValueDate).TotalDays)))
                        .FirstOrDefault();
                    if (receipt != null)
                        open.Remove(receipt);
                    matches.Add(new BookingMatch(statement, booking, receipt));
                }

            // A receipt without its booking only tells something when a statement of that time exists.
            var covered = open.Where(r => r.Amount != 0 && statements.Any(s => s.Bookings.Count > 0
                && r.Date >= s.Bookings.Min(b => b.BookingDate).AddDays(-Days) && r.Date <= s.Date)).ToList();

            var holdings = new List<HoldingComparison>();
            foreach (var depot in depots)
                foreach (var position in depot.Positions)
                {
                    var trades = all.Where(r => SameSecurity(r, position.Wkn) && r.Date <= depot.Date
                        && r.Kind is ReceiptKind.Buy or ReceiptKind.Sell or ReceiptKind.DeliveryInbound or ReceiptKind.DeliveryOutbound).ToList();
                    decimal shares = trades.Sum(r => r.Kind is ReceiptKind.Buy or ReceiptKind.DeliveryInbound ? r.Shares : -r.Shares);
                    holdings.Add(new HoldingComparison(depot, position, shares, trades.Count));
                }
            return new ReconciliationResult(matches, covered, holdings);
        }

        /// <summary>A WKN of a statement names the security of a receipt by its WKN, or inside a German ISIN.</summary>
        static bool SameSecurity(Receipt r, string wkn)
        {
            if (wkn == null) return r.Wkn == null && r.Isin == null;
            if (string.Equals(r.Wkn, wkn, StringComparison.OrdinalIgnoreCase)) return true;
            return r.Isin != null && r.Isin.StartsWith("DE", StringComparison.Ordinal) && r.Isin.Length == 12 && r.Isin.Substring(5, 6) == wkn;
        }

        static bool Near(DateTime date, StatementBooking b) =>
            Math.Abs((date - b.BookingDate).TotalDays) <= Days || Math.Abs((date - b.ValueDate).TotalDays) <= Days;
    }
}
