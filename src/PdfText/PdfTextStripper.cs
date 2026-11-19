// Text of a PDF in the layout the readers of Portfolio Performance expect: the output of PDFBox's
// PDFTextStripper with sortByPosition = true. The rules for lines and word gaps follow PDFBox
// (Apache License 2.0): characters that overlap vertically form a line, ordered from left to right;
// a gap wider than the smaller of half a blank and 0.3 of the average character width inserts a blank.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace PdfBelege.PdfText
{
    public static class PdfTextStripper
    {
        /// <summary>Gap, relative to the width of a blank or an average character, that separates two words (PDFBox: spacingTolerance).</summary>
        private const double SpacingTolerance = 0.5;

        /// <summary>Gap relative to the average character width (PDFBox: averageCharTolerance).</summary>
        private const double AverageCharTolerance = 0.3;

        public static string GetText(string path, int maxPages = int.MaxValue)
        {
            using var document = PdfDocument.Open(path);
            var sb = new StringBuilder();
            foreach (var page in document.GetPages().Take(maxPages))
            {
                foreach (var line in Lines(page))
                    sb.Append(line).Append('\n');
            }
            return sb.ToString();
        }

        public static IEnumerable<string> Lines(Page page)
        {
            var letters = page.Letters.Where(l => l.Value.Length > 0 && Math.Abs(l.EndBaseLine.Y - l.StartBaseLine.Y) < 0.01).ToList(); // horizontal text only
            if (letters.Count == 0) yield break;

            // Lines: characters whose vertical extents overlap belong together (PDFBox: overlap of y and height).
            var sorted = letters.OrderByDescending(l => l.StartBaseLine.Y).ThenBy(l => l.StartBaseLine.X).ToList();
            var lines = new List<List<Letter>>();
            List<Letter> current = null;
            double lineY = 0, lineHeight = 0;
            foreach (var l in sorted)
            {
                double y = l.StartBaseLine.Y;
                double h = Height(l);
                if (current != null && Overlap(y, h, lineY, lineHeight))
                {
                    current.Add(l);
                    lineHeight = Math.Max(lineHeight, h);
                    continue;
                }
                current = new List<Letter> { l };
                lines.Add(current);
                lineY = y;
                lineHeight = h;
            }

            foreach (var line in lines)
                yield return Join(line.OrderBy(l => l.StartBaseLine.X).ToList());
        }

        private static double Height(Letter l)
        {
            var h = l.GlyphRectangle.Height;
            if (h <= 0) h = l.PointSize > 0 ? l.PointSize * 0.7 : l.FontSize * 0.7;
            return Math.Max(h, 1);
        }

        /// <summary>PDFBox: two positions are on one line when the distance of their baselines is less than half the smaller height... </summary>
        private static bool Overlap(double y1, double h1, double y2, double h2)
            => WithinTolerance(y1, y2, 0.1) || (y2 <= y1 && y2 >= y1 - h1) || (y1 <= y2 && y1 >= y2 - h2);

        private static bool WithinTolerance(double a, double b, double tol) => Math.Abs(a - b) <= tol;

        private static string Join(List<Letter> line)
        {
            var sb = new StringBuilder();
            Letter previous = null;
            double previousAverageCharWidth = -1;
            double lastSpaceWidth = -1;
            foreach (var l in line)
            {
                double charWidth = l.Value.Length > 0 ? l.Width / l.Value.Length : l.Width;
                // PDFBox: the expected width of a blank is the mean of this and the previous blank width,
                // the average character width a running mean of the previous and this character.
                double averageCharWidth = previousAverageCharWidth < 0 ? charWidth : (previousAverageCharWidth + charWidth) / 2;
                double spaceWidth = l.Value == " " && l.Width > 0 ? l.Width : averageCharWidth;
                if (previous != null)
                {
                    double deltaSpace = (lastSpaceWidth < 0 ? spaceWidth : (spaceWidth + lastSpaceWidth) / 2) * SpacingTolerance;
                    double deltaCharWidth = averageCharWidth * AverageCharTolerance;
                    double gap = l.StartBaseLine.X - previous.EndBaseLine.X;
                    bool lastIsSpace = sb.Length > 0 && sb[sb.Length - 1] == ' ';
                    // A blank goes in when the gap exceeds the smaller of both estimates.
                    if (!lastIsSpace && l.Value != " " && gap > Math.Min(deltaSpace, deltaCharWidth))
                        sb.Append(' ');
                }
                if (!(l.Value == " " && sb.Length > 0 && sb[sb.Length - 1] == ' '))
                    sb.Append(l.Value);
                if (l.Value != " ") previousAverageCharWidth = averageCharWidth;
                lastSpaceWidth = spaceWidth;
                previous = l;
            }
            return sb.ToString().TrimEnd();
        }
    }
}
