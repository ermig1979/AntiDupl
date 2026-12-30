/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar.
*
* Permission is hereby granted, free of charge, to any person obtaining a copy 
* of this software and associated documentation files (the "Software"), to deal
* in the Software without restriction, including without limitation the rights
* to use, copy, modify, merge, publish, distribute, sublicense, and/or sell 
* copies of the Software, and to permit persons to whom the Software is 
* furnished to do so, subject to the following conditions:
*
* The above copyright notice and this permission notice shall be included in 
* all copies or substantial portions of the Software.
*
* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR 
* IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, 
* FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE 
* AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER 
* LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
* OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
* SOFTWARE.
*/
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Text;
using System.ComponentModel;

namespace AntiDupl.NET.WinForms
{
    public class DataGridViewDoubleTextBoxCell : DataGridViewTextBoxCell
    {
        const int PADDING = 3;
        const int SEPARATOR_WIDTH = 1;
        const int LEFT_INTEND = 3;
        const int TOP_INTEND = 2;
        const int RIGHT_INTEND = 3;

        private Color m_separatorColor = ThemeColors.CellSeparator;
        private Color m_markerColor = ThemeColors.Worse;

        public Color separatorColor { get { return m_separatorColor; } set { m_separatorColor = value; } }
        public Color markerColor { get { return m_markerColor; } set { m_markerColor = value; } }

        public enum MarkType
        {
            None,
            First,
            Second,
            Both
        }
        private MarkType m_markType = MarkType.None;
        public MarkType markType { get { return m_markType; } set { m_markType = value; } }

        /// <summary>Parts of each line in the marker colour, in place of markType.</summary>
        public CharacterRange[] firstMarks { get; set; }
        public CharacterRange[] secondMarks { get; set; }


        private Object m_first;
        private Object m_second;

        public DataGridViewDoubleTextBoxCell(Object first, Object second)
        {
            m_first = first;
            m_second = second;
        }

        override protected void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds,
          int rowIndex, DataGridViewElementStates cellState, Object value, Object formattedValue,
          string errorText, DataGridViewCellStyle cellStyle,
          DataGridViewAdvancedBorderStyle advancedBorderStyle, DataGridViewPaintParts paintParts)
        {
            base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState,
              value, formattedValue, errorText, cellStyle, advancedBorderStyle, paintParts);

            Color ordinaryColor, markColor, firstColor, secondColor;

            if ((cellState & DataGridViewElementStates.Selected) != 0)
            {
                ordinaryColor = cellStyle.SelectionForeColor;
                Color onSelection = ThemeColors.OnSelection(m_markerColor);
                markColor = onSelection.IsEmpty ? ordinaryColor : onSelection;
            }
            else
            {
                ordinaryColor = cellStyle.ForeColor;
                markColor = m_markerColor;
            }

            switch (m_markType)
            {
                case MarkType.None:
                    firstColor = ordinaryColor;
                    secondColor = ordinaryColor;
                    break;
                case MarkType.First:
                    firstColor = markColor;
                    secondColor = ordinaryColor;
                    break;
                case MarkType.Second:
                    firstColor = ordinaryColor;
                    secondColor = markColor;
                    break;
                case MarkType.Both:
                    // Für Both zeichnen wir mit Diff-Highlighting
                    firstColor = ordinaryColor;
                    secondColor = ordinaryColor;
                    break;
                default:
                    firstColor = ordinaryColor;
                    secondColor = ordinaryColor;
                    break;
            }

            Pen separatorPen = new Pen(m_separatorColor);
            int separatorX = (cellBounds.Top + cellBounds.Bottom) / 2;
            Rectangle firstBounds = new Rectangle(
              cellBounds.Left + LEFT_INTEND, cellBounds.Top + TOP_INTEND,
              cellBounds.Width - LEFT_INTEND - RIGHT_INTEND, cellBounds.Height / 2 - TOP_INTEND);

            Rectangle secondBounds = new Rectangle(
              cellBounds.Left + LEFT_INTEND, separatorX + SEPARATOR_WIDTH + TOP_INTEND,
              cellBounds.Width - LEFT_INTEND - RIGHT_INTEND, cellBounds.Height / 2 - TOP_INTEND);

            TextFormatFlags flags = TextFlags(cellStyle.Alignment);
            if (m_markType == MarkType.Both)
            {
                // Diff-Highlighting: nur unterschiedliche Teile rot markieren
                string first = m_first?.ToString() ?? "", second = m_second?.ToString() ?? "";
                DrawMarkedText(graphics, firstBounds, first, DiffMarks(first, second), cellStyle.Font, flags, ordinaryColor, markColor);
                DrawMarkedText(graphics, secondBounds, second, DiffMarks(second, first), cellStyle.Font, flags, ordinaryColor, markColor);
            }
            else if (firstMarks != null || secondMarks != null)
            {
                DrawMarkedText(graphics, firstBounds, m_first.ToString(), firstMarks, cellStyle.Font, flags, ordinaryColor, markColor);
                DrawMarkedText(graphics, secondBounds, m_second.ToString(), secondMarks, cellStyle.Font, flags, ordinaryColor, markColor);
            }
            else
            {
                TextRenderer.DrawText(graphics, m_first.ToString(), cellStyle.Font, firstBounds, firstColor, flags);
                TextRenderer.DrawText(graphics, m_second.ToString(), cellStyle.Font, secondBounds, secondColor, flags);
            };

            graphics.DrawLine(separatorPen, cellBounds.Left, separatorX, cellBounds.Right - 2, separatorX);

            if (GetPreferredSize(graphics, cellStyle, rowIndex, new Size(0, 0)).Width > cellBounds.Width)
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine(m_first.ToString());
                builder.Append(m_second.ToString());
                ToolTipText = builder.ToString();
            }
            else
            {
                ToolTipText = "";
            }
        }

        override protected Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle,
            int rowIndex, Size constraintSize)
        {
            Size preferedSize = new Size(0, 0), firstSize = new Size(0, 0), secondSize = new Size(0, 0);
            if (m_first != null)
            {
                firstSize.Height += cellStyle.Padding.Top;
                firstSize = MeasureTextSize(graphics, m_first.ToString(), cellStyle.Font,
                  TextFormatFlags.TextBoxControl | TextFormatFlags.HorizontalCenter);
                firstSize.Height += cellStyle.Padding.Bottom;
            }
            if (m_second != null)
            {
                secondSize.Height += cellStyle.Padding.Top;
                secondSize += MeasureTextSize(graphics, m_second.ToString(), cellStyle.Font,
                  TextFormatFlags.TextBoxControl | TextFormatFlags.HorizontalCenter);
                secondSize.Height += cellStyle.Padding.Bottom;
            }
            preferedSize.Height = firstSize.Height + secondSize.Height + SEPARATOR_WIDTH + 4 * PADDING;
            preferedSize.Width = firstSize.Width > secondSize.Width ? firstSize.Width : secondSize.Width + 2 * PADDING;
            return preferedSize;
        }

        // The text is drawn with GDI (TextRenderer), as the list's other
        // cells and its headers are. GDI+'s DrawString either blurs it (plain
        // anti-aliasing) or spaces its letters unevenly (grid-fitted), and a
        // TextRenderingHint set on the Graphics would also carry over to every
        // cell the list paints after this one.
        private static TextFormatFlags TextFlags(DataGridViewContentAlignment alignment)
        {
            TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            switch (alignment)
            {
                case DataGridViewContentAlignment.TopCenter:
                case DataGridViewContentAlignment.MiddleCenter:
                case DataGridViewContentAlignment.BottomCenter:
                case DataGridViewContentAlignment.NotSet:
                    flags |= TextFormatFlags.HorizontalCenter;
                    break;
                case DataGridViewContentAlignment.TopRight:
                case DataGridViewContentAlignment.MiddleRight:
                case DataGridViewContentAlignment.BottomRight:
                    flags |= TextFormatFlags.Right;
                    break;
            }
            switch (alignment)
            {
                case DataGridViewContentAlignment.TopLeft:
                case DataGridViewContentAlignment.TopCenter:
                case DataGridViewContentAlignment.TopRight:
                    break;
                case DataGridViewContentAlignment.BottomLeft:
                case DataGridViewContentAlignment.BottomCenter:
                case DataGridViewContentAlignment.BottomRight:
                    flags |= TextFormatFlags.Bottom;
                    break;
                default:
                    flags |= TextFormatFlags.VerticalCenter;
                    break;
            }
            return flags;
        }

        // The width of the text's first count characters, as GDI lays them out.
        private static int PrefixWidth(Graphics g, string text, int count, Font font)
        {
            if (count <= 0)
                return 0;
            return TextRenderer.MeasureText(g, text.Substring(0, Math.Min(count, text.Length)), font, Size.Empty,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        }

        // The same text drawn twice, each time clipped to its colour's parts,
        // so that it sits exactly where a plain line would.
        private static void DrawMarkedText(Graphics g, Rectangle bounds, string text, CharacterRange[] marks, Font font,
            TextFormatFlags flags, Color ordinaryColor, Color markColor)
        {
            if (marks == null || marks.Length == 0)
            {
                TextRenderer.DrawText(g, text, font, bounds, ordinaryColor, flags);
                return;
            }
            int width = PrefixWidth(g, text, text.Length, font);
            int left = bounds.Left;
            if (width < bounds.Width)
            {
                if ((flags & TextFormatFlags.HorizontalCenter) != 0)
                    left += (bounds.Width - width) / 2;
                else if ((flags & TextFormatFlags.Right) != 0)
                    left = bounds.Right - width;
            }
            // TextRenderer ignores the Graphics' clip unless told to keep it.
            flags |= TextFormatFlags.PreserveGraphicsClipping;
            using (Region marked = new Region())
            using (Region whole = g.Clip)
            {
                marked.MakeEmpty();
                foreach (CharacterRange range in marks)
                {
                    int x0 = left + PrefixWidth(g, text, range.First, font);
                    int x1 = left + PrefixWidth(g, text, range.First + range.Length, font);
                    marked.Union(new Rectangle(x0, bounds.Top, x1 - x0, bounds.Height));
                }
                g.ExcludeClip(marked);
                TextRenderer.DrawText(g, text, font, bounds, ordinaryColor, flags);
                g.Clip = whole;
                g.IntersectClip(marked);
                TextRenderer.DrawText(g, text, font, bounds, markColor, flags);
                g.Clip = whole;
            }
        }

        // The parts of text that differ from otherText (BuildDiffSegments).
        private static CharacterRange[] DiffMarks(string text, string otherText)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(otherText) || text == otherText)
                return null;
            List<CharacterRange> marks = new List<CharacterRange>();
            int start = 0;
            foreach (DiffSegment segment in BuildDiffSegments(text, otherText))
            {
                if (segment.IsDifferent && !string.IsNullOrEmpty(segment.Text))
                    marks.Add(new CharacterRange(start, segment.Text.Length));
                start += segment.Text?.Length ?? 0;
            }
            return marks.ToArray();
        }

        public struct DiffSegment
        {
            public string Text;
            public bool IsDifferent;

            public DiffSegment(string text, bool isDifferent)
            {
                Text = text;
                IsDifferent = isDifferent;
            }
        }

        static public List<DiffSegment> BuildDiffSegments(string text, string otherText)
        {
            var segments = new List<DiffSegment>();
            int i = 0, j = 0;

            while (i < text.Length || j < otherText.Length)
            {
                // Prüfe ob beide Strings an dieser Position gleich sind
                if (i < text.Length && j < otherText.Length && text[i] == otherText[j])
                {
                    // Gleiche Zeichen sammeln
                    int start = i;
                    while (i < text.Length && j < otherText.Length && text[i] == otherText[j])
                    {
                        i++;
                        j++;
                    }
                    segments.Add(new DiffSegment(text.Substring(start, i - start), false));
                }
                else
                {
                    // Unterschiedliche Zeichen sammeln
                    // Vorausschauen: wo synchronisieren sich die Strings wieder?
                    int startI = i;
                    int startJ = j;
                    
                    // Finde die nächste Position wo beide Strings wieder übereinstimmen
                    int syncPoint = -1;
                    for (int lookAhead = 1; lookAhead <= Math.Max(text.Length - i, otherText.Length - j); lookAhead++)
                    {
                        // Prüfe ob ab diesem Punkt mindestens 2 Zeichen übereinstimmen
                        for (int offsetI = 0; offsetI <= lookAhead && startI + offsetI < text.Length; offsetI++)
                        {
                            for (int offsetJ = 0; offsetJ <= lookAhead && startJ + offsetJ < otherText.Length; offsetJ++)
                            {
                                if (startI + offsetI < text.Length && startJ + offsetJ < otherText.Length)
                                {
                                    // Prüfe auf mindestens 2 übereinstimmende Zeichen
                                    int matchLen = 0;
                                    while (startI + offsetI + matchLen < text.Length && 
                                           startJ + offsetJ + matchLen < otherText.Length &&
                                           text[startI + offsetI + matchLen] == otherText[startJ + offsetJ + matchLen])
                                    {
                                        matchLen++;
                                    }
                                    
                                    if (matchLen >= 2)
                                    {
                                        i = startI + offsetI;
                                        j = startJ + offsetJ;
                                        syncPoint = i;
                                        goto FoundSync;
                                    }
                                }
                            }
                        }
                    }
                    
                    FoundSync:
                    
                    // Wenn kein Sync-Punkt gefunden, bis zum Ende markieren
                    if (syncPoint == -1)
                    {
                        i = text.Length;
                        j = otherText.Length;
                    }
                    
                    if (i > startI)
                        segments.Add(new DiffSegment(text.Substring(startI, i - startI), true));
                }
            }

            return segments;
        }
    }
}
