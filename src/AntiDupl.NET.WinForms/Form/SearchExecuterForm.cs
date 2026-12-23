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
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.IO;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class SearchExecuterForm : Form
    {
        private enum State
        {
            Start,
            ClearResults,
            ClearTemporary,
            LoadImages,
            Search,
            SetGroup,
            SetHint,
            SaveImages,
            Stopped,
            Finish
        }
        State m_state = State.Start;
        // The Stop button's stop, as against the core's own at the results
        // limit: the state moves on past Stopped once the search returns.
        private volatile bool m_stoppedByUser;
        private bool m_resultLimitReached;

        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_coreOptions;
        private MainSplitContainer m_mainSplitContainer;
        private MainForm m_mainForm;
        private System.Windows.Forms.Timer m_timer;
        private DateTime m_startDateTime;
        private FormWindowState m_mainFormWindowState;

        private Button m_stopButton;
        private Button m_minimizeToTaskbarButton;
        private Button m_minimizeToSystrayButton;
        private ProgressPanel m_progressPanel;
        private NotifyIcon m_notifyIcon;
        private bool m_alignedMemoryChecked = false;
        private AlignedMemoryForm m_alignedMemoryForm = null;

        public SearchExecuterForm(CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer, MainForm mainForm)
        {
            m_core = core;
            m_options = options;
            m_coreOptions = coreOptions;
            m_mainSplitContainer = mainSplitContainer;
            m_mainForm = mainForm;
            m_mainFormWindowState = m_mainForm.WindowState;
            InitializeComponent();
            ThemeColors.Apply(this);
            UpdateStrings();
            Owner = m_mainForm;
            m_mainForm.Resize += new EventHandler(OnMainFormResize);
        }

        private void InitializeComponent()
        {
            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 2);
            mainTableLayoutPanel.Padding = new Padding(1, 5, 1, 0);
            Controls.Add(mainTableLayoutPanel);

            m_progressPanel = new ProgressPanel();
            mainTableLayoutPanel.Controls.Add(m_progressPanel, 0, 0);

            TableLayoutPanel buttonsTableLayoutPanel = InitFactory.Layout.Create(5, 1);
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            mainTableLayoutPanel.Controls.Add(buttonsTableLayoutPanel, 0, 1);

            m_stopButton = new Button();
            m_stopButton.Click += new EventHandler(OnStopButtonClick);
            m_stopButton.AutoSize = true;
            buttonsTableLayoutPanel.Controls.Add(m_stopButton, 1, 0);

            m_minimizeToTaskbarButton = new Button();
            m_minimizeToTaskbarButton.Click += new EventHandler(OnMinimizeToTaskbarButtonClick);
            m_minimizeToTaskbarButton.AutoSize = true;
            buttonsTableLayoutPanel.Controls.Add(m_minimizeToTaskbarButton, 2, 0);

            m_minimizeToSystrayButton = new Button();
            m_minimizeToSystrayButton.Click += new EventHandler(OnMinimizeToSystrayButtonClick);
            m_minimizeToSystrayButton.AutoSize = true;
            buttonsTableLayoutPanel.Controls.Add(m_minimizeToSystrayButton, 3, 0);

            m_notifyIcon = new NotifyIcon();
            m_notifyIcon.Icon = Resources.Icons.Get();
            m_notifyIcon.Text = Application.ProductName;
            m_notifyIcon.DoubleClick += new EventHandler(OnNotifyIconDoubleClick);

            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            {
                int width = 800;
                int height = (m_progressPanel.Height + mainTableLayoutPanel.Margin.Vertical) +
                  m_stopButton.Height + m_stopButton.Padding.Vertical + mainTableLayoutPanel.Margin.Vertical +
                  mainTableLayoutPanel.Padding.Vertical;
                ClientSize = new Size(width, height);
            }

            m_timer = new System.Windows.Forms.Timer();
            m_timer.Interval = 100;
            m_timer.Tick += new EventHandler(TimerCallback);
            m_timer.Start();

            KeyDown += new KeyEventHandler(OnKeyDown); 
        }

        private void CoreThreadTask()
        {
            m_startDateTime = DateTime.Now;
            m_coreOptions.Set(m_core, m_options.onePath);
            m_state = State.ClearResults;
            m_core.Clear(CoreDll.FileType.Result);
            m_state = State.ClearTemporary;
            m_core.Clear(CoreDll.FileType.Temporary);
            if (m_options.useImageDataBase)
            {
                m_state = State.LoadImages;
                m_core.Load(CoreDll.FileType.ImageDataBase, m_coreOptions.GetImageDataBasePath(), false);
            }
            m_state = State.Search;
            m_core.Search();
            // The core stops the search, without a word, once the results
            // reach the limit: what it has not compared yet goes unlisted.
            m_resultLimitReached = !m_stoppedByUser &&
                m_core.GetResultSize() >= (uint)m_coreOptions.advancedOptions.resultCountMax;
            m_state = State.SetGroup;
            m_core.ApplyToResult(CoreDll.GlobalActionType.SetGroup);
            m_state = State.SetHint;
            m_core.ApplyToResult(CoreDll.GlobalActionType.SetHint);
            if (m_options.useImageDataBase)
            {
                m_state = State.SaveImages;
                m_core.Save(CoreDll.FileType.ImageDataBase, m_coreOptions.GetImageDataBasePath());
            }
            m_core.Clear(CoreDll.FileType.ImageDataBase);
            m_core.SortResult((CoreDll.SortType)m_options.resultsOptions.sortTypeDefault, m_options.resultsOptions.increasingDefault);
            m_state = State.Finish;
            LogPerformance(DateTime.Now - m_startDateTime, m_core.GetStatistic());
        }

        public void Execute()
        {
            m_mainSplitContainer.ClearResults();
            m_state = State.Start;
            Thread searchThread = new Thread(CoreThreadTask);
            searchThread.Start();
            m_stopButton.Enabled = true;
            ShowDialog();
            // After the progress window has gone, over the results.
            if (m_resultLimitReached)
            {
                Strings s = Resources.Strings.Current;
                MessageBox.Show(m_mainForm, string.Format(s.SearchExecuterForm_ResultLimitMessage,
                    m_coreOptions.advancedOptions.resultCountMax, s.CoreOptionsForm_Text,
                    s.CoreOptionsForm_AdvancedTabPage_Text, s.CoreOptionsForm_ResultCountMaxLabeledIntegerEdit_Text),
                    Resources.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void TimerCallback(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Finish)
            {
                CheckAlignedMemory();
                if (m_alignedMemoryForm != null && !m_alignedMemoryForm.IsDisposed)
                    m_alignedMemoryForm.SearchEnded();
                if(m_notifyIcon.Visible)
                    OnNotifyIconDoubleClick(null, null);
                m_timer.Stop();
                Close();
                m_mainForm.Resize -= new EventHandler(OnMainFormResize);
                m_mainForm.WindowState = m_mainFormWindowState;
                m_mainForm.UpdateCaption();
                m_mainForm.Activate();
                m_mainSplitContainer.UpdateResults();
            }
            else
            {
                StringBuilder builder = new StringBuilder();
                if (m_notifyIcon.Visible || WindowState == FormWindowState.Minimized)
                {
                    builder.Append(Application.ProductName);
                    builder.Append(" - ");
                }
                Strings s = Resources.Strings.Current;
                switch (m_state)
                {
                    case State.Start:
                    case State.ClearResults:
                    case State.ClearTemporary:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.StartFinishForm_ClearTemporary_Text);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.LoadImages:
                        {
                            m_stopButton.Enabled = false; 
                            builder.Append(s.StartFinishForm_LoadImages_Text);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.Search:
                        {
                            m_stopButton.Enabled = true;
                            CheckAlignedMemory();
                            double progress = EstimateSearchProgress();
                            CoreDll.adAlignedSearch? aligned = m_core.GetAlignedSearch();
                            if (aligned == null)
                            {
                                builder.Append(s.SearchExecuterForm_Search);
                                builder.AppendFormat(" ({0})...", ProgressUtils.GetProgressString(progress, m_startDateTime));
                            }
                            else if (aligned.Value.alignedImages == 0 && aligned.Value.alignedSeconds == 0)
                            {
                                // Reading the files, the level chosen: the share
                                // read, and the whole search's time, not the
                                // reading's, which the aligning outlasts.
                                builder.Append(s.SearchExecuterForm_Search);
                                builder.AppendFormat(" ({0}; {1})...",
                                    string.Format(s.ProgressUtils_Completed, Convert.ToInt32(Math.Ceiling(progress * 100)).ToString()),
                                    string.Format(s.SearchExecuterForm_AlignedPlan, AlignedText.Level(s, aligned.Value.used),
                                    AlignedText.Duration(s, aligned.Value.usedSeconds)));
                            }
                            else
                            {
                                double run = (DateTime.Now - m_startDateTime).TotalSeconds;
                                builder.AppendFormat(s.SearchExecuterForm_Aligning, AlignedText.Level(s, aligned.Value.used),
                                    AlignedText.Duration(s, AlignedText.SecondsLeft(aligned.Value, run)));
                                builder.Append("...");
                            }
                        }
                        break;
                    case State.SetGroup:
                    case State.SetHint:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.SearchExecuterForm_Result);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.SaveImages:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.StartFinishForm_SaveImages_Text);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.Stopped:
                        {
                            builder.Append(s.SearchExecuterForm_Stopped);
                            builder.Append("...");
                        }
                        break;
                }
                if (m_notifyIcon.Visible)
                {
                    m_notifyIcon.Text = builder.ToString();
                }
                else if(WindowState == FormWindowState.Minimized)
                {
                    m_mainForm.Text = builder.ToString();
                }
                else
                {
                    Text = builder.ToString();
                    m_mainForm.UpdateCaption();
                }
            }
        }

        // Once the aligned search has chosen its level, a warning when its
        // smallest crops need more memory than is free, the risk nobody
        // chose, then one when they need more time than the limit, shown
        // once the first is closed without stopping the search; the search
        // goes on meanwhile.
        private void CheckAlignedMemory()
        {
            if (m_alignedMemoryChecked)
                return;
            CoreDll.adAlignedSearch? search = m_core.GetAlignedSearch();
            if (search == null)
                return;
            m_alignedMemoryChecked = true;
            bool auto = m_coreOptions.compareOptions.alignedLevel == CoreCompareOptions.ALIGNED_LEVEL_AUTO;
            bool time = AlignedMemoryForm.TimeNeeded(search.Value, auto);
            if (AlignedMemoryForm.Needed(search.Value))
            {
                AlignedMemoryForm memory = new AlignedMemoryForm(search.Value, () => OnStopButtonClick(null, null));
                if (time)
                    memory.FormClosed += (sender, e) => { if (!memory.Stopped) ShowAlignedTime(search.Value, auto); };
                ShowAligned(memory);
            }
            else if (time)
                ShowAlignedTime(search.Value, auto);
        }

        private void ShowAlignedTime(CoreDll.adAlignedSearch search, bool auto)
        {
            ShowAligned(new AlignedMemoryForm(search, auto, () => OnStopButtonClick(null, null)));
        }

        private void ShowAligned(AlignedMemoryForm form)
        {
            m_alignedMemoryForm = form;
            if (m_state == State.Finish)
                form.SearchEnded();
            form.Show(m_mainForm);
        }

        private void OnStopButtonClick(Object obj, EventArgs eventArgs)
        {
            if(m_state == State.Search)
            {
                m_stoppedByUser = true;
                m_core.Stop();
                m_state = State.Stopped;
                m_stopButton.Enabled = false;
            }
        }

        private void OnMinimizeToTaskbarButtonClick(Object obj, EventArgs eventArgs)
        {
            m_mainFormWindowState = m_mainForm.WindowState;
            WindowState = FormWindowState.Minimized;
            m_mainForm.WindowState = FormWindowState.Minimized;
        }

        private void OnMainFormResize(Object obj, EventArgs eventArgs)
        {
            if (!Modal)
            {
                m_mainForm.Hide();
                m_mainForm.WindowState = m_mainFormWindowState;
                m_mainForm.Show();
                WindowState = FormWindowState.Normal;
                ShowDialog();
                Activate();
            }
        }

        private void OnMinimizeToSystrayButtonClick(Object obj, EventArgs eventArgs)
        {
            m_mainFormWindowState = m_mainForm.WindowState;
            m_notifyIcon.Visible = true;
            Hide();
            m_mainForm.Hide();
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
        }

        private void OnNotifyIconDoubleClick(Object obj, EventArgs eventArgs)
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
            m_notifyIcon.Visible = false;
            m_mainForm.WindowState = m_mainFormWindowState;
            m_mainForm.Show();
            WindowState = FormWindowState.Normal;
            ShowDialog();
            Activate();
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_stopButton.Text = s.StopButton_Text;
            m_minimizeToTaskbarButton.Text = s.SearchExecuterForm_MinimizeToTaskbarButton_Text;
            m_minimizeToSystrayButton.Text = s.SearchExecuterForm_MinimizeToSystrayButton_Text;
        }

        private double EstimateSearchProgress()
        {
            double progress = 0;
            int total = 0, currentFirst = 0, currentSecond = 0;
            string path = "";

            CoreStatus mainThreadStatus = m_core.StatusGet(CoreDll.ThreadType.Main, 0);
            if (mainThreadStatus != null)
            {
                total = mainThreadStatus.total;
                if(mainThreadStatus.current > 0)
                {
                    if(m_coreOptions.compareOptions.checkOnEquality)
                    {
                        for(int i = 0; ; i++)
                        {
                            CoreStatus compareThreadStatus = m_core.StatusGet(CoreDll.ThreadType.Compare, i);
                            if (compareThreadStatus == null)
                                break;
                            if(i == 0)
                            {
                                path = compareThreadStatus.path;
                            }
                            currentFirst += compareThreadStatus.current;
                            currentSecond += compareThreadStatus.total;
                        }
                    }
                    else
                    {
                        currentFirst = mainThreadStatus.current;
                        for (int i = 0; ; i++)
                        {
                            CoreStatus collectThreadStatus = m_core.StatusGet(CoreDll.ThreadType.Collect, i);
                            if(collectThreadStatus == null)
                                break;
                            if (i == 0)
                            {
                                path = collectThreadStatus.path;
                            }
                            currentFirst += collectThreadStatus.current;
                            currentFirst -= collectThreadStatus.total;
                        }
                    }
                }
                else
                {
                    path = mainThreadStatus.path;
                }
            }

            m_progressPanel.UpdateStatus(total, currentFirst, currentSecond, path);

            if(total > 0)
            {
                progress = (double)currentFirst/(double)total;
            }

            return progress;
        }

        private void EstimateOtherProgress()
        {
            CoreStatus status = m_core.StatusGet(CoreDll.ThreadType.Main, 0);
            if (status != null)
                m_progressPanel.UpdateStatus(status.total, status.current, status.current, "");
            else
                m_progressPanel.UpdateStatus(0, 0, 0, "");
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == Keys.Escape)
            {
                if (m_state == State.Search)
                {
                    m_core.Stop();
                    m_state = State.Stopped;
                    m_stopButton.Enabled = false;
                }
            }
            else
            {
                e.Handled = true;
            }
        }

        private void LogPerformance(TimeSpan time, CoreStatistic statistic)
        {
            StreamWriter writer = File.AppendText(Resources.Logs.Performance);

            writer.WriteLine("---------------------------------------------------------------");
            writer.WriteLine(string.Format("Search start time: {0}", m_startDateTime.ToString()));
            writer.WriteLine(string.Format("Elapsed time: {0}", time.ToString()));
            writer.WriteLine(string.Format("Found {0} of {1} images in {2} folders.", MemoryString(statistic.searchedImageSize), statistic.searchedImageNumber, statistic.scanedFolderNumber));
            writer.WriteLine(string.Format("Processed {0} images.", statistic.comparedImageNumber));
            writer.WriteLine(string.Format("Found {0} defects and {1} duples.", statistic.defectImageNumber, statistic.duplImagePairNumber));
            writer.WriteLine(string.Format("Used {0} load and {1} compare threads.", statistic.collectThreadCount, statistic.compareThreadCount));
            writer.WriteLine(string.Format("Use image database: {0}.", m_options.useImageDataBase));
            writer.WriteLine(string.Format("Use libjpeg-turbo: {0}.", m_coreOptions.advancedOptions.useLibJpegTurbo));
            writer.WriteLine(string.Format("RAM for Butteraugli's images: {0} % of free, at most {1} MB (0: no limit).", m_coreOptions.advancedOptions.butteraugliCachePercent, m_coreOptions.advancedOptions.butteraugliCacheSize));

            writer.Close();
        }

        private string MemoryString(ulong size)
        {
            const ulong KB = 1024;
            const ulong MB = 1024 * 1024;
            const ulong GB = 1024 * 1024 * 1024;
            if (size > GB * 0.977)
                return string.Format("{0:F1} GB", (double)(size) / GB);
            else if (size > MB * 0.977)
                return string.Format("{0:F1} MB", (double)(size) / MB);
            else if (size > KB * 0.977)
                return string.Format("{0:F1} KB", (double)(size) / KB);
            else 
                return string.Format("{0} B", size);
        }
    }
}