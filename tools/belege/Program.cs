// belege: reads bank documents with the translated readers of Portfolio Performance.
//   belege text <file.pdf>                 text as the readers see it
//   belege read <file.pdf|file.txt>...     items and errors of every document
//   belege compare <file.pdf> <debug.txt>  our text against PP's "Debug: Text aus PDF extrahieren"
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
                Console.Write(PdfTextStripper.GetText(args[1]));
                return 0;
            case "read":
                int failed = 0;
                foreach (var f in args.Skip(1)) failed += Read(f) ? 0 : 1;
                return failed == 0 ? 0 : 1;
            case "compare":
                return Compare(args[1], args[2]);
            case "glyphs":
                foreach (var g in PdfTextStripper.Glyphs(args[1])) Console.WriteLine(g);
                return 0;
            default:
                Console.Error.WriteLine("unknown command " + args[0]);
                return 2;
        }
    }

    static string TextOf(string file) => file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfTextStripper.GetText(file) : File.ReadAllText(file);

    static bool Read(string file)
    {
        var text = TextOf(file);
        Console.WriteLine("== " + Path.GetFileName(file));
        // Like PP's import: every reader tries the document; the readers that find items count.
        var results = new System.Collections.Generic.List<(string Label, List<Extractor.Item> Items, List<Exception> Errors)>();
        foreach (AbstractPDFExtractor extractor in new AbstractPDFExtractor[] { new ConsorsbankPDFExtractor(new Client()), new DABPDFExtractor(new Client()) })
        {
            var errors = new ArrayList<Exception>();
            var items = extractor.extract(PDFInputFile.createTestCase(Path.GetFileName(file), text), errors);
            results.Add((extractor.getLabel(), items, errors));
        }
        var found = results.Where(r => !r.Items.isEmpty()).ToList();
        foreach (var r in found.Count > 0 ? found : results)
        {
            Console.WriteLine("   " + r.Label + ":");
            foreach (var item in r.Items) Console.WriteLine("     " + Describe(item));
            foreach (var e in r.Errors) Console.WriteLine("     ! " + e.Message.Split('\n')[0]);
        }
        if (found.Count == 0) Console.WriteLine("   kein Reader erkennt das Dokument");
        return found.Count > 0;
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
