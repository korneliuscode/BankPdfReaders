// Text of a PDF in the layout the readers of Portfolio Performance expect: the output of PDFBox's
// PDFTextStripper with sortByPosition = true, followed by PP's sanitizing. The steps follow PDFBox 3
// (Apache License 2.0): LegacyPDFStreamEngine gives every glyph the height of its font and the width
// of a blank in it, processTextPosition drops glyphs drawn twice at the same place, writePage sorts
// the glyphs of a page with TextPositionComparator, removes blanks inside the previous glyph and then
// walks them: a glyph that does not overlap the current line starts a new one, a gap wider than the
// smaller of half a blank and 0.3 of the average character width inserts a blank.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Tokens;

namespace PdfBelege.PdfText
{
    public static class PdfTextStripper
    {
        /// <summary>PDFBox: spacingTolerance.</summary>
        private const float SpacingTolerance = 0.5f;

        /// <summary>PDFBox: averageCharTolerance.</summary>
        private const float AverageCharTolerance = 0.3f;

        /// <summary>A glyph as PDFBox sees it: coordinates with the origin at the top left of the page.</summary>
        private sealed class Position
        {
            public string Unicode;
            public float X, Y, Width, Height, WidthOfSpace;
            public string FontKey;
            public float FontSize;

            public bool CompletelyContains(Position other)
            {
                float left = X, right = X + Width, top = Y - Height, bottom = Y;
                float oLeft = other.X, oRight = other.X + other.Width, oTop = other.Y - other.Height, oBottom = other.Y;
                return left <= oLeft && right >= oRight && top <= oTop && bottom >= oBottom;
            }
        }

        public static string GetText(string path, int maxPages = int.MaxValue)
        {
            using var document = PdfDocument.Open(path);
            var sb = new StringBuilder();
            foreach (var page in document.GetPages().Take(maxPages))
                foreach (var line in Lines(document, page))
                    sb.Append(line).Append('\n');
            // PP's PDFInputFile.sanitize: horizontal white space becomes a blank.
            return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"[\t  ᠎ -   　]", " ").Replace("\r", "");
        }

        public static IEnumerable<string> Lines(PdfDocument document, Page page)
        {
            var metrics = FontMetrics.Of(document, page);
            var positions = Positions(page, metrics);
            if (positions.Count == 0)
                return Array.Empty<string>();
            positions = MergeSort(positions, Compare);
            RemoveContainedSpaces(positions);
            return WritePage(positions);
        }

        /// <summary>Glyphs in the order of the content stream, as LegacyPDFStreamEngine reports them.</summary>
        private static List<Position> Positions(Page page, FontMetrics metrics)
        {
            var result = new List<Position>();
            var seen = new Dictionary<string, List<(float X, float Y)>>();
            float pageHeight = (float)page.Height;
            foreach (var l in page.Letters)
            {
                if (string.IsNullOrEmpty(l.Value) || Math.Abs(l.EndBaseLine.Y - l.StartBaseLine.Y) >= 0.01)
                    continue; // horizontal text only
                float size = (float)(l.PointSize > 0 ? l.PointSize : l.FontSize);
                var font = metrics.Get(l.FontName);
                float width = (float)l.Width;
                float spaceWidth = font.SpaceWidth > 0 ? font.SpaceWidth * size
                    : metrics.AverageWidth(l.FontName) * 0.8f;
                if (spaceWidth <= 0)
                    spaceWidth = 1;
                var p = new Position
                {
                    Unicode = l.Value,
                    X = (float)l.StartBaseLine.X,
                    Y = pageHeight - (float)l.StartBaseLine.Y,
                    Width = width,
                    Height = font.Height * size,
                    WidthOfSpace = spaceWidth,
                    FontKey = l.FontName,
                    FontSize = size,
                };
                // PDFBox: suppressDuplicateOverlappingText drops a glyph drawn again at nearly the same place.
                float tolerance = width / p.Unicode.Length / 3f;
                if (!seen.TryGetValue(p.Unicode, out var places))
                    seen[p.Unicode] = places = new List<(float, float)>();
                if (places.Any(q => q.X > p.X - tolerance && q.X < p.X + tolerance && q.Y > p.Y - tolerance && q.Y < p.Y + tolerance))
                    continue;
                places.Add((p.X, p.Y));
                result.Add(p);
            }
            return result;
        }

        /// <summary>PDFBox: TextPositionComparator (not transitive, hence a merge sort as PDFBox falls back to).</summary>
        private static int Compare(Position pos1, Position pos2)
        {
            float x1 = pos1.X, x2 = pos2.X;
            float pos1YBottom = pos1.Y, pos2YBottom = pos2.Y;
            float pos1YTop = pos1YBottom - pos1.Height, pos2YTop = pos2YBottom - pos2.Height;
            float yDifference = Math.Abs(pos1YBottom - pos2YBottom);
            if (yDifference < .1f || pos2YBottom >= pos1YTop && pos2YBottom <= pos1YBottom || pos1YBottom >= pos2YTop && pos1YBottom <= pos2YBottom)
                return x1.CompareTo(x2);
            return pos1YBottom < pos2YBottom ? -1 : 1;
        }

        /// <summary>PDFBox: IterativeMergeSort, a stable bottom-up merge sort.</summary>
        private static List<Position> MergeSort(List<Position> list, Comparison<Position> cmp)
        {
            var a = list.ToArray();
            var b = new Position[a.Length];
            for (int width = 1; width < a.Length; width *= 2)
            {
                for (int lo = 0; lo < a.Length; lo += 2 * width)
                {
                    int mid = Math.Min(lo + width, a.Length), hi = Math.Min(lo + 2 * width, a.Length);
                    int i = lo, j = mid, k = lo;
                    while (i < mid && j < hi)
                        b[k++] = cmp(a[j], a[i]) < 0 ? a[j++] : a[i++];
                    while (i < mid) b[k++] = a[i++];
                    while (j < hi) b[k++] = a[j++];
                }
                (a, b) = (b, a);
            }
            return a.ToList();
        }

        /// <summary>PDFBox 5487: a blank that lies completely inside the previous glyph is dropped.</summary>
        private static void RemoveContainedSpaces(List<Position> list)
        {
            if (list.Count == 0) return;
            var previous = list[0];
            for (int i = 1; i < list.Count; i++)
            {
                if (list[i].Unicode == " " && previous.CompletelyContains(list[i]))
                {
                    list.RemoveAt(i);
                    i--;
                }
                else
                {
                    previous = list[i];
                }
            }
        }

        private static bool Within(float a, float b, float tol) => Math.Abs(a - b) < tol;

        /// <summary>PDFBox: overlap of a glyph with the current line.</summary>
        private static bool Overlap(float y1, float height1, float y2, float height2)
            => Within(y1, y2, .1f) || y2 <= y1 && y2 >= y1 - height1 || y1 <= y2 && y1 >= y2 - height2;

        /// <summary>PDFBox: writePage for one article, without paragraph markers (they write nothing by default).</summary>
        private static List<string> WritePage(List<Position> positions)
        {
            var lines = new List<string>();
            var line = new StringBuilder();
            const float Reset = -float.MaxValue;
            float maxYForLine = Reset, maxHeightForLine = -1, endOfLastTextX = Reset;
            float lastWordSpacing = -1, previousAveCharWidth = -1;
            Position lastPosition = null;
            foreach (var position in positions)
            {
                if (lastPosition != null && (position.FontKey != lastPosition.FontKey || position.FontSize != lastPosition.FontSize))
                    previousAveCharWidth = -1;
                float positionX = position.X, positionY = position.Y, positionWidth = position.Width, positionHeight = position.Height;
                int wordCharCount = 1;
                float wordSpacing = position.WidthOfSpace;
                float deltaSpace = wordSpacing == 0 || float.IsNaN(wordSpacing) ? float.MaxValue
                    : lastWordSpacing < 0 ? wordSpacing * SpacingTolerance
                    : (wordSpacing + lastWordSpacing) / 2f * SpacingTolerance;
                float averageCharWidth = previousAveCharWidth < 0 ? positionWidth / wordCharCount
                    : (previousAveCharWidth + positionWidth / wordCharCount) / 2f;
                float deltaCharWidth = averageCharWidth * AverageCharTolerance;
                float expectedStartOfNextWordX = Reset;
                if (endOfLastTextX != Reset)
                    expectedStartOfNextWordX = endOfLastTextX + Math.Min(deltaSpace, deltaCharWidth);
                if (lastPosition != null)
                {
                    if (!Overlap(positionY, positionHeight, maxYForLine, maxHeightForLine))
                    {
                        lines.Add(line.ToString());
                        line.Clear();
                        expectedStartOfNextWordX = Reset;
                        maxYForLine = Reset;
                        maxHeightForLine = -1;
                    }
                    if (expectedStartOfNextWordX != Reset && expectedStartOfNextWordX < positionX
                        && (line.Length == 0 || line[line.Length - 1] != ' ') && !lastPosition.Unicode.EndsWith(" "))
                        line.Append(' ');
                    if (Math.Abs(position.X - lastPosition.X) > wordSpacing + deltaSpace)
                    {
                        maxYForLine = Reset;
                        maxHeightForLine = -1;
                    }
                }
                if (positionY >= maxYForLine)
                    maxYForLine = positionY;
                endOfLastTextX = positionX + positionWidth;
                line.Append(position.Unicode);
                maxHeightForLine = Math.Max(maxHeightForLine, positionHeight);
                lastPosition = position;
                lastWordSpacing = wordSpacing;
                previousAveCharWidth = averageCharWidth;
            }
            if (line.Length > 0)
                lines.Add(line.ToString());
            return lines;
        }

        /// <summary>
        /// Height and blank width of the fonts of a page, read from their dictionaries as PDFBox does:
        /// half the font box, or the cap height when smaller, or half of ascent minus descent when the
        /// cap height is implausible; the blank is the width of code 32. Values are per point of font size.
        /// </summary>
        private sealed class FontMetrics
        {
            public sealed record Font(float Height, float SpaceWidth);

            private readonly Dictionary<string, Font> fonts = new();
            private readonly Dictionary<string, (double Sum, int Count)> widths = new();

            // Helvetica's metrics (AFM): what PDFBox uses for a standard font without descriptor.
            private static readonly Font Fallback = new(0.578f, 0.278f);

            public static FontMetrics Of(PdfDocument document, Page page)
            {
                var m = new FontMetrics();
                foreach (var l in page.Letters)
                {
                    var key = l.FontName ?? "";
                    m.widths.TryGetValue(key, out var w);
                    double size = l.PointSize > 0 ? l.PointSize : l.FontSize;
                    if (l.Value != " " && size > 0) m.widths[key] = (w.Sum + l.Width, w.Count + 1);
                }
                try
                {
                    if (Resolve(document, page.Dictionary.Data.GetValueOrDefault("Resources")) is DictionaryToken resources
                        && Resolve(document, resources.Data.GetValueOrDefault("Font")) is DictionaryToken fontDict)
                    {
                        foreach (var entry in fontDict.Data.Values)
                        {
                            if (Resolve(document, entry) is not DictionaryToken font) continue;
                            string baseFont = (Resolve(document, font.Data.GetValueOrDefault("BaseFont")) as NameToken)?.Data;
                            if (baseFont == null) continue;
                            m.fonts[baseFont] = Read(document, font);
                        }
                    }
                }
                catch (Exception)
                {
                    // Fonts the dictionaries do not describe get the fallback metrics.
                }
                return m;
            }

            public Font Get(string fontName)
            {
                if (fontName != null)
                {
                    if (fonts.TryGetValue(fontName, out var f)) return f;
                    var match = fonts.FirstOrDefault(kv => fontName.EndsWith(kv.Key, StringComparison.Ordinal) || kv.Key.EndsWith(fontName, StringComparison.Ordinal));
                    if (match.Value != null) return match.Value;
                }
                return Fallback;
            }

            public float AverageWidth(string fontName)
                => widths.TryGetValue(fontName ?? "", out var w) && w.Count > 0 ? (float)(w.Sum / w.Count) : 0;

            private static Font Read(PdfDocument document, DictionaryToken font)
            {
                var descriptorSource = font;
                if (Resolve(document, font.Data.GetValueOrDefault("DescendantFonts")) is ArrayToken descendants && descendants.Data.Count > 0
                    && Resolve(document, descendants.Data[0]) is DictionaryToken descendant)
                    descriptorSource = descendant;
                float glyphHeight = 0;
                if (Resolve(document, descriptorSource.Data.GetValueOrDefault("FontDescriptor")) is DictionaryToken descriptor)
                {
                    if (Resolve(document, descriptor.Data.GetValueOrDefault("FontBBox")) is ArrayToken bbox && bbox.Data.Count == 4)
                    {
                        float lly = Number(document, bbox.Data[1]), ury = Number(document, bbox.Data[3]);
                        if (lly < short.MinValue) lly = -(lly + 65536);
                        glyphHeight = (ury - lly) / 2;
                    }
                    float capHeight = Number(document, descriptor.Data.GetValueOrDefault("CapHeight"));
                    if (capHeight != 0 && (capHeight < glyphHeight || glyphHeight == 0))
                        glyphHeight = capHeight;
                    float ascent = Number(document, descriptor.Data.GetValueOrDefault("Ascent"));
                    float descent = Number(document, descriptor.Data.GetValueOrDefault("Descent"));
                    if (capHeight > ascent && ascent > 0 && descent < 0 && ((ascent - descent) / 2 < glyphHeight || glyphHeight == 0))
                        glyphHeight = (ascent - descent) / 2;
                }
                float space = 0;
                if (Resolve(document, font.Data.GetValueOrDefault("Widths")) is ArrayToken w)
                {
                    int first = (int)Number(document, font.Data.GetValueOrDefault("FirstChar"));
                    int index = 32 - first;
                    if (index >= 0 && index < w.Data.Count)
                        space = Number(document, w.Data[index]);
                }
                return new Font(glyphHeight > 0 ? glyphHeight / 1000f : Fallback.Height, space / 1000f);
            }

            private static IToken Resolve(PdfDocument document, IToken token)
            {
                for (int i = 0; i < 10 && token is IndirectReferenceToken r; i++)
                    token = document.Structure.GetObject(r.Data).Data;
                return token;
            }

            private static float Number(PdfDocument document, IToken token)
                => Resolve(document, token) is NumericToken n ? (float)n.Double : 0;
        }
    }
}
