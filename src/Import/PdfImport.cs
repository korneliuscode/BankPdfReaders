// SPDX-License-Identifier: EPL-1.0
// Reads a document as Portfolio Performance's PDFImportAssistant does: the readers try the text of
// PDFBox 3 in turn and the first that finds items takes the document; when none finds anything, the
// readers try the text of PDFBox 1.8 once more, against which most of them were written.
using System;
using System.IO;
using System.Linq;
using JavaShim;
using name.abuchen.portfolio.datatransfer;
using name.abuchen.portfolio.datatransfer.pdf;
using name.abuchen.portfolio.model;
using PdfBelege.PdfText;

namespace PdfBelege.Import
{
    /// <summary>What one reader made of a document: its items and the errors it reported.</summary>
    public sealed record ReaderResult(string Label, List<Extractor.Item> Items, List<Exception> Errors);

    /// <summary>
    /// A document and the readers that tried it. <see cref="Version"/> is the PDFBox whose text the reader
    /// that took the document read, or null when no reader found anything.
    /// </summary>
    public sealed record DocumentResult(string Name, PdfBoxVersion? Version, System.Collections.Generic.IReadOnlyList<ReaderResult> Results)
    {
        /// <summary>The reader that took the document, if any.</summary>
        public ReaderResult Reader => Results.FirstOrDefault(r => !r.Items.isEmpty());
    }

    public static class PdfImport
    {
        /// <summary>
        /// The readers this package holds, in the order PP's PDFImportAssistant tries them; the list is
        /// written with the translation (Generated/Readers.g.cs).
        /// </summary>
        public static AbstractPDFExtractor[] Readers() => ReaderList.All(new Client());

        // The readers build their document types and patterns in their constructors, so each thread keeps one set,
        // as PP's import keeps its readers for all files. A reader clears its context for every document it parses,
        // but is not safe to share between threads.
        static readonly System.Threading.ThreadLocal<AbstractPDFExtractor[]> Shared = new(Readers);

        /// <summary>Reads a PDF with the text of PDFBox 3, and with that of PDFBox 1.8 when no reader finds anything.</summary>
        public static DocumentResult Read(string pdfPath)
        {
            string name = Path.GetFileName(pdfPath);
            using var document = UglyToad.PdfPig.PdfDocument.Open(pdfPath);
            var first = ReadText(name, PdfTextStripper.GetText(document, int.MaxValue, PdfBoxVersion.V3), PdfBoxVersion.V3);
            if (first.Reader != null)
                return first;
            var legacy = ReadText(name, PdfTextStripper.GetText(document, int.MaxValue, PdfBoxVersion.V1_8), PdfBoxVersion.V1_8);
            return legacy.Reader != null ? legacy : first;
        }

        /// <summary>Reads text that is already extracted, such as a test text of PP or its debug text.</summary>
        public static DocumentResult ReadText(string name, string text, PdfBoxVersion version = PdfBoxVersion.V3)
        {
            var results = new System.Collections.Generic.List<ReaderResult>();
            foreach (var reader in Shared.Value)
            {
                var errors = new ArrayList<Exception>();
                var items = reader.extract(PDFInputFile.createTestCase(name, text), errors);
                results.Add(new ReaderResult(reader.getLabel(), items, errors));
                // PP: the first reader that finds items takes the document.
                if (!items.isEmpty())
                    break;
            }
            return new DocumentResult(name, results.Any(r => !r.Items.isEmpty()) ? version : null, results);
        }
    }
}
