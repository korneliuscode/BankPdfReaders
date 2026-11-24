// SPDX-License-Identifier: EPL-1.0
// belege: reads bank documents with the translated readers of Portfolio Performance.
//   belege text <file.pdf>                 text as the readers see it
//   belege read <file.pdf|file.txt>...     items and errors of every document
//   belege compare <file.pdf> <debug.txt>  our text against PP's "Debug: Text aus PDF extrahieren"
//   belege statement <file.pdf|file.txt>    a statement of an account with all bookings and its balance check
//   belege check <files|folders>...       many documents at once: kind, checks, missing receipts, holdings
//   belege depot <file.pdf> [1.8]          a depot statement with its positions, number and total checked
//   belege mask <file.pdf> [1.8]           the text in its shape: general banking words stay, everything else becomes Xxxx and 9
//   belege glyphs <file.pdf>               every glyph with the fields of PDFBox's TextPosition
using System;
using System.IO;
using System.Linq;
using JavaShim;
using name.abuchen.portfolio.datatransfer;
using name.abuchen.portfolio.datatransfer.pdf;
using name.abuchen.portfolio.model;
using PdfBelege.PdfText;

static class Program
{
    static int Main(string[] args)
    {
        // Umlauts and bullets survive redirection into a file only in UTF-8.
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        if (args.Length < 2) { Console.Error.WriteLine("usage: belege text|read|compare <files>"); return 2; }
        switch (args[0])
        {
            case "text":
                Console.Write(PdfTextStripper.GetText(args[1], int.MaxValue, args.Length > 2 && args[2] == "1.8" ? PdfBoxVersion.V1_8 : PdfBoxVersion.V3));
                return 0;
            case "read":
                int failed = 0;
                foreach (var f in args.Skip(1)) failed += Read(f) ? 0 : 1;
                return failed == 0 ? 0 : 1;
            case "compare":
                return Compare(args[1], args[2]);
            case "statement":
                return Statement(args[1]);
            case "check":
                return CheckAll(args.Skip(1));
            case "depot":
                return Depot(args[1], args.Length > 2 && args[2] == "1.8" ? PdfBoxVersion.V1_8 : PdfBoxVersion.V3);
            case "mask":
                foreach (var line in PdfTextStripper.GetText(args[1], int.MaxValue, args.Length > 2 && args[2] == "1.8" ? PdfBoxVersion.V1_8 : PdfBoxVersion.V3).Split('\n'))
                    Console.WriteLine(Mask.Line(line));
                return 0;
            case "glyphs":
                foreach (var g in PdfTextStripper.Glyphs(args[1], args.Length > 2 && args[2] == "1.8" ? PdfBoxVersion.V1_8 : PdfBoxVersion.V3)) Console.WriteLine(g);
                return 0;
            default:
                Console.Error.WriteLine("unknown command " + args[0]);
                return 2;
        }
    }

    static string TextOf(string file) => file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfTextStripper.GetText(file) : File.ReadAllText(file);

    static bool Read(string file)
    {
        // Like PP's import: PDFBox 3 first, PDFBox 1.8 when no reader finds anything.
        var result = file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
            ? PdfBelege.Import.PdfImport.Read(file)
            : PdfBelege.Import.PdfImport.ReadText(Path.GetFileName(file), File.ReadAllText(file));
        Console.WriteLine("== " + result.Name + (result.Version == PdfBoxVersion.V1_8 ? " (Text von PDFBox 1.8)" : ""));
        var reader = result.Reader;
        foreach (var r in reader != null ? new[] { reader } : result.Results.ToArray())
        {
            Console.WriteLine("   " + r.Label + ":");
            foreach (var item in r.Items) Console.WriteLine("     " + Describe(item));
            foreach (var e in r.Errors) Console.WriteLine("     ! " + e.Message.Split('\n')[0]);
        }
        if (reader == null) Console.WriteLine("   kein Reader erkennt das Dokument");
        return reader != null;
    }

    /// <summary>A statement of an account read completely, with the check of its balance.</summary>
    static int Statement(string file)
    {
        var text = file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfTextStripper.GetText(file, int.MaxValue, PdfBoxVersion.V1_8) : File.ReadAllText(file);
        var statement = PdfBelege.Extensions.ConsorsbankStatement.Read(text);
        Console.WriteLine("== " + Path.GetFileName(file));
        if (statement == null) { Console.WriteLine("   kein Kontoauszug"); return 1; }
        Console.WriteLine($"   {statement.AccountType} {statement.AccountNumber} {statement.Currency}, Auszug {statement.Number} vom {statement.Date:dd.MM.yyyy}");
        Console.WriteLine($"   Saldo alt {statement.OpeningBalance:N2}, neu {statement.ClosingBalance:N2}");
        foreach (var b in statement.Bookings)
            Console.WriteLine($"     {b.BookingDate:dd.MM.yyyy} {b.ValueDate:dd.MM.yyyy} {b.Amount,12:N2} {b.Kind,-10} {b.Type}{(b.Wkn != null ? " WKN " + b.Wkn : "")}{(b.Trade != null ? " " + b.Trade : "")}");
        var check = PdfBelege.Checks.Calculator.StatementBalance(statement);
        Console.WriteLine($"   {(check.Passed ? "OK" : "FEHLER")}: {check.Name}" + (check.Passed ? "" : $" (Differenz {check.Difference:N2})"));
        return check.Passed ? 0 : 1;
    }

    /// <summary>A depot statement with its positions and the checks of number, total and each position.</summary>
    static int Depot(string file, PdfBoxVersion version)
    {
        var text = file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfTextStripper.GetText(file, int.MaxValue, version) : File.ReadAllText(file);
        var statement = PdfBelege.Extensions.ConsorsbankDepotStatement.Read(text);
        Console.WriteLine("== " + Path.GetFileName(file));
        if (statement == null) { Console.WriteLine("   kein Depotauszug"); return 1; }
        Console.WriteLine($"   Depot {statement.DepotNumber} per {statement.Date:dd.MM.yyyy}, {statement.Positions.Count} Positionen");
        foreach (var p in statement.Positions)
            Console.WriteLine($"     {(p.Nominal ? "NOM" : "ST")} {p.Quantity,14:N4} {p.Wkn} {p.Price,12:N4} {p.PriceCurrency} {p.Value,14:N2} {p.Name}");
        var checks = PdfBelege.Checks.Calculator.DepotStatement(statement);
        foreach (var c in checks)
            Console.WriteLine($"   {(c.Passed ? "OK" : "FEHLER")}: {c.Name}" + (c.Passed ? "" : $" (erwartet {c.Expected:N2}, gefunden {c.Actual:N2})"));
        return checks.All(c => c.Passed) ? 0 : 1;
    }

    /// <summary>
    /// Many documents at once, as an import takes them: what each is, the calculator's checks of each,
    /// the receipts that the statements need but that are missing, and the holdings against the trades.
    /// </summary>
    static int CheckAll(System.Collections.Generic.IEnumerable<string> inputs)
    {
        var files = inputs.SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*.pdf", SearchOption.AllDirectories) : new[] { p })
            .OrderBy(f => f, StringComparer.Ordinal).ToList();
        var set = PdfBelege.Import.DocumentSet.Read(files);
        int n = 0;
        foreach (var d in set.Documents)
        {
            n++;
            string what = d.Kind switch
            {
                PdfBelege.Import.DocumentKind.AccountStatement => $"Kontoauszug, {d.Statement.Bookings.Count} Buchungen",
                PdfBelege.Import.DocumentKind.DepotStatement => $"Depotauszug, {d.Depot.Positions.Count} Positionen",
                PdfBelege.Import.DocumentKind.Receipt => $"{d.Reader}: " + string.Join(", ", d.Receipts.Select(r => $"{r.Kind} {r.Date:dd.MM.yyyy} {r.Amount:N2} {r.Wkn ?? r.Isin}")),
                _ => "kein Beleg",
            };
            Console.WriteLine($"#{n} {Path.GetFileName(d.Path)}: {what}" + (d.Checks.Count == 0 ? "" : d.Passed ? " ✓" : " ✗ " + string.Join("; ", d.Checks.Where(c => !c.Passed).Select(c => c.Name))));
        }
        var r = set.Reconciliation;
        Console.WriteLine();
        Console.WriteLine($"Wertpapierbuchungen in den Kontoauszügen: {r.Bookings.Count}, mit Beleg {r.Bookings.Count(b => b.Receipt != null)}");
        foreach (var m in r.MissingReceipts)
            Console.WriteLine($"   Beleg fehlt: {m.Booking.Kind} {m.Booking.Trade} {m.Booking.BookingDate:dd.MM.yyyy} {m.Booking.Amount:N2} WKN {m.Booking.Wkn}");
        foreach (var rc in r.ReceiptsWithoutBooking)
            Console.WriteLine($"   nicht im Kontoauszug: {rc.Kind} {rc.Date:dd.MM.yyyy} {rc.Amount:N2} {rc.Wkn ?? rc.Isin}");
        foreach (var h in r.Holdings)
            Console.WriteLine($"   Bestand {h.Statement.Date:dd.MM.yyyy} WKN {h.Position.Wkn}: Depotauszug {h.Position.Quantity:N4}, aus {h.ReceiptCount} Belegen {h.SharesFromReceipts:N4}{(h.Equal ? " ✓" : "")}");
        return set.Documents.All(d => d.Passed) && !r.MissingReceipts.Any() ? 0 : 1;
    }

    static string Describe(Extractor.Item item)
    {
        var parts = new System.Collections.Generic.List<string> { item.GetType().Name.Replace("Item", ""), item.getTypeInformation() };
        if (item.getDate() != null) parts.Add(item.getDate().ToString());
        if (item.getAmount() != null) parts.Add(item.getAmount().ToString());
        if (item.getShares() != 0) parts.Add("Stück " + (item.getShares() / 1e8).ToString("0.########", System.Globalization.CultureInfo.InvariantCulture));
        var s = item.getSecurity();
        if (s != null) parts.Add($"{s.getName()} [{s.getIsin()} {s.getWkn()}]");
        if (item.getSubject() is name.abuchen.portfolio.model.Transaction tx)
        {
            var tax = tx.getUnitSum(name.abuchen.portfolio.model.Transaction.Unit.Type.TAX);
            var fee = tx.getUnitSum(name.abuchen.portfolio.model.Transaction.Unit.Type.FEE);
            if (!tax.isZero()) parts.Add("Steuern " + tax);
            if (!fee.isZero()) parts.Add("Gebühren " + fee);
        }
        if (item.getSubject() is BuySellEntry e)
        {
            var pt = e.getPortfolioTransaction();
            parts.Add("Steuern " + pt.getUnitSum(name.abuchen.portfolio.model.Transaction.Unit.Type.TAX) + ", Gebühren " + pt.getUnitSum(name.abuchen.portfolio.model.Transaction.Unit.Type.FEE));
        }
        if (item.isFailure()) parts.Add("FEHLER: " + item.getFailureMessage());
        if (item is Extractor.SkippedItem sk) parts.Add("übersprungen: " + sk.getSkipReason());
        if (item.getSubject()?.getNote() is string n && n.Length > 0) parts.Add("Notiz: " + n);
        return string.Join(" | ", parts.Where(p => !string.IsNullOrEmpty(p)));
    }

    /// <summary>
    /// Our text against PP's debug text (header lines up to the separator are ignored). Each line of PP's
    /// text is either found as it is, found apart from blanks, found with its text spread over other
    /// lines, or missing. A single line split differently would shift a comparison by position, so lines
    /// are looked up instead. The lines that differ are listed; the last line counts each kind.
    /// </summary>
    static int Compare(string pdf, string debugText)
    {
        static string Norm(string l) => System.Text.RegularExpressions.Regex.Replace(l.Normalize(System.Text.NormalizationForm.FormC), @"\s+", " ").Trim();
        var ours = PdfTextStripper.GetText(pdf).Split('\n').Select(Norm).Where(l => l.Length > 0).ToList();
        var theirs = File.ReadAllText(debugText).Replace("\r", "").Split('\n').ToList();
        int sep = theirs.FindIndex(l => l.Trim().StartsWith("-----"));
        if (sep >= 0) theirs = theirs.Skip(sep + 1).ToList();
        theirs = theirs.Select(Norm).Where(l => l.Length > 0 && l != "```").ToList();
        var exact = new HashSet<string>(ours);
        var withoutBlanks = new HashSet<string>(ours.Select(l => l.Replace(" ", "")));
        string all = string.Concat(ours.Select(l => l.Replace(" ", "")));
        int same = 0, blanks = 0, split = 0, other = 0;
        for (int i = 0; i < theirs.Count; i++)
        {
            var line = theirs[i];
            var compact = line.Replace(" ", "");
            if (exact.Contains(line)) { same++; continue; }
            string kind;
            if (withoutBlanks.Contains(compact)) { blanks++; kind = "Leerzeichen"; }
            else if (all.Contains(compact)) { split++; kind = "Aufteilung"; }
            else { other++; kind = "anders"; }
            Console.WriteLine($"{i + 1,4} {kind,-11} PDFBox: {line}");
        }
        Console.WriteLine($"PDFBox-Zeilen {theirs.Count}: gleich {same}, nur Leerzeichen {blanks}, anders aufgeteilt {split}, anders {other} (unsere Zeilen: {ours.Count})");
        return same == theirs.Count && ours.Count == theirs.Count ? 0 : 1;
    }
}
