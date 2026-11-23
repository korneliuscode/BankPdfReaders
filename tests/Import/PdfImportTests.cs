// SPDX-License-Identifier: EPL-1.0
// The reader list written with the translation and the text of a PDF in both layouts.
using System;
using System.IO;
using System.Linq;
using name.abuchen.portfolio.datatransfer.pdf;
using PdfBelege.Import;
using PdfBelege.PdfText;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace PdfBelege.Tests.Import
{
    public sealed class PdfImportTests
    {
        [Fact]
        public void EveryTranslatedReader_IsTried()
        {
            var listed = PdfImport.Readers().Select(r => r.GetType()).ToHashSet();
            var translated = typeof(AbstractPDFExtractor).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(AbstractPDFExtractor).IsAssignableFrom(t)
                    && t.Namespace == typeof(AbstractPDFExtractor).Namespace)
                .ToList();
            Assert.NotEmpty(translated);
            Assert.Empty(translated.Where(t => !listed.Contains(t)).Select(t => t.Name));
        }

        [Fact]
        public void BothLayoutsAtOnce_AreTheLayoutsOneByOne()
        {
            var builder = new PdfDocumentBuilder();
            var font = builder.AddStandard14Font(Standard14Font.Helvetica);
            var page = builder.AddPage(PageSize.A4);
            page.AddText("Wertpapier Abrechnung Kauf", 12, new UglyToad.PdfPig.Core.PdfPoint(50, 750), font);
            page.AddText("Stueck 10 ISIN DE0005140008", 10, new UglyToad.PdfPig.Core.PdfPoint(50, 720), font);
            page.AddText("Betrag EUR 1.234,56", 10, new UglyToad.PdfPig.Core.PdfPoint(300, 720), font);
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf");
            File.WriteAllBytes(path, builder.Build());
            try
            {
                var (text, legacy) = PdfTextStripper.GetTexts(path);
                Assert.Contains("1.234,56", text);
                Assert.Equal(PdfTextStripper.GetText(path, int.MaxValue, PdfBoxVersion.V3), text);
                Assert.Equal(PdfTextStripper.GetText(path, int.MaxValue, PdfBoxVersion.V1_8), legacy);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
