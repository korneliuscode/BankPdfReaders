// belege: reads bank documents with the translated readers of Portfolio Performance.
//   belege text <file.pdf>                 text as the readers see it
//   belege read <file.pdf|file.txt>...     items and errors of every document
//   belege compare <file.pdf> <debug.txt>  our text against PP's "Debug: Text aus PDF extrahieren"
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

    /// <summary>Line by line comparison of our text with PP's debug text (header lines up to the separator are ignored).</summary>
    static int Compare(string pdf, string debugText)
    {
        var ours = PdfTextStripper.GetText(pdf).Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
        var theirs = File.ReadAllText(debugText).Replace("\r", "").Split('\n').ToList();
        int sep = theirs.FindIndex(l => l.Trim().StartsWith("-----"));
        if (sep >= 0) theirs = theirs.Skip(sep + 1).ToList();
        theirs = theirs.Select(l => l.TrimEnd()).Where(l => l.Length > 0 && l.Trim() != "```").ToList();
        int diffs = 0;
        for (int i = 0; i < Math.Max(ours.Count, theirs.Count); i++)
        {
            var a = i < ours.Count ? ours[i] : "<fehlt>";
            var b = i < theirs.Count ? theirs[i] : "<fehlt>";
            if (a == b) continue;
            diffs++;
            Console.WriteLine($"{i + 1,4} unser: {a}");
            Console.WriteLine($"{i + 1,4} PDFBox: {b}");
        }
        Console.WriteLine(diffs == 0 ? "gleich" : diffs + " abweichende Zeilen von " + Math.Max(ours.Count, theirs.Count));
        return diffs == 0 ? 0 : 1;
    }
}
