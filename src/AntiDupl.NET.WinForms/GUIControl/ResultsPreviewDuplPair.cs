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
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Панель которая включает в себя две панели с просмотра изображений и панель инструментов для работы с дубликатами изображений.
    /// </summary>
    public class ResultsPreviewDuplPair : ResultsPreviewBase
    {
        private ImagePreviewPanel m_firstImagePreviewPanel;
        private ImagePreviewPanel m_secondImagePreviewPanel;
        private AnimationClock m_animationClock = new AnimationClock();
        private ToolStripButton m_deleteFirstButton;
        private ToolStripButton m_deleteSecondButton;
        private ToolStripButton m_renameFirstToSecondButton;
        private ToolStripButton m_renameSecondToFirstButton;
        private ToolStripButton m_deleteBothButton;
        private ToolStripButton m_mistakeButton;
        private ToolStripButton m_openBothFoldersButton;
        private ToolStripButton m_openBothImagesButton;
        private ToolStripButton m_openExternDiffImagesButton;
        private ToolStripButton m_openExternDiffImages2Button;

        private struct RectanglesWithSimilarity
        {
            public Rectangle rectangle;
            public float similarity;

            public RectanglesWithSimilarity(Rectangle rectangle, float similarity)
            {
                this.rectangle = rectangle;
                this.similarity = similarity;
            }
        }

        public ResultsPreviewDuplPair(CoreLib core, Options options, CoreOptions coreOptions, ResultsListView resultsListView)
            : base(core, options, coreOptions, resultsListView)
        {
            InitializeComponents();
            UpdateStrings();
            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
            OnOptionsChanged();
            m_options.OnChange += new Options.ChangeHandler(OnOptionsChanged);
            m_options.resultsOptions.OnHighlightDifferenceChange += new ResultsOptions.HighlightDifferenceChangeHandler(OnHighlightDifferenceChange);
        }

        private void InitializeComponents()
        {
            m_firstImagePreviewPanel = new ImagePreviewPanel(m_core, m_options, m_resultsListView, ImagePreviewPanel.Position.Top);
            m_secondImagePreviewPanel = new ImagePreviewPanel(m_core, m_options, m_resultsListView, ImagePreviewPanel.Position.Bottom);
            m_firstImagePreviewPanel.SetAnimationClock(m_animationClock);
            m_secondImagePreviewPanel.SetAnimationClock(m_animationClock);

            m_deleteFirstButton = InitFactory.ToolButton.Create("DeleteFirstVerticalButton", CoreDll.LocalActionType.DeleteFirst, OnButtonClicked);
            m_deleteSecondButton = InitFactory.ToolButton.Create("DeleteSecondVerticalButton", CoreDll.LocalActionType.DeleteSecond, OnButtonClicked);
            m_deleteBothButton = InitFactory.ToolButton.Create("DeleteBothVerticalButton", CoreDll.LocalActionType.DeleteBoth, OnButtonClicked);
            m_renameFirstToSecondButton = InitFactory.ToolButton.Create("RenameFirstToSecondVerticalButton", CoreDll.LocalActionType.RenameFirstToSecond, OnButtonClicked);
            m_renameSecondToFirstButton = InitFactory.ToolButton.Create("RenameSecondToFirstVerticalButton", CoreDll.LocalActionType.RenameSecondToFirst, OnButtonClicked);
            m_mistakeButton = InitFactory.ToolButton.Create("MistakeButton", CoreDll.LocalActionType.Mistake, OnButtonClicked);
            m_openBothFoldersButton = InitFactory.ToolButton.Create("OpenBothFoldersButton.png", null, OnOpenBothFoldersButtonClicked);
            m_openBothImagesButton = InitFactory.ToolButton.Create("OpenBothImagesButton.png", null, OnOpenBothImagesButtonClicked);
            m_openExternDiffImagesButton = InitFactory.ToolButton.Create("OpenExternDiffImagesButton.png", null, OnOpenExternDiffImagesClicked);
            m_openExternDiffImages2Button = InitFactory.ToolButton.Create("OpenExternDiffImages2Button.png", null, OnOpenExternDiffImages2Clicked);

            /* m_difrentNumericUpDown = new System.Windows.Forms.NumericUpDown();
            m_difrentNumericUpDown.Size = new System.Drawing.Size(62, 17);
            m_difrentNumericUpDown.Location = new System.Drawing.Point(102, 0);
            m_difrentNumericUpDown.Margin = new Padding(0);
            m_difrentNumericUpDown.DecimalPlaces = 2;
            m_difrentNumericUpDown.Increment = new decimal(new int[] { 1, 0, 0, 65536 });
            m_difrentNumericUpDown.Minimum = new decimal(new int[] { 0, 0, 0, 0 });
            m_difrentNumericUpDown.Value = new decimal(m_options.resultsOptions.DiffrentThreshold);
            m_difrentNumericUpDown.ValueChanged += new System.EventHandler(m_difrentNumericUpDown_ValueChanged);

            m_checkBoxDiffrent = new System.Windows.Forms.CheckBox();
            m_checkBoxDiffrent.AutoSize = true;
            //this.checkBox1.Location = new System.Drawing.Point(321, 459);
            //this.checkBox1.Name = "checkBox1";
            m_checkBoxDiffrent.Size = new System.Drawing.Size(80, 17);
            //this.checkBox1.TabIndex = 6;
            m_checkBoxDiffrent.Text = "Highlight";
            m_checkBoxDiffrent.UseVisualStyleBackColor = true;
            m_checkBoxDiffrent.Checked = m_options.resultsOptions.HighlightDiffrent; //TODO
            m_checkBoxDiffrent.CheckedChanged += new System.EventHandler(checkBoxDiffrent_CheckedChanged);

            m_difrentPanel = new System.Windows.Forms.Panel();
            m_difrentPanel.Controls.Add(m_checkBoxDiffrent);
            m_difrentPanel.Controls.Add(m_difrentNumericUpDown);
            //m_difrentPanel.Location = new System.Drawing.Point(225, 459);
            //m_difrentPanel.AutoSize = true;
            m_difrentPanel.Size = new System.Drawing.Size(200, 20);*/
        }

        public void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_deleteFirstButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_DeleteFirstButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairDeleteFirst);
            m_deleteSecondButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_DeleteSecondButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairDeleteSecond);
            m_deleteBothButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_DeleteBothButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairDeleteBoth);
            m_renameFirstToSecondButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_RenameFirstToSecondButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairRenameFirstToSecond);
            m_renameSecondToFirstButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_RenameSecondToFirstButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairRenameSecondToFirst);
            m_mistakeButton.ToolTipText = GetToolTip(s.ResultsPreviewDefect_MistakeButton_ToolTip_Text, HotKeyOptions.Action.CurrentMistake);
            m_openBothFoldersButton.ToolTipText = s.ResultsPreviewDuplPair_OpenBothFoldersButton_ToolTip_Text;
            m_openBothImagesButton.ToolTipText = s.ResultsPreviewDuplPair_OpenBothImagesButton_ToolTip_Text;
            m_openExternDiffImagesButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_ExternDiffImagesButton_ToolTip_Text, HotKeyOptions.Action.OpenImageDiff);
            m_openExternDiffImages2Button.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_ExternDiffImages2Button_ToolTip_Text, HotKeyOptions.Action.OpenImageDiff2);

            // Для обновления EXIF.
            if (m_currentSearchResult != null)
            {
                m_firstImagePreviewPanel.UpdateExifTooltip(m_currentSearchResult);
                m_secondImagePreviewPanel.UpdateExifTooltip(m_currentSearchResult);
            }
        }

        public void SetCurrentSearchResult(CoreResult currentSearchResult)
        {
            m_currentSearchResult = currentSearchResult;
            // Each panel loads and paints its picture in turn: the hold keeps
            // the first's animation from starting before the second's.
            m_animationClock.Hold();
            try
            {
                m_firstImagePreviewPanel.SetResult(m_currentSearchResult);
                m_secondImagePreviewPanel.SetResult(m_currentSearchResult);
            }
            finally
            {
                m_animationClock.Release();
            }
            SetDifference();
            SetHint(m_currentSearchResult.hint);
            UpdateNextAndPreviousButtonEnabling();
        }

        static private Color MixColors(Color firstColor, int firstWeight, Color secondColor, int secondWeight)
        {
            int A = (firstColor.A * firstWeight + secondColor.A * secondWeight) / (firstWeight + secondWeight);
            int R = (firstColor.R * firstWeight + secondColor.R * secondWeight) / (firstWeight + secondWeight);
            int G = (firstColor.G * firstWeight + secondColor.G * secondWeight) / (firstWeight + secondWeight);
            int B = (firstColor.B * firstWeight + secondColor.B * secondWeight) / (firstWeight + secondWeight);
            return Color.FromArgb(A, R, G, B);
        }

        private void SetHint(CoreDll.HintType hint)
        {
            RemoveHint();
            Color hintColor = MixColors(BackColor, 2, Color.Red, 1);
            switch (hint)
            {
                case CoreDll.HintType.DeleteFirst:
                    m_deleteFirstButton.BackColor = hintColor;
                    break;
                case CoreDll.HintType.DeleteSecond:
                    m_deleteSecondButton.BackColor = hintColor;
                    break;
                case CoreDll.HintType.RenameFirstToSecond:
                    m_renameFirstToSecondButton.BackColor = hintColor;
                    break;
                case CoreDll.HintType.RenameSecondToFirst:
                    m_renameSecondToFirstButton.BackColor = hintColor;
                    break;
            }
        }

        private void RemoveHint()
        {
            m_deleteFirstButton.BackColor = BackColor;
            m_deleteSecondButton.BackColor = BackColor;
            m_renameFirstToSecondButton.BackColor = BackColor;
            m_renameSecondToFirstButton.BackColor = BackColor;
        }

        private void OnButtonClicked(object sender, System.EventArgs e)
        {
            ToolStripButton item = (ToolStripButton)sender;
            CoreDll.LocalActionType action = (CoreDll.LocalActionType)item.Tag;
            m_resultsListView.MakeAction(action, CoreDll.TargetType.Current);
        }

        private void OnImageDoubleClicked(object sender, System.EventArgs e)
        {
            PictureBox pictureBox = (PictureBox)sender;
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = pictureBox.ImageLocation;
            Process.Start(startInfo);
        }

        private void OnOpenBothFoldersButtonClicked(object sender, System.EventArgs e)
        {
            FolderOpener.OpenContainingFolder(m_firstImagePreviewPanel.CurrentImageInfo);
            FolderOpener.OpenContainingFolder(m_secondImagePreviewPanel.CurrentImageInfo);
        }

        private void OnOpenBothImagesButtonClicked(object sender, System.EventArgs e)
        {
            ImageOpener.OpenFile(m_firstImagePreviewPanel.CurrentImageInfo.path);
            ImageOpener.OpenFile(m_secondImagePreviewPanel.CurrentImageInfo.path);
        }

        private void OnOpenExternDiffImagesClicked(object sender, System.EventArgs e)
        {
            ImageDiffOpener.OpenFiles(m_firstImagePreviewPanel.CurrentImageInfo.path, 
                m_secondImagePreviewPanel.CurrentImageInfo.path, m_options.imageDiffExecutablePath, m_options.imageDiffExecutableArguments);
        }

        private void OnOpenExternDiffImages2Clicked(object sender, System.EventArgs e)
        {
            ImageDiffOpener.OpenFiles(m_firstImagePreviewPanel.CurrentImageInfo.path,
                m_secondImagePreviewPanel.CurrentImageInfo.path, m_options.imageDiff2ExecutablePath, m_options.imageDiff2ExecutableArguments);
        }

        private void OnOptionsChanged()
        {
            m_mistakeButton.Enabled = m_coreOptions.advancedOptions.mistakeDataBase;
            // The second tool is optional: its button shows once a path is set.
            m_openExternDiffImages2Button.Visible = !string.IsNullOrEmpty(m_options.imageDiff2ExecutablePath);
        }

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int index, int value);
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_COMPOSITED = 0x02000000;

        // The two panels are separate windows, and the screen took a new
        // frame from the one painted second up to a refresh later than from
        // the other. Painted as one picture, the layout shows both at once.
        private static void PaintAsOne(Control layout)
        {
            if (layout.IsHandleCreated)
                SetWindowLong(layout.Handle, GWL_EXSTYLE, GetWindowLong(layout.Handle, GWL_EXSTYLE) | WS_EX_COMPOSITED);
            else
                layout.HandleCreated += (sender, e) => PaintAsOne(layout);
        }

        protected override void AddItems(ResultsOptions.ViewMode viewMode)
        {
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                m_firstImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Top);
                m_secondImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Bottom);

                m_imageLayout.Controls.Add(m_firstImagePreviewPanel, 0, 0);
                m_imageLayout.Controls.Add(m_secondImagePreviewPanel, 0, 1);

                m_deleteFirstButton.Image = Resources.Images.Get("DeleteFirstVerticalButton");
                m_deleteSecondButton.Image = Resources.Images.Get("DeleteSecondVerticalButton");
                m_deleteBothButton.Image = Resources.Images.Get("DeleteBothVerticalButton");
                m_renameFirstToSecondButton.Image = Resources.Images.Get("RenameFirstToSecondVerticalButton");
                m_renameSecondToFirstButton.Image = Resources.Images.Get("RenameSecondToFirstVerticalButton");
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                m_firstImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Left);
                m_secondImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Right);

                m_imageLayout.Controls.Add(m_firstImagePreviewPanel, 0, 0);
                m_imageLayout.Controls.Add(m_secondImagePreviewPanel, 1, 0);

                m_deleteFirstButton.Image = Resources.Images.Get("DeleteFirstHorizontalButton");
                m_deleteSecondButton.Image = Resources.Images.Get("DeleteSecondHorizontalButton");
                m_deleteBothButton.Image = Resources.Images.Get("DeleteBothHorizontalButton");
                m_renameFirstToSecondButton.Image = Resources.Images.Get("RenameFirstToSecondHorizontalButton");
                m_renameSecondToFirstButton.Image = Resources.Images.Get("RenameSecondToFirstHorizontalButton");
            }

            PaintAsOne(m_imageLayout);

            m_toolStrip.Items.Add(m_openBothImagesButton);
            m_toolStrip.Items.Add(m_openExternDiffImagesButton);
            m_toolStrip.Items.Add(m_openExternDiffImages2Button);
            m_toolStrip.Items.Add(m_openBothFoldersButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_deleteBothButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_renameFirstToSecondButton);
            m_toolStrip.Items.Add(m_deleteFirstButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_previousButton);
            m_toolStrip.Items.Add(m_nextButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_deleteSecondButton);
            m_toolStrip.Items.Add(m_renameSecondToFirstButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_mistakeButton);
        }


        private void OnHighlightDifferenceChange()
        {
            SetDifference();
        }

        private delegate void HighlightCompleteDelegate(List<Rectangle> rectangles);
        private event HighlightCompleteDelegate HighlightCompleteEvent;
        private Thread _thread;
        private bool _highlightStop = false;

        private void SetDifference()
        {
            // A pair shown as 0.00 has the same pixels: nothing to mark, so
            // its row change doesn't wait for a comparison of every fragment.
            bool identical = m_currentSearchResult != null && DifferenceFormat.IsIdentical(m_currentSearchResult.difference);
            if (_thread != null && _thread.ThreadState == System.Threading.ThreadState.Running)
            {
                HighlightCompleteEvent -= new HighlightCompleteDelegate(HighlightCompleteEventHandler);
                _highlightStop = true;
                _thread.Join();
            }
            if (m_options.resultsOptions.HighlightDifference && !identical)
            {
                HighlightCompleteEvent += new HighlightCompleteDelegate(HighlightCompleteEventHandler);
                _highlightStop = false;
                List<ComparableBitmap[]> bitmap1 = new List<ComparableBitmap[]>();
                List<ComparableBitmap[]> bitmap2 = new List<ComparableBitmap[]>();
                GetFragments(m_firstImagePreviewPanel.GetBitmap(), m_secondImagePreviewPanel.GetBitmap(),
                    m_options.resultsOptions, m_coreOptions.compareOptions.transparentAsShown,
                    m_coreOptions.compareOptions.ignoreTransparent, bitmap1, bitmap2);
                _thread = new Thread(
                     unused => CalculateRectanglesOfDifferences(bitmap1, bitmap2));
                _thread.Name = "Calculate rectangles of differences";
                _thread.Start();
            }
            else
            {
                m_firstImagePreviewPanel.ClearDifference();
                m_secondImagePreviewPanel.ClearDifference();
            }
        }

        /// <summary>
        /// The fragments of a pair's pictures to compare: one set each, or
        /// with the transparency option one set per background the pictures
        /// are laid over (TransparentPair.Shown), like the search. With
        /// transparent areas ignored as well, a pair the search compares that
        /// way is compared only where its images with transparency are opaque
        /// (TransparentPair.Masked). None when a picture is missing or the
        /// normalized size too small.
        /// </summary>
        public static void GetFragments(Bitmap first, Bitmap second, ResultsOptions options, bool transparentAsShown,
            bool ignoreTransparent, List<ComparableBitmap[]> firstFragments, List<ComparableBitmap[]> secondFragments)
        {
            if (first == null || second == null)
                return;
            Func<Bitmap, Bitmap> normalize = bitmap => ImagePreviewPanel.Normalize(bitmap, options);
            Bitmap[] masked = transparentAsShown && ignoreTransparent ? TransparentPair.Masked(first, second, normalize) : null;
            List<Bitmap[]> pairs = masked != null ? new List<Bitmap[]> { masked } :
                transparentAsShown ? TransparentPair.Shown(first, second, normalize) :
                new List<Bitmap[]> { new Bitmap[] { normalize(first), normalize(second) } };
            foreach (Bitmap[] pair in pairs)
            {
                if (pair[0] == null || pair[1] == null)
                {
                    firstFragments.Clear();
                    secondFragments.Clear();
                    return;
                }
                firstFragments.Add(ImagePreviewPanel.GetImageFragments(pair[0], options));
                secondFragments.Add(ImagePreviewPanel.GetImageFragments(pair[1], options));
            }
        }

        /// <summary>
        /// The similarity of fragment i: the least over the sets, as the
        /// search takes the larger difference over white and over black.
        /// </summary>
        public static float Similarity(List<ComparableBitmap[]> first, List<ComparableBitmap[]> second, int i)
        {
            float similarity = float.MaxValue;
            for (int set = 0; set < first.Count; set++)
                similarity = Math.Min(similarity, Comparator.Similarity(first[set][i].GrayscaleData, second[set][i].GrayscaleData));
            return similarity;
        }

        private void CalculateRectanglesOfDifferences(List<ComparableBitmap[]> bitmap1, List<ComparableBitmap[]> bitmap2)
        {
            if (bitmap1.Count == 0 || bitmap2.Count == 0)
                return;

            List<RectanglesWithSimilarity> rectangles = new List<RectanglesWithSimilarity>();
            float similarity;
            for (int i = 0; i < bitmap1[0].Length; i++)
            {
                if (_highlightStop)
                    return;
                similarity = Similarity(bitmap1, bitmap2, i);
                if (similarity < m_options.resultsOptions.DifferenceThreshold)
                {
                    rectangles.Add(new RectanglesWithSimilarity(bitmap1[0][i].Rect, similarity));
                }
            }

            if (m_options.resultsOptions.NotHighlightIfFragmentsMoreThan && rectangles.Count > m_options.resultsOptions.NotHighlightMaxFragments)
                return;

            if (!m_options.resultsOptions.HighlightAllDifferences)
            {
                if (HighlightCompleteEvent != null)
                {
                    rectangles.Sort(delegate (RectanglesWithSimilarity a, RectanglesWithSimilarity b)
                    {
                        return a.similarity.CompareTo(b.similarity);
                    });
                    RectanglesWithSimilarity[] src = rectangles.ToArray();
                    List<Rectangle> dst = new List<Rectangle>();
                    for (int i = 0, n = Math.Min(src.Length, m_options.resultsOptions.MaxFragmentsForHighlight); i < n; ++i)
                        dst.Add(src[i].rectangle);
                    HighlightCompleteEvent(dst);
                }
            }

            if (HighlightCompleteEvent != null)
            {
                RectanglesWithSimilarity[] src = rectangles.ToArray();
                List<Rectangle> dst = new List<Rectangle>();
                for (int i = 0; i < src.Length; ++i)
                    dst.Add(src[i].rectangle);
                HighlightCompleteEvent(dst);
            }
        }

        private void HighlightCompleteEventHandler(List<Rectangle> rectangles)
        {
            if (InvokeRequired) // Проверяем в этом ли потоке нахождится созданый обьект 
            {
                object[] eventArgs = { rectangles };
                Invoke(new HighlightCompleteDelegate(HighlightCompleteEventHandler), eventArgs);
                return;
            }

            if (rectangles != null && rectangles.Count > 0)
            {
                m_firstImagePreviewPanel.SetDifference(rectangles);
                m_secondImagePreviewPanel.SetDifference(rectangles);
            }

            HighlightCompleteEvent -= new HighlightCompleteDelegate(HighlightCompleteEventHandler);
        }
    
    }
}
