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
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// A small box at the cursor for a column's exact width. The column
    /// follows the box while its value changes (typed, by the arrows, the
    /// arrow keys or the mouse wheel); Enter or a click elsewhere keeps the
    /// width, Esc puts the old one back.
    /// </summary>
    public class ColumnWidthDropDown : ToolStripDropDown
    {
        // DataGridViewColumn.Width's own upper bound.
        private const int WIDTH_MAX = 65536;

        private readonly DataGridViewColumn m_column;
        private readonly int m_oldWidth;
        private readonly NumericUpDown m_numericUpDown;
        private bool m_cancelled = false;

        public ColumnWidthDropDown(DataGridViewColumn column)
        {
            m_column = column;
            m_oldWidth = column.Width;
            ThemedToolStripRenderer.Set(this);
            Padding = new Padding(2);

            TableLayoutPanel panel = new TableLayoutPanel();
            panel.ColumnCount = 2;
            panel.RowCount = 1;
            panel.AutoSize = true;
            panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            panel.Margin = Padding.Empty;
            panel.BackColor = Color.Transparent;

            Label label = new Label();
            label.Text = Resources.Strings.Current.ResultsListView_ColumnWidth_Text;
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            label.ForeColor = ThemeColors.Text;
            label.Margin = new Padding(3, 0, 3, 0);
            panel.Controls.Add(label, 0, 0);

            m_numericUpDown = new PixelUpDown();
            m_numericUpDown.Minimum = Math.Max(1, column.MinimumWidth);
            m_numericUpDown.Maximum = WIDTH_MAX;
            m_numericUpDown.Value = Math.Max(m_numericUpDown.Minimum, Math.Min(WIDTH_MAX, column.Width));
            // Four digits of text, plus the arrows and the border.
            m_numericUpDown.Width = TextRenderer.MeasureText("0000", m_numericUpDown.Font).Width +
                SystemInformation.VerticalScrollBarWidth + 2 * SystemInformation.Border3DSize.Width;
            m_numericUpDown.Margin = new Padding(0, 1, 1, 1);
            m_numericUpDown.ValueChanged += new EventHandler(OnValueChanged);
            // NumericUpDown takes a typed number only on Enter or on losing
            // the focus; the column follows each digit as it is typed.
            m_numericUpDown.TextChanged += new EventHandler(OnTextChanged);
            panel.Controls.Add(m_numericUpDown, 1, 0);

            ToolStripControlHost host = new ToolStripControlHost(panel);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = true;
            Items.Add(host);
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            m_numericUpDown.Focus();
            m_numericUpDown.Select(0, m_numericUpDown.Text.Length);
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                m_cancelled = true;
                Close(ToolStripDropDownCloseReason.Keyboard);
                return true;
            }
            if (keyData == Keys.Enter)
            {
                Close(ToolStripDropDownCloseReason.Keyboard);
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
        {
            base.OnClosed(e);
            if (m_cancelled)
                m_column.Width = m_oldWidth;
        }

        private void OnValueChanged(object sender, EventArgs e)
        {
            Apply((int)m_numericUpDown.Value);
        }

        private void OnTextChanged(object sender, EventArgs e)
        {
            int width;
            if (int.TryParse(m_numericUpDown.Text, out width))
                Apply(width);
        }

        private void Apply(int width)
        {
            if (!m_cancelled && width >= m_numericUpDown.Minimum && width <= WIDTH_MAX && width != m_column.Width)
                m_column.Width = width;
        }

        /// <summary>
        /// One pixel per notch of the wheel: NumericUpDown steps by the
        /// system's lines per notch (three by default), too coarse to set
        /// a width by eye.
        /// </summary>
        private class PixelUpDown : NumericUpDown
        {
            private const int WHEEL_DELTA = 120;
            private int m_wheelDelta = 0;

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                HandledMouseEventArgs handled = e as HandledMouseEventArgs;
                if (handled != null)
                    handled.Handled = true;
                // A fine-grained wheel sends fractions of a notch.
                m_wheelDelta += e.Delta;
                for (; m_wheelDelta >= WHEEL_DELTA; m_wheelDelta -= WHEEL_DELTA)
                    UpButton();
                for (; m_wheelDelta <= -WHEEL_DELTA; m_wheelDelta += WHEEL_DELTA)
                    DownButton();
            }
        }
    }
}
