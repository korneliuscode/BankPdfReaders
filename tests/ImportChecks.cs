// SPDX-License-Identifier: EPL-1.0
// Copyright (c) Andreas Buchen and the Portfolio Performance contributors; ported to C# by the BankPdfReaders contributors.
// Portfolio Performance's check that the currencies of an imported item fit together (EPL-1.0),
// ported by hand for the translated tests: CheckCurrenciesAction of name.abuchen.portfolio.datatransfer.actions.
using JavaShim;
using name.abuchen.portfolio.model;
using name.abuchen.portfolio.money;
using Status = name.abuchen.portfolio.datatransfer.ImportAction.Status;
using Unit = name.abuchen.portfolio.model.Transaction.Unit;

namespace name.abuchen.portfolio.datatransfer.actions
{
    public class CheckCurrenciesAction
    {
        private static readonly AccountTransaction.Type[] TransactionsWithoutUnits =
            { AccountTransaction.Type.BUY, AccountTransaction.Type.SELL, AccountTransaction.Type.TRANSFER_IN };

        public Status process(Security security) =>
            CurrencyUnit.getInstance(security.getCurrencyCode()) != null ? Status.OK_STATUS
                : new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckUnsupportedCurrency, security.getCurrencyCode()));

        public Status process(AccountTransaction transaction, Account account)
        {
            if (!account.getCurrencyCode().Equals(transaction.getCurrencyCode()))
                return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckTransactionCurrencyDoesNotMatchAccount,
                    transaction.getCurrencyCode(), account.getCurrencyCode()));
            if (transaction.getSecurity() != null)
            {
                if (System.Array.IndexOf(TransactionsWithoutUnits, transaction.getType()) >= 0)
                {
                    // Buy, sell and transfer keep their units in the portfolio transaction.
                    if (transaction.getUnits().findAny().isPresent())
                        return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckTransactionMustNotHaveGrossAmount, transaction.getType()));
                }
                else
                {
                    var status = CheckGrossValueAndUnitsAgainstSecurity(transaction);
                    if (status.getCode() != Status.Code.OK)
                        return status;
                }
            }
            return Status.OK_STATUS;
        }

        public Status process(PortfolioTransaction transaction, Portfolio portfolio)
        {
            if (transaction.getSecurity() == null)
                return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckMissingSecurity, transaction.getType().ToString()));
            var status = CheckGrossValueAndUnitsAgainstSecurity(transaction);
            if (status.getCode() != Status.Code.OK)
                return status;
            if (transaction.getType() == PortfolioTransaction.Type.DELIVERY_INBOUND || transaction.getType() == PortfolioTransaction.Type.BUY)
            {
                // Taxes and fees must not exceed the amount of the transaction.
                long taxAndFees = 0;
                foreach (var u in transaction.getUnits().filter(u => u.getType() == Unit.Type.TAX || u.getType() == Unit.Type.FEE))
                    taxAndFees += u.getAmount().getAmount();
                var fees = Money.of(transaction.getCurrencyCode(), taxAndFees);
                if (!transaction.getMonetaryAmount().isGreaterOrEqualTo(fees))
                    return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckTaxAndFeesTooHigh,
                        Values.Money.format(transaction.getMonetaryAmount()), Values.Money.format(fees)));
            }
            return Status.OK_STATUS;
        }

        public Status process(BuySellEntry entry, Account account, Portfolio portfolio)
        {
            var status = process(entry.getAccountTransaction(), account);
            return status.getCode() != Status.Code.OK ? status : process(entry.getPortfolioTransaction(), portfolio);
        }

        private static Status CheckGrossValueAndUnitsAgainstSecurity(Transaction transaction)
        {
            string securityCurrency = transaction.getSecurity().getCurrencyCode();
            if (securityCurrency == null)
                return new Status(Status.Code.ERROR, Messages.MsgCheckSecurityWithoutCurrency);
            var grossValue = transaction.getUnit(Unit.Type.GROSS_VALUE);
            if (transaction.getCurrencyCode().Equals(securityCurrency))
            {
                // The gross value unit must not be set, and no unit may carry foreign currency.
                if (grossValue.isPresent())
                    return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckGrossValueUnitNotValid,
                        grossValue.get().getForex() != null ? grossValue.get().getForex().getCurrencyCode() : "", securityCurrency));
                var unit = transaction.getUnits().filter(u => u.getForex() != null).findAny();
                if (unit.isPresent())
                    return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckUnitForexNotValid, Values.Money.format(unit.get().getForex())));
            }
            else
            {
                // The gross value must be set in the currency of the security, and so must every unit in foreign currency.
                if (!grossValue.isPresent())
                    return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckGrossValueUnitMissing, transaction.getCurrencyCode(), securityCurrency));
                string forex = grossValue.get().getForex()?.getCurrencyCode();
                if (securityCurrency != forex)
                    return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckGrossValueUnitForexMismatch, forex, securityCurrency));
                var unit = transaction.getUnits().filter(u => u.getForex() != null).filter(u => u.getForex().getCurrencyCode() != securityCurrency).findAny();
                if (unit.isPresent())
                    return new Status(Status.Code.ERROR, MessageFormat.format(Messages.MsgCheckUnitForexMismatch, Values.Money.format(unit.get().getForex()), securityCurrency));
            }
            return Status.OK_STATUS;
        }
    }
}

namespace JavaShim
{
    /// <summary>
    /// The names Portfolio Performance's crypto tests check the online quote feed by. The port has no online
    /// lookup, so a security never gets this feed and such checks fail by design.
    /// </summary>
    public static class CoinGeckoQuoteFeed
    {
        public const string ID = "COINGECKO";
        public const string COINGECKO_COIN_ID = "COINGECKOCOINID";
    }
}
