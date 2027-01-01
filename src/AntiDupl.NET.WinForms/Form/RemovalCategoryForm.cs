/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2023 Yermalayeu Ihar.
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
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Dialog to enter the name, the file name pattern and the case sensitivity of a
    /// custom removal category.
    ///
    /// It is opened by the "Remove smaller files of category..." item of the results
    /// context menu. The entered values are used only for the operation which is started
    /// right after the dialog is confirmed: they are not stored in the application
    /// settings, so they are not restored on the next invocation.
    ///
    /// The pattern is a .NET regular expression matched against the file name only. Since
    /// Regex.IsMatch is unanchored, a plain text pattern works as a substring ("contains")
    /// match: for example "img-" matches the file name "photo_img-001.jpg".
    /// </summary>
    public class RemovalCategoryForm : Form
    {
        private Label m_nameLabel;
        private TextBox m_nameTextBox;
        private Label m_patternLabel;
        private TextBox m_patternTextBox;
        private CheckBox m_ignoreCaseCheckBox;
        private Label m_hintLabel;
        private Button m_okButton;
        private Button m_cancelButton;

        private RemovalCategory m_category = null;

        /// <summary>
        /// The category which was created from the entered values. It is null until the
        /// dialog is confirmed with valid input.
        /// </summary>
        public RemovalCategory Category { get { return m_category; } }

        public RemovalCategoryForm()
        {
            InitializeComponents();
            UpdateStrings();
        }

        private void InitializeComponents()
        {
            ClientSize = new Size(460, 185);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;

            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 2, 5);
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(mainTableLayoutPanel);

            TableLayoutPanel fieldsTableLayoutPanel = InitFactory.Layout.Create(2, 4, 0);
            fieldsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            fieldsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainTableLayoutPanel.Controls.Add(fieldsTableLayoutPanel, 0, 0);

            m_nameLabel = InitFactory.Label.Create();
            m_nameLabel.Anchor = AnchorStyles.Left;
            fieldsTableLayoutPanel.Controls.Add(m_nameLabel, 0, 0);

            m_nameTextBox = new TextBox();
            m_nameTextBox.Dock = DockStyle.Fill;
            fieldsTableLayoutPanel.Controls.Add(m_nameTextBox, 1, 0);

            m_patternLabel = InitFactory.Label.Create();
            m_patternLabel.Anchor = AnchorStyles.Left;
            fieldsTableLayoutPanel.Controls.Add(m_patternLabel, 0, 1);

            m_patternTextBox = new TextBox();
            m_patternTextBox.Dock = DockStyle.Fill;
            fieldsTableLayoutPanel.Controls.Add(m_patternTextBox, 1, 1);

            m_ignoreCaseCheckBox = new CheckBox();
            m_ignoreCaseCheckBox.AutoSize = true;
            fieldsTableLayoutPanel.Controls.Add(m_ignoreCaseCheckBox, 1, 2);

            m_hintLabel = InitFactory.Label.Create();
            m_hintLabel.ForeColor = SystemColors.GrayText;
            m_hintLabel.MaximumSize = new Size(ClientSize.Width - 20, 0);
            fieldsTableLayoutPanel.Controls.Add(m_hintLabel, 0, 3);
            fieldsTableLayoutPanel.SetColumnSpan(m_hintLabel, 2);

            TableLayoutPanel buttonsTableLayoutPanel = InitFactory.Layout.Create(3, 1);
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            mainTableLayoutPanel.Controls.Add(buttonsTableLayoutPanel, 0, 1);

            m_okButton = new Button();
            m_okButton.Click += new System.EventHandler(OnOkButtonClick);
            buttonsTableLayoutPanel.Controls.Add(m_okButton, 1, 0);

            m_cancelButton = new Button();
            m_cancelButton.Click += new System.EventHandler(OnCancelButtonClick);
            buttonsTableLayoutPanel.Controls.Add(m_cancelButton, 2, 0);

            AcceptButton = m_okButton;
            CancelButton = m_cancelButton;
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            Text = s.RemovalCategoryForm_Text;

            m_okButton.Text = s.OkButton_Text;
            m_cancelButton.Text = s.CancelButton_Text;

            m_nameLabel.Text = s.RemovalCategoryForm_Name_Text;
            m_patternLabel.Text = s.RemovalCategoryForm_Pattern_Text;
            m_ignoreCaseCheckBox.Text = s.RemovalCategoryForm_IgnoreCase_Text;
            m_hintLabel.Text = s.RemovalCategoryForm_Hint_Text;
        }

        private void OnOkButtonClick(object sender, EventArgs e)
        {
            Strings s = Resources.Strings.Current;

            string name = m_nameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                ShowValidationError(s.RemovalCategoryForm_EmptyName_Text);
                m_nameTextBox.Focus();
                return;
            }

            string pattern = m_patternTextBox.Text;
            if (string.IsNullOrWhiteSpace(pattern))
            {
                ShowValidationError(s.RemovalCategoryForm_EmptyPattern_Text);
                m_patternTextBox.Focus();
                return;
            }

            RegexOptions options = RegexOptions.CultureInvariant;
            if (m_ignoreCaseCheckBox.Checked)
                options |= RegexOptions.IgnoreCase;

            RemovalCategory category;
            try
            {
                category = new RemovalCategory(name, pattern, options);
            }
            catch (ArgumentException exception)
            {
                // The RemovalCategory constructor compiles the pattern, so an invalid
                // regular expression is reported by the ArgumentException it throws.
                ShowValidationError(string.Format(s.RemovalCategoryForm_InvalidPattern_Text, exception.Message));
                m_patternTextBox.Focus();
                return;
            }

            m_category = category;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnCancelButtonClick(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void ShowValidationError(string message)
        {
            string title = Resources.Strings.Current.RemovalCategoryForm_Text;
            if (string.IsNullOrEmpty(title))
                title = "Removal category";
            MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}


