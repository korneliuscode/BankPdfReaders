// SPDX-License-Identifier: EPL-1.0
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
    /// <summary>
    /// The PDFBox whose text is reproduced. Portfolio Performance reads with PDFBox 3 and, when none of
    /// its readers finds anything in that text, once more with PDFBox 1.8, against whose text most of
    /// its readers were written.
    /// </summary>
    public enum PdfBoxVersion
    {
        V3,
        V1_8,
    }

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

        public static string GetText(string path, int maxPages = int.MaxValue, PdfBoxVersion version = PdfBoxVersion.V3)
        {
            using var document = PdfDocument.Open(path);
            return GetText(document, maxPages, version);
        }

        /// <summary>The text of a document that is already open, so it can be read in both layouts without opening it twice.</summary>
        public static string GetText(PdfDocument document, int maxPages = int.MaxValue, PdfBoxVersion version = PdfBoxVersion.V3)
        {
            var sb = new StringBuilder();
            foreach (var page in document.GetPages().Take(maxPages))
                foreach (var line in Lines(document, page, version))
                    sb.Append(line).Append('\n');
            return Sanitize(sb);
        }

        /// <summary>
        /// The text in the layouts of PDFBox 3 and 1.8 at once: the document is opened and each page and its fonts
        /// are read once for both.
        /// </summary>
        public static (string Text, string LegacyText) GetTexts(string path)
        {
            using var document = PdfDocument.Open(path);
            var text = new StringBuilder();
            var legacy = new StringBuilder();
            foreach (var page in document.GetPages())
            {
                var metrics = FontMetrics.Of(document, page);
                foreach (var line in Lines(page, metrics, PdfBoxVersion.V3))
                    text.Append(line).Append('\n');
                foreach (var line in Lines(page, metrics, PdfBoxVersion.V1_8))
                    legacy.Append(line).Append('\n');
            }
            return (Sanitize(text), Sanitize(legacy));
        }

        static readonly System.Text.RegularExpressions.Regex HorizontalSpace = new(@"[\t  ᠎ -   　]");

        /// <summary>PP's PDFInputFile.sanitize: horizontal white space becomes a blank.</summary>
        static string Sanitize(StringBuilder sb) => HorizontalSpace.Replace(sb.ToString(), " ").Replace("\r", "");

        public static IEnumerable<string> Lines(PdfDocument document, Page page, PdfBoxVersion version = PdfBoxVersion.V3) =>
            Lines(page, FontMetrics.Of(document, page), version);

        static IEnumerable<string> Lines(Page page, FontMetrics metrics, PdfBoxVersion version)
        {
            var positions = Positions(page, metrics, version);
            if (positions.Count == 0)
                return Array.Empty<string>();
            positions = MergeSort(positions, Compare);
            // PDFBox 1.8 has no removeContainedSpaces (PDFBOX-5487 came with PDFBox 3).
            if (version == PdfBoxVersion.V3)
                RemoveContainedSpaces(positions);
            return WritePage(positions, version);
        }

        /// <summary>
        /// Every horizontal glyph before duplicates are dropped, in the fields PDFBox's TextPosition has
        /// (page, unicode, xDirAdj, yDirAdj, widthDirAdj, heightDir, widthOfSpace, font size, font), one
        /// tab-separated line each: what is compared glyph by glyph with PDFBox.
        /// </summary>
        public static IEnumerable<string> Glyphs(string path, PdfBoxVersion version = PdfBoxVersion.V3)
        {
            using var document = PdfDocument.Open(path);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var page in document.GetPages())
                foreach (var p in Positions(page, FontMetrics.Of(document, page), version, suppressDuplicates: false))
                    yield return string.Join("\t", page.Number.ToString(inv), p.Unicode.Replace('\t', ' '), p.X.ToString("0.0000", inv),
                        p.Y.ToString("0.0000", inv), p.Width.ToString("0.0000", inv), p.Height.ToString("0.0000", inv),
                        p.WidthOfSpace.ToString("0.0000", inv), p.FontSize.ToString("0.0000", inv), p.FontKey);
        }

        /// <summary>Glyphs in the order of the content stream, as the stream engine of PDFBox reports them.</summary>
        private static List<Position> Positions(Page page, FontMetrics metrics, PdfBoxVersion version, bool suppressDuplicates = true)
        {
            var result = new List<Position>();
            var seen = new Dictionary<string, List<(float X, float Y)>>();
            float pageHeight = (float)page.Height;
            // PDFBox 1.8: the height of a glyph is the largest glyph height so far in its text-showing operation.
            int sequence = int.MinValue;
            float maxHeightUnits = 0;
            foreach (var l in page.Letters)
            {
                if (string.IsNullOrEmpty(l.Value) || Math.Abs(l.EndBaseLine.Y - l.StartBaseLine.Y) >= 0.01)
                    continue; // horizontal text only
                float size = (float)(l.PointSize > 0 ? l.PointSize : l.FontSize);
                float width = (float)l.Width;
                var font = metrics.Get(l.FontName, l.Value, width, size);
                float spaceWidth = font.SpaceWidth * size;
                float height = font.Height * size;
                if (version == PdfBoxVersion.V1_8)
                {
                    // Standard fonts take the height of each glyph from their AFM metrics, the box PdfPig gives the glyph.
                    float units = font.Afm && size > 0 ? (float)l.GlyphRectangle.Height / size * 1000f : font.Height18 * 1000f;
                    if (l.TextSequence != sequence)
                    {
                        sequence = l.TextSequence;
                        maxHeightUnits = 0;
                    }
                    maxHeightUnits = Math.Max(maxHeightUnits, units);
                    height = maxHeightUnits / 1000f * size;
                }
                var p = new Position
                {
                    Unicode = l.Value,
                    X = (float)l.StartBaseLine.X,
                    Y = pageHeight - (float)l.StartBaseLine.Y,
                    Width = width,
                    Height = height,
                    WidthOfSpace = spaceWidth,
                    FontKey = l.FontName,
                    FontSize = size,
                };
                // PDFBox: suppressDuplicateOverlappingText drops a glyph drawn again at nearly the same place.
                float tolerance = width / p.Unicode.Length / 3f;
                if (!seen.TryGetValue(p.Unicode, out var places))
                    seen[p.Unicode] = places = new List<(float, float)>();
                if (suppressDuplicates && places.Any(q => q.X > p.X - tolerance && q.X < p.X + tolerance && q.Y > p.Y - tolerance && q.Y < p.Y + tolerance))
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
        private static List<string> WritePage(List<Position> positions, PdfBoxVersion version)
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
                        if (version == PdfBoxVersion.V1_8)
                            endOfLastTextX = Reset;
                        expectedStartOfNextWordX = Reset;
                        maxYForLine = Reset;
                        maxHeightForLine = -1;
                    }
                    if (expectedStartOfNextWordX != Reset && expectedStartOfNextWordX < positionX
                        && (line.Length == 0 || line[line.Length - 1] != ' ') && !lastPosition.Unicode.EndsWith(" "))
                        line.Append(' ');
                    // PDFBox 3 starts a fresh line height after a jump wider than a blank; PDFBox 1.8 does not.
                    if (version == PdfBoxVersion.V3 && Math.Abs(position.X - lastPosition.X) > wordSpacing + deltaSpace)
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
        /// Height and blank width of the fonts of a page and of its form XObjects, read from their
        /// dictionaries as PDFBox does. Height: half the font box, or the cap height when smaller, or
        /// half of ascent minus descent when the cap height is implausible; a box and cap height of
        /// zero give zero, as in PDFBox. A standard font without descriptor takes its AFM metrics.
        /// Blank: the width of code 32, else the average of the widths, else 0.8 of it, else one unit.
        /// Values are per point of font size. A page may hold the same font several times as subsets
        /// with different widths; the one whose widths fit the glyph is taken.
        /// </summary>
        private sealed class FontMetrics
        {
            /// <param name="Height">Height per point as PDFBox 3 computes it.</param>
            /// <param name="Height18">Height per point as PDFBox 1.8 computes it for fonts without AFM metrics.</param>
            /// <param name="Afm">A standard font: PDFBox 1.8 takes the height of each glyph from its AFM metrics.</param>
            public sealed record Font(float Height, float SpaceWidth, int FirstChar, float[] Widths, float Height18 = 0, bool Afm = false);

            private readonly Dictionary<string, List<Font>> fonts = new();

            // AFM metrics of the standard 14 fonts: (half the font box height, cap height, width of the blank), in 1/1000.
            private static readonly Dictionary<string, (float HalfBox, float Cap, float Space)> Standard = new()
            {
                ["Helvetica"] = (578f, 718, 278), ["Helvetica-Oblique"] = (578f, 718, 278),
                ["Helvetica-Bold"] = (595f, 718, 278), ["Helvetica-BoldOblique"] = (595f, 718, 278),
                ["Times-Roman"] = (558f, 662, 250), ["Times-Bold"] = (576.5f, 676, 250),
                ["Times-Italic"] = (550f, 653, 250), ["Times-BoldItalic"] = (569.5f, 669, 250),
                ["Courier"] = (527.5f, 562, 600), ["Courier-Oblique"] = (527.5f, 562, 600),
                ["Courier-Bold"] = (525.5f, 562, 600), ["Courier-BoldOblique"] = (525.5f, 562, 600),
                ["Symbol"] = (651.5f, 673, 250), ["ZapfDingbats"] = (481.5f, 0, 278),
            };

            private static readonly Font Fallback = new(0.578f, 0.278f, 0, null, 0.578f, false);

            public static FontMetrics Of(PdfDocument document, Page page)
            {
                var m = new FontMetrics();
                try
                {
                    m.Collect(document, Resolve(document, page.Dictionary.Data.GetValueOrDefault("Resources")) as DictionaryToken, 0);
                }
                catch (Exception)
                {
                    // Fonts the dictionaries do not describe get the fallback metrics.
                }
                return m;
            }

            private void Collect(PdfDocument document, DictionaryToken resources, int depth)
            {
                if (resources == null || depth > 5) return;
                if (Resolve(document, resources.Data.GetValueOrDefault("Font")) is DictionaryToken fontDict)
                    foreach (var entry in fontDict.Data.Values)
                    {
                        if (Resolve(document, entry) is not DictionaryToken font) continue;
                        string baseFont = (Resolve(document, font.Data.GetValueOrDefault("BaseFont")) as NameToken)?.Data;
                        if (baseFont == null) continue;
                        if (!fonts.TryGetValue(baseFont, out var list)) fonts[baseFont] = list = new List<Font>();
                        list.Add(Read(document, font, baseFont));
                    }
                if (Resolve(document, resources.Data.GetValueOrDefault("XObject")) is DictionaryToken xobjects)
                    foreach (var entry in xobjects.Data.Values)
                        if (Resolve(document, entry) is StreamToken form)
                            Collect(document, Resolve(document, form.StreamDictionary.Data.GetValueOrDefault("Resources")) as DictionaryToken, depth + 1);
            }

            /// <summary>The metrics of the font a glyph comes from: by name, and among subsets by the width of the glyph.</summary>
            public Font Get(string fontName, string unicode, float width, float size)
            {
                List<Font> list = null;
                if (fontName != null && !fonts.TryGetValue(fontName, out list))
                    list = fonts.FirstOrDefault(kv => fontName.EndsWith(kv.Key, StringComparison.Ordinal) || kv.Key.EndsWith(fontName, StringComparison.Ordinal)).Value;
                if (list == null || list.Count == 0) return Fallback;
                if (list.Count > 1 && unicode.Length == 1 && size > 0)
                {
                    int code = unicode[0];
                    foreach (var f in list)
                    {
                        int i = code - f.FirstChar;
                        if (f.Widths != null && i >= 0 && i < f.Widths.Length && Math.Abs(f.Widths[i] / 1000f * size - width) < 0.01f)
                            return f;
                    }
                }
                return list[0];
            }

            private static Font Read(PdfDocument document, DictionaryToken font, string baseFont)
            {
                string plainName = baseFont.Length > 7 && baseFont[6] == '+' ? baseFont.Substring(7) : baseFont;
                var descriptorSource = font;
                if (Resolve(document, font.Data.GetValueOrDefault("DescendantFonts")) is ArrayToken descendants && descendants.Data.Count > 0
                    && Resolve(document, descendants.Data[0]) is DictionaryToken descendant)
                    descriptorSource = descendant;
                var descriptor = Resolve(document, descriptorSource.Data.GetValueOrDefault("FontDescriptor")) as DictionaryToken;

                float glyphHeight;
                bool standard = Standard.TryGetValue(plainName, out var afm);
                if (descriptor == null)
                {
                    glyphHeight = standard ? afm.HalfBox : Fallback.Height * 1000;
                    if (standard && afm.Cap != 0 && afm.Cap < glyphHeight) glyphHeight = afm.Cap;
                }
                else
                {
                    glyphHeight = 0;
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

                int first = (int)Number(document, font.Data.GetValueOrDefault("FirstChar"));
                float[] widths = Resolve(document, font.Data.GetValueOrDefault("Widths")) is ArrayToken w
                    ? w.Data.Select(t => Number(document, t)).ToArray() : null;
                // Widths of a Type0 font: W and DW of its descendant, by CID (Identity encoding: code = CID).
                Dictionary<int, float> cidWidths = null;
                float defaultWidth = 1000;
                bool type0 = descriptorSource != font;
                if (type0)
                {
                    cidWidths = new Dictionary<int, float>();
                    if (Resolve(document, descriptorSource.Data.GetValueOrDefault("DW")) is NumericToken dw) defaultWidth = (float)dw.Double;
                    if (Resolve(document, descriptorSource.Data.GetValueOrDefault("W")) is ArrayToken wArray)
                    {
                        var items = wArray.Data.Select(t => Resolve(document, t)).ToList();
                        for (int i = 0; i < items.Count;)
                        {
                            int c1 = (int)Number(document, items[i]);
                            if (i + 1 < items.Count && items[i + 1] is ArrayToken list)
                            {
                                for (int k = 0; k < list.Data.Count; k++) cidWidths[c1 + k] = Number(document, list.Data[k]);
                                i += 2;
                            }
                            else if (i + 2 < items.Count)
                            {
                                int c2 = (int)Number(document, items[i + 1]);
                                float wv = Number(document, items[i + 2]);
                                for (int c = c1; c <= c2 && c - c1 < 65536; c++) cidWidths[c] = wv;
                                i += 3;
                            }
                            else break;
                        }
                    }
                }
                float WidthOf(int code)
                {
                    if (type0) return cidWidths.TryGetValue(code, out var cw) ? cw : defaultWidth;
                    int i = code - first;
                    return widths != null && i >= 0 && i < widths.Length ? widths[i] : 0;
                }
                // PDFont.getSpaceWidth: with a ToUnicode map the code mapped to a blank, otherwise code 32;
                // else the average width. LegacyPDFStreamEngine: else 0.8 of it, else one unit of text space.
                float space = -1;
                if (font.Data.ContainsKey("ToUnicode"))
                {
                    int code = SpaceMapping(document, font.Data.GetValueOrDefault("ToUnicode"));
                    if (code > -1) space = WidthOf(code);
                }
                else
                {
                    space = WidthOf(32);
                }
                if (space <= 0 && widths == null && !type0 && standard)
                    space = afm.Space;
                float average = type0
                    ? (cidWidths.Values.Any(x => x > 0) ? cidWidths.Values.Where(x => x > 0).Average() : defaultWidth)
                    : widths != null && widths.Any(x => x > 0) ? widths.Where(x => x > 0).Average() : 0;
                if (space <= 0)
                    space = average;
                if (space <= 0)
                    space = average * 0.8f;
                float spacePerPoint = space > 0 ? space / 1000f : 1f;

                // PDFBox 1.8: a standard font takes the height of each glyph from its AFM metrics. Otherwise a
                // CID font takes the mean of x-height and cap height, or either, or the ascent; a simple font half
                // its box, or the cap height, or the ascent, or the x-height above the descent.
                float height18 = 0;
                if (descriptor != null)
                {
                    float D(string key) => Number(document, descriptor.Data.GetValueOrDefault(key));
                    float xHeight = D("XHeight"), cap = D("CapHeight"), ascent18 = D("Ascent"), descent18 = D("Descent");
                    if (type0)
                    {
                        height18 = xHeight != 0 && cap != 0 ? (xHeight + cap) / 2 : xHeight != 0 ? xHeight : cap;
                        if (height18 == 0) height18 = ascent18;
                    }
                    else
                    {
                        if (Resolve(document, descriptor.Data.GetValueOrDefault("FontBBox")) is ArrayToken box && box.Data.Count == 4)
                            height18 = Math.Abs(Number(document, box.Data[3]) - Number(document, box.Data[1])) / 2;
                        if (height18 == 0) height18 = cap;
                        if (height18 == 0) height18 = ascent18;
                        if (height18 == 0 && xHeight > 0) height18 = xHeight - descent18;
                    }
                }
                else if (!standard)
                {
                    height18 = Fallback.Height18 * 1000;
                }
                return new Font(glyphHeight / 1000f, spacePerPoint, first, widths, height18 / 1000f, standard && !type0);
            }

            /// <summary>PDFBox CMap.getSpaceMapping: the code a ToUnicode map maps to a blank, or -1.</summary>
            private static int SpaceMapping(PdfDocument document, IToken toUnicode)
            {
                if (Resolve(document, toUnicode) is not StreamToken stream) return -1;
                string text;
                try { text = System.Text.Encoding.Latin1.GetString(stream.Decode(UglyToad.PdfPig.Filters.DefaultFilterProvider.Instance).ToArray()); }
                catch (Exception) { return -1; }
                int found = -1;
                static bool IsBlank(string t) => t.Trim('<', '>').Equals("0020", StringComparison.OrdinalIgnoreCase);
                static int Hex(string t) { var h = t.Trim('<', '>'); return h.Length == 0 ? 0 : Convert.ToInt32(h, 16); }
                foreach (System.Text.RegularExpressions.Match block in System.Text.RegularExpressions.Regex.Matches(text, @"beginbf(char|range)(.*?)endbf\1", System.Text.RegularExpressions.RegexOptions.Singleline))
                {
                    bool range = block.Groups[1].Value == "range";
                    var tokens = System.Text.RegularExpressions.Regex.Matches(block.Groups[2].Value, @"<[0-9A-Fa-f]*>|\[|\]").Select(m => m.Value).ToList();
                    for (int i = 0; i < tokens.Count;)
                    {
                        if (!range)
                        {
                            if (i + 1 >= tokens.Count) break;
                            if (IsBlank(tokens[i + 1])) found = Hex(tokens[i]);
                            i += 2;
                            continue;
                        }
                        if (i + 2 >= tokens.Count) break;
                        int lo = Hex(tokens[i]), hi = Hex(tokens[i + 1]);
                        if (tokens[i + 2] == "[")
                        {
                            int k = i + 3, c = lo;
                            for (; k < tokens.Count && tokens[k] != "]"; k++, c++)
                                if (IsBlank(tokens[k])) found = c;
                            i = k + 1;
                        }
                        else
                        {
                            string dst = tokens[i + 2].Trim('<', '>');
                            if (dst.Length == 4)
                            {
                                int d = Convert.ToInt32(dst, 16);
                                if (d <= 0x20 && 0x20 <= d + (hi - lo)) found = lo + (0x20 - d);
                            }
                            i += 3;
                        }
                    }
                }
                return found;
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
