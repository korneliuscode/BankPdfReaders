// Reads many documents at once, as an import takes them: each is a statement of an account, a depot
// statement, a receipt that a reader of PP takes, or none of these. Each is checked on its own by the
// calculator, and then all of them against each other.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfBelege.Checks;
using PdfBelege.Extensions;
using PdfBelege.PdfText;

namespace PdfBelege.Import
{
    public enum DocumentKind
    {
        /// <summary>A statement of an account, read with all bookings.</summary>
        AccountStatement,
        /// <summary>A depot statement, read with all positions.</summary>
        DepotStatement,
        /// <summary>A receipt that a reader of PP took: settlement, credit note, tax notice, closing.</summary>
        Receipt,
        /// <summary>No reader knows the document: information, conditions, a document of another kind or bank.</summary>
        Unknown,
    }

    /// <summary>A document, what it is, what was read from it and the checks of the calculator.</summary>
    public sealed record ReadDocument(
        string Path,
        DocumentKind Kind,
        IReadOnlyList<Receipt> Receipts,
        AccountStatement Statement,
        DepotStatement Depot,
        IReadOnlyList<Check> Checks,
        string Reader)
    {
        public bool Passed => Checks.All(c => c.Passed);

        /// <summary>
        /// The number of the account or depot the document belongs to, digits only, as it prints it: the account
        /// of a statement, the depot of a depot statement or a receipt, the account of a receipt that names no
        /// depot, such as the closing of an account; empty when it names none.
        /// </summary>
        public string Account { get; init; } = "";

        /// <summary>Whether <see cref="Account"/> is the number of a depot.</summary>
        public bool IsDepot { get; init; }

        /// <summary>
        /// The account a receipt charges or credits ("zulasten", "zugunsten"), digits only, such as the
        /// settlement account of a depot; empty when it names none.
        /// </summary>
        public string SettlementAccount { get; init; } = "";

        /// <summary>The text of the document as PDFBox 3 extracts it, kept so it is not extracted again.</summary>
        public string Text { get; init; } = "";

        /// <summary>The text of the document as PDFBox 1.8 extracts it, kept so it is not extracted again.</summary>
        public string LegacyText { get; init; } = "";
    }

    public sealed record DocumentSetResult(IReadOnlyList<ReadDocument> Documents, ReconciliationResult Reconciliation);

    public static class DocumentSet
    {
        public static DocumentSetResult Read(IEnumerable<string> pdfPaths)
        {
            var documents = pdfPaths.Select(ReadOne).ToList();
            var reconciliation = Reconciliation.Run(
                documents.Where(d => d.Statement != null).Select(d => d.Statement),
                documents.SelectMany(d => d.Receipts),
                documents.Where(d => d.Depot != null).Select(d => d.Depot));
            return new DocumentSetResult(documents, reconciliation);
        }

        public static ReadDocument ReadOne(string path)
        {
            string legacyText = PdfTextStripper.GetText(path, int.MaxValue, PdfBoxVersion.V1_8);
            string text = PdfTextStripper.GetText(path, int.MaxValue, PdfBoxVersion.V3);
            return ReadTexts(path, legacyText, text) with { Text = text, LegacyText = legacyText };
        }

        static ReadDocument ReadTexts(string path, string legacyText, string text)
        {
            // Statements are read completely from the text of PDFBox 1.8, in which a booking keeps its kind in its line.
            var statement = ConsorsbankStatement.Read(legacyText);
            if (statement != null)
                return new ReadDocument(path, DocumentKind.AccountStatement, Array.Empty<Receipt>(), statement, null,
                    new[] { Calculator.StatementBalance(statement) }, "Kontoauszug") { Account = Digits(statement.AccountNumber) };

            var depot = ConsorsbankDepotStatement.Read(text);
            if (depot != null)
                return new ReadDocument(path, DocumentKind.DepotStatement, Array.Empty<Receipt>(), null, depot,
                    Calculator.DepotStatement(depot), "Depotauszug") { Account = Digits(depot.DepotNumber), IsDepot = true };

            // Notices of shares moved that no reader of PP takes.
            var deliveries = ConsorsbankDeliveries.Read(text);
            if (deliveries.Count > 0)
            {
                var printed = Calculator.NumbersIn(text);
                return new ReadDocument(path, DocumentKind.Receipt, deliveries, null, null,
                    deliveries.SelectMany(r => Calculator.Receipt(r, printed)).ToList(), "Consorsbank") { Account = DepotOf(text), IsDepot = true, SettlementAccount = SettlementOf(text) };
            }

            var result = PdfImport.ReadText(Path.GetFileName(path), text, PdfBoxVersion.V3);
            string readText = text;
            if (result.Reader == null)
            {
                result = PdfImport.ReadText(Path.GetFileName(path), legacyText, PdfBoxVersion.V1_8);
                readText = legacyText;
            }
            if (result.Reader == null)
                return new ReadDocument(path, DocumentKind.Unknown, Array.Empty<Receipt>(), null, null, Array.Empty<Check>(), null);

            var receipts = Receipts.WithCancellations(readText, Receipts.From(result));
            var numbers = Calculator.NumbersIn(readText);
            var checks = receipts.SelectMany(r => Calculator.Receipt(r, numbers)).ToList();
            var (account, isDepot) = AccountOf(readText);
            return new ReadDocument(path, DocumentKind.Receipt, receipts, null, null, checks, result.Reader.Label) { Account = account, IsDepot = isDepot, SettlementAccount = SettlementOf(readText) };
        }

        static readonly System.Text.RegularExpressions.Regex DepotNumber =
            new(@"Depot(?:nummer|-Nr\.|nr\.?)\s*:?\s*(\d[\d ]{5,})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex AccountNumber =
            new(@"Konto(?:nummer|-Nr\.|nr\.?)\s*:?\s*(\d[\d ]{5,})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The depot a receipt names, digits only; empty when it names none.</summary>
        static string DepotOf(string text) =>
            DepotNumber.Match(text) is { Success: true } m ? Digits(m.Groups[1].Value) : "";

        static readonly System.Text.RegularExpressions.Regex Charged =
            new(@"zu ?(?:gunsten|lasten)\b(?<rest>.*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex ChargedNumber =
            new(@"Konto-?Nr\.?\s*(?<nr>\d{3,}(?: \d{3}(?![\d.,]))*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex ChargedIban =
            new(@"IBAN\s*:?\s*(?<iban>DE\d{2}(?: ?\d){18})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// The account a receipt charges or credits, digits only: the number after "Konto-Nr." on a line of
        /// "zulasten" or "zugunsten", else the account number of the German IBAN there (its last ten digits); empty
        /// when no such line names one.
        /// </summary>
        public static string SettlementOf(string text)
        {
            foreach (string line in text.Split('\n'))
            {
                if (Charged.Match(line) is not { Success: true } charged)
                    continue;
                string rest = charged.Groups["rest"].Value;
                if (ChargedNumber.Match(rest) is { Success: true } number)
                    return Digits(number.Groups["nr"].Value);
                if (ChargedIban.Match(rest) is { Success: true } iban)
                {
                    return Digits(iban.Groups["iban"].Value)[^10..];
                }
            }
            return "";
        }

        /// <summary>
        /// The depot a receipt names, else the account it names, digits only; empty when it names neither.
        /// A settlement names the account it charges as well, so the depot comes first.
        /// </summary>
        public static (string Number, bool IsDepot) AccountOf(string text)
        {
            string depot = DepotOf(text);
            if (depot.Length > 0)
                return (depot, true);
            return AccountNumber.Match(text) is { Success: true } m ? (Digits(m.Groups[1].Value), false) : ("", false);
        }

        static string Digits(string text) => new((text ?? "").Where(char.IsDigit).ToArray());
    }
}
