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
using System.IO;
using System.Linq;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Две панели, разделенные подвижной строкой: таблицы и превью.
    /// </summary>
    public class MainSplitContainer : SplitContainer
    {
        public const int VIEW_MIN_WIDTH = 260;
        public const int LIST_MIN_WIDTH = 0;
        public const int VIEW_MIN_HEIGHT = 200;
        public const int LIST_MIN_HEIGHT = 0;

        private MainForm m_mainForm;
        private Options m_options;
        CoreLib m_core;
        private CoreOptions m_coreOptions;

        private ResultsListView m_resultsListView;
        private ResultsPreviewContainer m_resultsPreviewContainer;

        private ThumbnailGroupTable m_thumbnailGroupTable;
        private ThumbnailPreview m_thumbnailPreview;
        private readonly GroupComparisonView m_groupComparison;
        private bool m_listVisible = true;
        private CoreResult[] m_deepResults;
        public bool PairListVisible => m_options.resultsOptions.IsPairTableView() ||
            (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison && m_listVisible);
        public bool ShowingDeepResults => m_deepResults != null &&
            (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison ||
             m_options.resultsOptions.IsPairTableView());
        
        bool m_setOrientationNow = false;
        bool m_atLeastOneTimeSetOrientation = false;

        public ResultsListView resultsListView { get { return m_resultsListView; } }
        internal ToolStripItem[] GroupToolbarItems => m_groupComparison.ToolbarItems;

        public delegate void UpdateResultsHandler();
        public event UpdateResultsHandler OnUpdateResults;

        public delegate void CurrentResultChangedHandler();
        public event CurrentResultChangedHandler OnCurrentResultChanged;

        public delegate void SelectedResultsChangedHandler();
        public event SelectedResultsChangedHandler OnSelectedResultsChanged;

        public MainSplitContainer(CoreLib core, Options options, CoreOptions coreOptions, MainForm mainForm)
        {
            m_mainForm = mainForm;
            m_options = options;
            m_core = core;
            m_coreOptions = coreOptions;

            m_resultsListView = new ResultsListView(m_core, m_options, m_coreOptions, this);
            m_resultsPreviewContainer = new ResultsPreviewContainer(m_core, m_options, m_coreOptions, this);

            //m_resultsListView.UpdateResults();

            m_thumbnailGroupTable = new ThumbnailGroupTable(m_core, m_options, this);
            m_thumbnailPreview = new ThumbnailPreview(m_core, m_options, this);
            m_thumbnailPreview.ContextMenuStrip = new ThumbnailPreviewContextMenu(m_core, m_options, m_thumbnailPreview, m_thumbnailGroupTable);
            m_thumbnailGroupTable.OnCurrentThumbnailChanged += m_thumbnailPreview.SetThumbnail;

            //m_thumbnailGroupTable.UpdateGroups();

            m_groupComparison = new GroupComparisonView(m_core, () =>
            {
                if (RefreshDeepResults())
                    return;
                using var progress = new ProgressForm(ProgressForm.Type.RefreshResults, m_core, m_options, m_coreOptions, this);
                progress.Execute();
            });
            m_groupComparison.ToggleList += () => SetGroupListVisible(!m_listVisible);
            m_groupComparison.ApplyPairAction = ApplyGroupPairAction;
            m_groupComparison.ReportFileAction = m_mainForm.ShowFileActionNotice;
            m_resultsListView.CellClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison)
                    m_groupComparison.ShowPair(m_resultsListView.GetCurrentResult());
            };

            InitializeComponents();

            // Связываем, чтобы при вызове события OnViewModeChange вызывалась функция SetViewMode
            m_options.resultsOptions.OnViewModeChange += new ResultsOptions.ViewModeChangeHandler(SetViewMode);

            SplitterMoved += new SplitterEventHandler(OnSplitterPositionChanged);
            Resize += new EventHandler(OnSizeChanged);
        }

        private void InitializeComponents()
        {
            BorderStyle = ThemeColors.SplitContainerBorder;
            Dock = DockStyle.Fill;
            Location = new Point(0, 0);
            SplitterWidth = 2;
            FixedPanel = FixedPanel.Panel1;
            Size = new Size(VIEW_MIN_WIDTH + LIST_MIN_WIDTH, VIEW_MIN_HEIGHT + LIST_MIN_HEIGHT + SplitterWidth);
            Panel1MinSize = VIEW_MIN_WIDTH;
            Panel2MinSize = LIST_MIN_WIDTH;
            SplitterDistance = VIEW_MIN_WIDTH;
            Orientation = Orientation.Vertical;
        }

        public void SetViewMode(ResultsOptions.ViewMode viewMode)
        {
            Panel2.Controls.Clear();
            Panel1.Controls.Clear();
            m_groupComparison.ReleasePreviews();

            if (viewMode == ResultsOptions.ViewMode.GroupComparison)
            {
                FixedPanel = FixedPanel.None;
                Panel1MinSize = 0;
                Panel2MinSize = 0;
                Orientation = Orientation.Vertical;
                Panel1.Controls.Add(m_groupComparison);
                Panel2.Controls.Add(m_resultsListView);
                m_resultsListView.SetViewMode(ResultsOptions.ViewMode.VerticalPairTable);
                SetGroupListVisible(m_listVisible);
                return;
            }
            FixedPanel = FixedPanel.Panel1;
            Panel2Collapsed = false;
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                Panel2.Controls.Add(m_resultsListView);
                Panel1.Controls.Add(m_resultsPreviewContainer);
            }
            if (viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                Panel2.Controls.Add(m_thumbnailGroupTable);
                Panel1.Controls.Add(m_thumbnailPreview);
            }

            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                Panel1MinSize = 0;
                Panel2MinSize = 0;
                m_setOrientationNow = true;
                Orientation = Orientation.Vertical;
                m_setOrientationNow = false;
                SetSplitterDistance();
                Panel1MinSize = VIEW_MIN_WIDTH;
                Panel2MinSize = LIST_MIN_WIDTH;
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                Panel1MinSize = 0;
                Panel2MinSize = 0;
                m_setOrientationNow = true;
                Orientation = Orientation.Horizontal;
                m_setOrientationNow = false;
                SetSplitterDistance();
                Panel1MinSize = VIEW_MIN_HEIGHT;
                Panel2MinSize = LIST_MIN_HEIGHT;
            }

            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                m_resultsPreviewContainer.SetViewMode(viewMode);
                m_resultsListView.SetViewMode(viewMode);
            }

            m_atLeastOneTimeSetOrientation = true;

            UpdateResults();
        }

        private void SetGroupListVisible(bool visible)
        {
            m_listVisible = visible;
            Panel2Collapsed = !visible;
            if (visible)
                EnsureGroupListWidth();
            m_groupComparison.SetListVisible(visible);
            UpdateResults();
        }

        private void EnsureGroupListWidth()
        {
            int available = Math.Max(0, ClientSize.Width - SplitterWidth);
            int minimumListWidth = Math.Min(250, available / 3);
            int minimumPreviewWidth = Math.Min(520, available * 3 / 5);
            if (Panel2.Width < minimumListWidth || Panel1.Width < minimumPreviewWidth)
                SplitterDistance = available * 2 / 3;
        }

        internal void ShowDeepResults(CoreResult[] results)
        {
            m_groupComparison.ClearGroups();
            m_deepResults = results;
            m_listVisible = true;
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison)
                SetGroupListVisible(true);
            else if (m_options.resultsOptions.IsPairTableView())
                UpdateResults();
            else
                m_options.resultsOptions.viewMode = ResultsOptions.ViewMode.GroupComparison;
        }

        internal bool RefreshDeepResults()
        {
            if (!ShowingDeepResults)
                return false;
            m_deepResults = m_deepResults.Where(pair => File.Exists(pair.first.path) && File.Exists(pair.second.path)).ToArray();
            UpdateResults();
            return true;
        }

        internal void SortDeepResults(CoreDll.SortType sort, bool ascending)
        {
            if (m_deepResults == null)
                return;
            var comparer = Comparer<IComparable>.Create((left, right) =>
                left is string text && right is string other
                    ? StringComparer.OrdinalIgnoreCase.Compare(text, other)
                    : Comparer<IComparable>.Default.Compare(left, right));
            var rows = m_deepResults.Select(pair => (Pair: pair, Key: DeepSortKey(pair, sort)));
            m_deepResults = (ascending ? rows.OrderBy(row => row.Key, comparer) : rows.OrderByDescending(row => row.Key, comparer))
                .Select(row => row.Pair).ToArray();
        }

        private static IComparable DeepSortKey(CoreResult pair, CoreDll.SortType sort)
        {
            if (sort >= CoreDll.SortType.BySortedPath && sort <= CoreDll.SortType.BySecondBlurring)
            {
                CoreDll.SortType start = sort < CoreDll.SortType.ByFirstPath ? CoreDll.SortType.BySortedPath
                    : sort < CoreDll.SortType.BySecondPath ? CoreDll.SortType.ByFirstPath : CoreDll.SortType.BySecondPath;
                int field = sort - start;
                if (start == CoreDll.SortType.ByFirstPath)
                    return ImageSortKey(pair.first, field);
                if (start == CoreDll.SortType.BySecondPath)
                    return ImageSortKey(pair.second, field);
                IComparable first = ImageSortKey(pair.first, field);
                IComparable second = ImageSortKey(pair.second, field);
                int order = first is string text && second is string other
                    ? StringComparer.OrdinalIgnoreCase.Compare(text, other) : first.CompareTo(second);
                return order <= 0 ? first : second;
            }
            return sort switch
            {
                CoreDll.SortType.ByDifference => pair.difference,
                CoreDll.SortType.ByGroup => pair.group,
                CoreDll.SortType.ByGroupSize => pair.groupSize,
                CoreDll.SortType.ByDefect => pair.defect,
                CoreDll.SortType.ByTransform => pair.transform,
                CoreDll.SortType.ByHint => pair.hint,
                _ => pair.type
            };
        }

        private static IComparable ImageSortKey(CoreImageInfo image, int field) => field switch
        {
            0 => image.path,
            1 => Path.GetFileName(image.path),
            2 => Path.GetDirectoryName(image.path) ?? "",
            3 => image.size,
            4 => image.time,
            5 => Path.GetExtension(image.path),
            6 => image.width,
            7 => image.height,
            8 => (ulong)image.width * image.height,
            9 => (double)image.width / Math.Max(1u, image.height),
            10 => image.blockiness,
            _ => image.blurring
        };

        private bool ApplyGroupPairAction(CoreImageInfo first, CoreImageInfo second, CoreDll.LocalActionType action)
        {
            if (ShowingDeepResults)
            {
                if (action == CoreDll.LocalActionType.Mistake)
                {
                    m_deepResults = m_deepResults.Where(pair => !MatchesPair(pair, first, second)).ToArray();
                    UpdateResults();
                }
                else
                {
                    DeleteDeepFiles(new[] { (first, second) }, action);
                }
                return true;
            }
            return m_resultsListView.ApplyPairAction(first, second, action);
        }

        internal void ApplyDeepListAction(CoreResult[] pairs, CoreDll.LocalActionType action)
        {
            if (!ShowingDeepResults || pairs.Length == 0)
                return;
            if (action == CoreDll.LocalActionType.Mistake)
            {
                var removed = pairs.ToHashSet();
                m_deepResults = m_deepResults.Where(pair => !removed.Contains(pair)).ToArray();
                UpdateResults();
            }
            else
            {
                DeleteDeepFiles(pairs.Select(pair => (pair.first, pair.second)), action);
            }
        }

        private void DeleteDeepFiles(IEnumerable<(CoreImageInfo First, CoreImageInfo Second)> pairs, CoreDll.LocalActionType action)
        {
            IEnumerable<string> paths = action switch
            {
                CoreDll.LocalActionType.DeleteFirst => pairs.Select(pair => pair.First.path),
                CoreDll.LocalActionType.DeleteSecond => pairs.Select(pair => pair.Second.path),
                CoreDll.LocalActionType.DeleteBoth => pairs.SelectMany(pair => new[] { pair.First.path, pair.Second.path }),
                _ => null
            };
            if (paths != null)
                m_groupComparison.DeleteFiles(paths, m_coreOptions.advancedOptions.deleteToRecycleBin);
        }

        internal static bool MatchesPair(CoreResult pair, CoreImageInfo first, CoreImageInfo second)
        {
            var path = StringComparer.OrdinalIgnoreCase;
            return pair.type == CoreDll.ResultType.DuplImagePair &&
                ((path.Equals(pair.first.path, first.path) && path.Equals(pair.second.path, second.path)) ||
                 (path.Equals(pair.second.path, first.path) && path.Equals(pair.first.path, second.path)));
        }

        private void OnSplitterPositionChanged(Object sender, SplitterEventArgs e)
        {
            if (!m_setOrientationNow && m_atLeastOneTimeSetOrientation)
            {
                GetSplitterDistance();
            }
        }

        private void OnSizeChanged(object sender, System.EventArgs e)
        {
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison)
            {
                if (m_groupComparison?.Parent == Panel1 && !Panel2Collapsed)
                    EnsureGroupListWidth();
            }
            else if (m_atLeastOneTimeSetOrientation)
            {
                SetSplitterDistance();
            }
        }
        
        private void SetSplitterDistance()
        {
            ResultsOptions options = m_options.resultsOptions;
            if (options.viewMode == ResultsOptions.ViewMode.VerticalPairTable || options.viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                if (m_mainForm.WindowState == FormWindowState.Maximized)
                {
                    SplitterDistance = Math.Min(Math.Max(options.splitterDistanceVerticalMaximized, VIEW_MIN_WIDTH), Width - LIST_MIN_WIDTH - SplitterWidth);
                }
                if (m_mainForm.WindowState == FormWindowState.Normal)
                {
                    SplitterDistance = Math.Min(Math.Max(options.splitterDistanceVerticalNormal, VIEW_MIN_WIDTH), Width - LIST_MIN_WIDTH - SplitterWidth);
                }
            }
            if (options.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                if (m_mainForm.WindowState == FormWindowState.Maximized)
                {
                    SplitterDistance = Math.Min(Math.Max(options.splitterDistanceHorizontalMaximized, VIEW_MIN_HEIGHT), Height - LIST_MIN_HEIGHT - SplitterWidth);
                }
                if (m_mainForm.WindowState == FormWindowState.Normal)
                {
                    SplitterDistance = Math.Min(Math.Max(options.splitterDistanceHorizontalNormal, VIEW_MIN_HEIGHT), Height - LIST_MIN_HEIGHT - SplitterWidth);
                }
            }
        }
        
        private void GetSplitterDistance()
        {
            ResultsOptions options = m_options.resultsOptions;
            if (options.viewMode == ResultsOptions.ViewMode.VerticalPairTable || options.viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                if (m_mainForm.WindowState == FormWindowState.Maximized)
                {
                    options.splitterDistanceVerticalMaximized = SplitterDistance;
                }
                if (m_mainForm.WindowState == FormWindowState.Normal)
                {
                    options.splitterDistanceVerticalNormal = SplitterDistance;
                }
            }
            if (options.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                if (m_mainForm.WindowState == FormWindowState.Maximized)
                {
                    options.splitterDistanceHorizontalMaximized = SplitterDistance;
                }
                if (m_mainForm.WindowState == FormWindowState.Normal)
                {
                    options.splitterDistanceHorizontalNormal = SplitterDistance;
                }
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (m_options.resultsOptions.IsPairTableView())
            {
                m_resultsListView.SetKeyDownEvent(e);
            }
        }

        public void UpdateResults()
        {
            if (m_options.resultsOptions.IsPairTableView())
            {
                if (ShowingDeepResults)
                    m_resultsListView?.UpdateResults(m_deepResults, true);
                else if (m_resultsListView != null)
                    m_resultsListView.UpdateResults();
            }
            else if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison)
            {
                if (m_groupComparison == null)
                    return;
                CoreResult[] results = ShowingDeepResults ? m_deepResults :
                    m_core.GetResult(0, m_core.GetResultSize()) ?? Array.Empty<CoreResult>();
                m_resultsListView.UpdateResults(results, ShowingDeepResults);
                m_groupComparison.SetGroups(ShowingDeepResults
                    ? results.GroupBy(pair => pair.group).SelectMany(ComparisonGroups.FromPairs)
                    : ComparisonGroups.FromPairs(results));
            }
            else
            {
                if (m_thumbnailGroupTable != null)
                    m_thumbnailGroupTable.UpdateGroups();
            }
            if (OnUpdateResults != null)
                OnUpdateResults();
        }

        public void ClearResults()
        {
            m_deepResults = null;
            m_groupComparison.ClearGroups();
            if (m_options.resultsOptions.IsPairTableView() || m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupComparison)
            {
                if (m_resultsListView != null)
                    m_resultsListView.ClearResults();
            }
            else if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                if (m_thumbnailGroupTable != null)
                    m_thumbnailGroupTable.ClearGroups();
            }
            if (OnUpdateResults != null)
                OnUpdateResults();
            CurrentResultChanged();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && m_groupComparison?.Parent == null)
                m_groupComparison?.Dispose();
            base.Dispose(disposing);
        }

        public void CurrentResultChanged()
        {
            if (OnCurrentResultChanged != null)
                OnCurrentResultChanged();
        }

        public void SelectedResultsChanged()
        {
            if (OnSelectedResultsChanged != null)
                OnSelectedResultsChanged();
        }
    }
}
