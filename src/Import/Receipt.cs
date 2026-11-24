// SPDX-License-Identifier: EPL-1.0
// A receipt in neutral form, as an application books it: what happened, when, with which security,
// and the money it moved on the account. It is built from the items of Portfolio Performance's readers,
// so that nothing outside this package depends on PP's model.
using System;
using System.Collections.Generic;
using System.Linq;
using name.abuchen.portfolio.datatransfer;
using name.abuchen.portfolio.model;

namespace PdfBelege.Import
{
    /// <summary>What a receipt does to the depot and to the account.</summary>
    public enum ReceiptKind
    {
        Buy,
        Sell,
        Dividend,
        Interest,
        Tax,
        TaxRefund,
        Fee,
        FeeRefund,
        Deposit,
        Removal,
        DeliveryInbound,
        DeliveryOutbound,
        Other,
    }

    /// <summary>
    /// One booking a receipt carries. <see cref="Amount"/> is the money on the account with its sign:
    /// positive is a credit. <see cref="GrossValue"/> is the value before fees and taxes (the market value of
    /// a trade, the gross of an income), <see cref="Forex"/> the gross in the currency of the security with its
    /// exchange rate, when the receipt is in another currency.
    /// </summary>
    public sealed record Receipt(
        ReceiptKind Kind,
        DateTime Date,
        decimal Amount,
        string Currency,
        decimal Shares,
        string Wkn,
        string Isin,
        string Name,
        decimal Fees,
        decimal Taxes,
        decimal GrossValue,
        decimal? ForexGross,
        string ForexCurrency,
        decimal? ExchangeRate,
        string Note)
    {
        /// <summary>
        /// Whether the receipt cancels a purchase or sale of before (Storno): its amounts are those of the
        /// trade turned round, the money and the shares go back.
        /// </summary>
        public bool Cancellation { get; init; }

        /// <summary>Whether the receipt settles anew a purchase or sale whose first settlement was cancelled (Neuabrechnung).</summary>
        public bool NewSettlement { get; init; }
    }

    public static class Receipts
    {
        static readonly System.Text.RegularExpressions.Regex StornoWord = new(@"\bStorno\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex NewSettlementWord = new(@"Neuabr", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        /// <summary>The notice both documents of a correction carry, the cancellation and the new settlement.</summary>
        static readonly System.Text.RegularExpressions.Regex CorrectionNotice = new(@"Storno\s*/\s*Neuabr", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// The trade of a settlement that cancels a purchase or sale (Storno), which PP reads as the trade
        /// itself, and the trade of the new settlement after it (Neuabrechnung). The document holds one trade;
        /// a line of it that names the new settlement makes it one, else a line that names the cancellation
        /// makes it a cancellation; the notice both carry ("Storno/Neuabrechnung") names neither. The amounts
        /// of a cancellation turn round and it is marked as <see cref="Receipt.Cancellation"/>, a new settlement
        /// as <see cref="Receipt.NewSettlement"/>. A report of many trades, in which one line may tell of a
        /// cancellation, and any other receipt stay as they are.
        /// </summary>
        public static IReadOnlyList<Receipt> WithCancellations(string text, IReadOnlyList<Receipt> receipts)
        {
            if (receipts.Count(r => r.Kind is ReceiptKind.Buy or ReceiptKind.Sell) != 1)
                return receipts;
            var lines = text.Split('\n').Where(l => !CorrectionNotice.IsMatch(l)).ToList();
            bool newSettlement = lines.Any(l => NewSettlementWord.IsMatch(l));
            bool cancels = !newSettlement && lines.Any(l => StornoWord.IsMatch(l));
            if (!newSettlement && !cancels)
                return receipts;
            return receipts.Select(r => r.Kind is not (ReceiptKind.Buy or ReceiptKind.Sell) ? r
                : newSettlement ? r with { NewSettlement = true }
                : r with
                {
                    Amount = -r.Amount,
                    GrossValue = -r.GrossValue,
                    Fees = -r.Fees,
                    Taxes = -r.Taxes,
                    ForexGross = -r.ForexGross,
                    Cancellation = true,
                }).ToList();
        }

        const decimal AmountFactor = 100m;
        const decimal ShareFactor = 100_000_000m;

        /// <summary>
        /// The bookings of a document that a reader took; the securities it only names are left out. A delivery
        /// that PP reads but does not import, such as an exchange of a fund merger or a transfer between depots,
        /// is kept as a delivery when it has its date, shares and security: an application can book it, PP
        /// only lacks the transaction type for it. A cancellation of an income (STORNO), which PP reads but does
        /// not import, is kept as the income with every amount turned round: the money the bank took back.
        /// </summary>
        public static IReadOnlyList<Receipt> From(DocumentResult document)
        {
            var reader = document.Reader;
            if (reader == null)
                return Array.Empty<Receipt>();
            var list = new List<Receipt>();
            foreach (var item in reader.Items)
            {
                if (item is Extractor.SkippedItem)
                    continue;
                if (item.isFailure() && IsCancelledIncome(item))
                {
                    var income = FromAccount((AccountTransaction)item.getSubject());
                    list.Add(income with
                    {
                        Amount = -income.Amount,
                        GrossValue = -income.GrossValue,
                        Fees = -income.Fees,
                        Taxes = -income.Taxes,
                        ForexGross = -income.ForexGross,
                    });
                    continue;
                }
                if (item.isFailure() && !IsReadDelivery(item.getSubject()))
                    continue;
                switch (item.getSubject())
                {
                    case BuySellEntry entry:
                        list.Add(FromTrade(entry));
                        break;
                    case AccountTransaction at:
                        list.Add(FromAccount(at));
                        break;
                    case PortfolioTransaction pt:
                        list.Add(FromPortfolio(pt));
                        break;
                }
            }
            return list;
        }

        static bool IsCancelledIncome(Extractor.Item item) =>
            item.getFailureMessage() == name.abuchen.portfolio.Messages.MsgErrorTransactionOrderCancellationUnsupported
            && item.getSubject() is AccountTransaction at
            && at.getType() is AccountTransaction.Type.DIVIDENDS or AccountTransaction.Type.INTEREST
            && at.getDateTime() != null;

        static bool IsReadDelivery(object subject) =>
            subject is PortfolioTransaction pt
            && pt.getType() is PortfolioTransaction.Type.DELIVERY_INBOUND or PortfolioTransaction.Type.DELIVERY_OUTBOUND
            && pt.getDateTime() != null && pt.getShares() > 0 && pt.getSecurity() != null;

        static Receipt FromTrade(BuySellEntry entry)
        {
            var pt = entry.getPortfolioTransaction();
            bool buy = pt.getType().isPurchase();
            decimal amount = Amount(pt.getAmount());
            return Build(pt, buy ? ReceiptKind.Buy : ReceiptKind.Sell, buy ? -amount : amount, pt.getGrossValue().getAmount());
        }

        static Receipt FromAccount(AccountTransaction at)
        {
            var kind = at.getType() switch
            {
                AccountTransaction.Type.DIVIDENDS => ReceiptKind.Dividend,
                AccountTransaction.Type.INTEREST => ReceiptKind.Interest,
                AccountTransaction.Type.INTEREST_CHARGE => ReceiptKind.Interest,
                AccountTransaction.Type.TAXES => ReceiptKind.Tax,
                AccountTransaction.Type.TAX_REFUND => ReceiptKind.TaxRefund,
                AccountTransaction.Type.FEES => ReceiptKind.Fee,
                AccountTransaction.Type.FEES_REFUND => ReceiptKind.FeeRefund,
                AccountTransaction.Type.DEPOSIT => ReceiptKind.Deposit,
                AccountTransaction.Type.REMOVAL => ReceiptKind.Removal,
                _ => ReceiptKind.Other,
            };
            decimal amount = Amount(at.getAmount());
            return Build(at, kind, at.getType().isCredit() ? amount : -amount, at.getGrossValue().getAmount());
        }

        static Receipt FromPortfolio(PortfolioTransaction pt)
        {
            var kind = pt.getType() == PortfolioTransaction.Type.DELIVERY_INBOUND || pt.getType() == PortfolioTransaction.Type.TRANSFER_IN
                ? ReceiptKind.DeliveryInbound : ReceiptKind.DeliveryOutbound;
            // A delivery moves no money; its amount is the value of the shares.
            return Build(pt, kind, 0m, pt.getGrossValue().getAmount());
        }

        static Receipt Build(Transaction t, ReceiptKind kind, decimal signedAmount, long gross)
        {
            var security = t.getSecurity();
            var forexUnit = t.getUnit(Transaction.Unit.Type.GROSS_VALUE);
            decimal? forexGross = null, rate = null;
            string forexCurrency = null;
            if (forexUnit.isPresent())
            {
                var u = forexUnit.get();
                if (u.getForex() != null)
                {
                    forexGross = Amount(u.getForex().getAmount());
                    forexCurrency = u.getForex().getCurrencyCode();
                }
                rate = u.getExchangeRate()?.Value;
            }
            return new Receipt(
                kind,
                t.getDateTime().Value.Date,
                signedAmount,
                t.getCurrencyCode(),
                t.getShares() / ShareFactor,
                security?.getWkn(),
                security?.getIsin(),
                security?.getName(),
                Amount(t.getUnitSum(Transaction.Unit.Type.FEE).getAmount()),
                Amount(t.getUnitSum(Transaction.Unit.Type.TAX).getAmount()),
                Amount(gross),
                forexGross,
                forexCurrency,
                rate,
                t.getNote());
        }

        static decimal Amount(long value) => value / AmountFactor;
    }
}
