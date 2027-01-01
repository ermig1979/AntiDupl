/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar, 2013-2015 Borisov Dmitry.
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
using System.ComponentModel;
using System.IO;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Class output result in ListView.
    /// Класс вывода результатов в ListView.
    /// </summary>
    public class ResultsListView : DataGridView
    {
        public enum ColumnsTypeVertical
        {
            Type,
            Group,
            GroupSize,
            Difference,
            Defect,
            Transform,
            Hint,
            FileName,
            FileDirectory,
            ImageSize,
            ImageType,
            Blockiness,
            Blurring,
            FileSize,
            FileTime,
            Size
        }

        public enum ColumnsTypeHorizontal
        {
            Type,
            Group,
            GroupSize,
            Difference,
            Defect,
            Transform,
            Hint,
            FirstFileName,
            FirstFileDirectory,
            FirstImageSize,
            FirstImageType,
            FirstBlockiness,
            FirstBlurring,
            FirstFileSize,
            FirstFileTime,
            SecondFileName,
            SecondFileDirectory,
            SecondImageSize,
            SecondImageType,
            SecondBlockiness,
            SecondBlurring,
            SecondFileSize,
            SecondFileTime,
            Size
        }

        private MainSplitContainer m_mainSplitContainer;
        private CoreLib m_core;
        private AntiDupl.NET.WinForms.Options m_options;
        public CoreOptions CoreOptions { get { return m_coreOptions; } } 
        private CoreOptions m_coreOptions;
        private CoreResult[] m_results;
        private ResultsOptions.ViewMode m_viewMode = ResultsOptions.ViewMode.VerticalPairTable;

        private int m_firstSelectedRowIndex = -1;
        private int m_currentRowIndex = -1;
        private int m_rowCountOnPage = 1;
        private bool m_isShiftDown = false;
        private bool m_isControlDown = false;
        private bool m_updateColumnOrder = false;
        private bool m_makeAction = false;
        private bool m_isMouseDragSelecting = false;
        private int m_firstDragSelectedRowIndex = -1;
        private int m_lastDragSelectedRowIndex = -1;
        private int m_lowestDragSelectedIndex = -1;
        private int m_highestDragSelectedIndex = -1;

        //added secret shortcut
        private bool HandleRemovalCategoryShortcut(KeyEventArgs e)
        {
            if(!e.Control || e.Alt || e.Shift)
                return false;

            string categoryName;
            if(e.KeyCode == Keys.Z)
                categoryName = "img";
            else if(e.KeyCode == Keys.X)
                categoryName = "by";
            else
                return false;

            foreach(RemovalCategory category in RemovalCategories.All)
            {
                if(string.Equals(category.Name,categoryName,StringComparison.OrdinalIgnoreCase))
                {
                    ApplyRemovalCategoryToSelected(category);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return true;
                }
            }

            return false;
        }

        ContextMenuStrip m_contextMenuStrip;
        ResultRowSetter m_resultRowSetter;

        /// <summary>
        /// Returns the lower value of the first and last drag-selected row indices.
        /// </summary>
        private int LowerDragSelectedRowIndex
        {
            get
            {
                return Math.Min(m_firstDragSelectedRowIndex, m_lastDragSelectedRowIndex);
            }
        }

        /// <summary>
        /// Returns the higher value of the first and last drag-selected row indices.
        /// </summary>
        private int HigherDragSelectedRowIndex
        {
            get
            {
                return Math.Max(m_firstDragSelectedRowIndex, m_lastDragSelectedRowIndex);
            }
        }

        public ResultsListView(CoreLib core, AntiDupl.NET.WinForms.Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            m_core = core;
            m_options = options;
            m_coreOptions = coreOptions;
            m_mainSplitContainer = mainSplitContainer;
            m_results = new CoreResult[0];
            m_resultRowSetter = new ResultRowSetter(m_options, this);
            InitializeComponents();
            if(m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                m_viewMode = ResultsOptions.ViewMode.HorizontalPairTable;
                SetViewMode(ResultsOptions.ViewMode.VerticalPairTable);
            }
            else
            {
                m_viewMode = ResultsOptions.ViewMode.VerticalPairTable;
                SetViewMode(ResultsOptions.ViewMode.HorizontalPairTable);
            }
            SetCurrentRow(0);
            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
        }

        private void InitializeComponents()
        {
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            ColumnHeadersVisible = true;
            RowHeadersVisible = false;
            CellBorderStyle = DataGridViewCellBorderStyle.Single;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            AllowUserToResizeRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToOrderColumns = true;
            this.BackgroundColor = SystemColors.Window;
            BorderStyle = ThemeColors.ResultsTableBorder;
            if (Application.IsDarkModeEnabled)
            {
                // Visual-style headers are drawn light whatever the color mode.
                EnableHeadersVisualStyles = false;
                ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
                ColumnHeadersDefaultCellStyle.ForeColor = ThemeColors.Text;
                ColumnHeadersDefaultCellStyle.SelectionBackColor = SystemColors.Control;
                ColumnHeadersDefaultCellStyle.SelectionForeColor = ThemeColors.Text;
                DefaultCellStyle.ForeColor = ThemeColors.Text;
                GridColor = SystemColors.ControlDark;
            }
            DefaultCellStyle.SelectionBackColor = ThemeColors.GridSelection;
            DefaultCellStyle.SelectionForeColor = ThemeColors.GridSelectionText;
            ReadOnly = true;
            ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            DoubleBuffered = true;
            Location = new Point(0, 0);
            Dock = DockStyle.Fill;
            m_contextMenuStrip = new ResultsListViewContextMenu(m_core, m_options, m_coreOptions, m_mainSplitContainer);
            m_contextMenuStrip.KeyUp += new KeyEventHandler(OnContextMenuKeyUp);
        }

        public void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            Columns[(int)ColumnsTypeVertical.Type].Name = s.ResultsListView_Type_Column_Text;
            Columns[(int)ColumnsTypeVertical.Group].Name = s.ResultsListView_Group_Column_Text;
            Columns[(int)ColumnsTypeVertical.GroupSize].Name = s.ResultsListView_GroupSize_Column_Text;
            Columns[(int)ColumnsTypeVertical.Difference].Name = s.ResultsListView_Difference_Column_Text;
            Columns[(int)ColumnsTypeVertical.Defect].Name = s.ResultsListView_Defect_Column_Text;
            Columns[(int)ColumnsTypeVertical.Transform].Name = s.ResultsListView_Transform_Column_Text;
            Columns[(int)ColumnsTypeVertical.Hint].Name = s.ResultsListView_Hint_Column_Text;
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                Columns[(int)ColumnsTypeVertical.FileName].Name = s.ResultsListView_FileName_Column_Text;
                Columns[(int)ColumnsTypeVertical.FileDirectory].Name = s.ResultsListView_FileDirectory_Column_Text;
                Columns[(int)ColumnsTypeVertical.ImageSize].Name = s.ResultsListView_ImageSize_Column_Text;
                Columns[(int)ColumnsTypeVertical.ImageType].Name = s.ResultsListView_ImageType_Column_Text;
                Columns[(int)ColumnsTypeVertical.Blockiness].Name = s.ResultsListView_Blockiness_Column_Text;
                Columns[(int)ColumnsTypeVertical.Blurring].Name = s.ResultsListView_Blurring_Column_Text;
                Columns[(int)ColumnsTypeVertical.FileSize].Name = s.ResultsListView_FileSize_Column_Text;
                Columns[(int)ColumnsTypeVertical.FileTime].Name = s.ResultsListView_FileTime_Column_Text;
            }
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                Columns[(int)ColumnsTypeHorizontal.FirstFileName].Name = s.ResultsListView_FirstFileName_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstFileDirectory].Name = s.ResultsListView_FirstFileDirectory_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstImageSize].Name = s.ResultsListView_FirstImageSize_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstImageType].Name = s.ResultsListView_FirstImageType_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstBlockiness].Name = s.ResultsListView_FirstBlockiness_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstBlurring].Name = s.ResultsListView_FirstBlurring_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstFileSize].Name = s.ResultsListView_FirstFileSize_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.FirstFileTime].Name = s.ResultsListView_FirstFileTime_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondFileName].Name = s.ResultsListView_SecondFileName_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondFileDirectory].Name = s.ResultsListView_SecondFileDirectory_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondImageSize].Name = s.ResultsListView_SecondImageSize_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondImageType].Name = s.ResultsListView_SecondImageType_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondBlockiness].Name = s.ResultsListView_SecondBlockiness_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondBlurring].Name = s.ResultsListView_SecondBlurring_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondFileSize].Name = s.ResultsListView_SecondFileSize_Column_Text;
                Columns[(int)ColumnsTypeHorizontal.SecondFileTime].Name = s.ResultsListView_SecondFileTime_Column_Text;
            }

            m_mainSplitContainer.UpdateResults();
        }

        public void UpdateColumnsVisibility()
        {
            m_updateColumnOrder = false;
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                for (int i = 0; i < (int)ColumnsTypeVertical.Size; i++)
                {
                    Columns[i].Visible = m_options.resultsOptions.columnOptionsVertical[i].visible;
                }
            }
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                for (int i = 0; i < (int)ColumnsTypeHorizontal.Size; i++)
                {
                    Columns[i].Visible = m_options.resultsOptions.columnOptionsHorizontal[i].visible;
                }
            }
            m_updateColumnOrder = true;
        }

        public int GetTotalResultCount()
        {
            return m_results.Length;
        }

        public int GetCurrentRowIndex()
        {
            return m_currentRowIndex;
        }

        public int GetSelectedResultCount()
        {
            int selectedResultsCount = 0;
            for (int i = 0; i < Rows.Count; i++)
            {
                DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[i];
                if (row.selected && i >= 0 && i < m_results.Length)
                {
                    selectedResultsCount++;
                }
            }
            return selectedResultsCount;
        }

        public void MakeAction(CoreDll.LocalActionType action, CoreDll.TargetType target)
        {
            m_makeAction = true;
            ProgressForm progressForm = new ProgressForm(action, target, m_core, m_options, m_coreOptions, m_mainSplitContainer);
            progressForm.Execute();
            m_makeAction = false;
        }

        public void RefreshResults()
        {
            ProgressForm progressForm = new ProgressForm(ProgressForm.Type.RefreshResults, m_core, m_options, m_coreOptions, m_mainSplitContainer);
            progressForm.Execute();
        }

        /// <summary>
        /// Меняет путь у текущей картинки на заданный.
        /// </summary>
        /// <param name="renameCurrentType"></param>
        /// <param name="newFileName">Новый путь</param>
        public void RenameCurrent(CoreDll.RenameCurrentType renameCurrentType, string newFileName)
        {
            m_makeAction = true;
            ProgressForm progressForm = new ProgressForm(renameCurrentType, newFileName, m_core, m_options, m_coreOptions, m_mainSplitContainer);
            progressForm.Execute();
            m_makeAction = false;
        }

        /// <summary>
        /// Перенести текущую группу в папку.
        /// </summary>
        /// <param name="directory"></param>
        public void MoveCurrentGroupToDirectory(string directory)
        {
            m_makeAction = true;
            ProgressForm progressForm = new ProgressForm(ProgressForm.Type.MoveCurrentGroup, directory, m_core, m_options, m_coreOptions, m_mainSplitContainer);
            progressForm.Execute();
            m_makeAction = false;
        }

        public void RenameCurrentGroupAs(string filename)
        {
            m_makeAction = true;
            ProgressForm progressForm = new ProgressForm(ProgressForm.Type.RenameCurrentGroupAs, filename, m_core, m_options, m_coreOptions, m_mainSplitContainer);
            progressForm.Execute();
            m_makeAction = false;
        }

        /// <summary>
        /// MakeAction by hotkey.
        /// </summary>
        /// <param name="hotKey"></param>
        private void MakeAction(Keys hotKey)
        {
            KeyEventArgs keyEventArgs = new KeyEventArgs(hotKey);
            if (keyEventArgs.KeyCode == Keys.ShiftKey || keyEventArgs.KeyCode == Keys.ControlKey || keyEventArgs.KeyCode == Keys.Menu)
                return;

            if (hotKey == (Keys.Z | Keys.Control) && m_core.CanApply(CoreDll.ActionEnableType.Undo))
            {
                ProgressForm progressForm = new ProgressForm(ProgressForm.Type.Undo, m_core, m_options, m_coreOptions, m_mainSplitContainer);
                progressForm.Execute();
                return;
            }

            if (hotKey == (Keys.Y | Keys.Control) && m_core.CanApply(CoreDll.ActionEnableType.Redo))
            {
                ProgressForm progressForm = new ProgressForm(ProgressForm.Type.Redo, m_core, m_options, m_coreOptions, m_mainSplitContainer);
                progressForm.Execute();
                return;
            }

            if (m_currentRowIndex >= 0 && m_currentRowIndex < m_results.Length)
            {
                if (m_results[m_currentRowIndex].type == CoreDll.ResultType.DefectImage)
                {
                    if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentDefectDelete))
                        MakeAction(CoreDll.LocalActionType.DeleteDefect, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentMistake))
                        MakeAction(CoreDll.LocalActionType.Mistake, CoreDll.TargetType.Current);
                    return;
                }
                if (m_results[m_currentRowIndex].type == CoreDll.ResultType.DuplImagePair)
                {
                    if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentDuplPairDeleteFirst))
                        MakeAction(CoreDll.LocalActionType.DeleteFirst, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentDuplPairDeleteSecond))
                        MakeAction(CoreDll.LocalActionType.DeleteSecond, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentDuplPairDeleteBoth))
                        MakeAction(CoreDll.LocalActionType.DeleteBoth, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentDuplPairRenameFirstToSecond))
                        MakeAction(CoreDll.LocalActionType.RenameFirstToSecond, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentDuplPairRenameSecondToFirst))
                        MakeAction(CoreDll.LocalActionType.RenameSecondToFirst, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.CurrentMistake))
                        MakeAction(CoreDll.LocalActionType.Mistake, CoreDll.TargetType.Current);
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.ShowNeighbours))
                        m_options.resultsOptions.ShowNeighboursImages = !m_options.resultsOptions.ShowNeighboursImages;
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.OpenImageDiff))
                    {
                        var result = m_results[m_currentRowIndex];
                        ImageDiffOpener.OpenFiles(result.first.path, result.second.path, m_options.imageDiffExecutablePath, m_options.imageDiffExecutableArguments);
                    }
                    else if (hotKey == m_options.hotKeyOptions.Get(HotKeyOptions.Action.OpenImageDiff2)
                        && !string.IsNullOrEmpty(m_options.imageDiff2ExecutablePath))
                    {
                        var result = m_results[m_currentRowIndex];
                        ImageDiffOpener.OpenFiles(result.first.path, result.second.path, m_options.imageDiff2ExecutablePath, m_options.imageDiff2ExecutableArguments);
                    }
                    return;
                }
            }
        }

        public void UpdateResults()
        {
            GetResults();
            UpdateRows();
            Invalidate();
        }

        public void ClearResults()
        {
            m_results = new CoreResult[0];
            Rows.Clear();
            RowCount = 1;
            m_currentRowIndex = 0;
        }

        private void GetResults()
        {
            uint resultSize = m_core.GetResultSize();
            if (resultSize == 0)
            {
                m_results = new CoreResult[0];
                return;
            }
            m_results = m_core.GetResult(0, resultSize);
        }

        private void UpdateRows()
        {
            if (m_results.Length == 0)
            {
                Rows.Clear();
                RowCount = 1;
                SetCurrentRow(0);
            }
            else
            {
                if (m_results.Length < RowCount - 1000)//rows are removed very slowly!!!
                    Rows.Clear();
                RowCount = m_results.Length;

                bool[] selection = m_core.GetSelection(0, (uint)m_results.Length);

                for (int i = 0; i < Rows.Count; i++)
                {
                    DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[i];
                    row.updated = false;
                    if (selection != null)
                        row.selected = selection[i];
                }
                int current = m_core.GetCurrent();
                if (current != -1)
                {
                    SetCurrentRow(current);
                }
                else
                {
                    SetCurrentRow(0);
                    SetRowSelection(0, 1, true);
                }
            }
        }

        protected override void OnRowPrePaint(DataGridViewRowPrePaintEventArgs e)
        {
            int index = e.RowIndex;
            DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[index];
            if (!row.updated && index >= 0 && index < m_results.Length)
            {
                m_resultRowSetter.Set(m_results[index], row);
                row.updated = true;
            }
            row.current = (index == m_currentRowIndex);
            base.OnRowPrePaint(e);
        }

        protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e)
        {
            DataGridViewColumn dataGridViewColumn = Columns[e.ColumnIndex];

            CoreDll.SortType sortType = CoreDll.SortType.ByType;
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                switch ((ColumnsTypeVertical)e.ColumnIndex)
                {
                    case ColumnsTypeVertical.Type:
                        sortType = CoreDll.SortType.ByType;
                        break;
                    case ColumnsTypeVertical.Group:
                        sortType = CoreDll.SortType.ByGroup;
                        break;
                    case ColumnsTypeVertical.GroupSize:
                        sortType = CoreDll.SortType.ByGroupSize;
                        break;
                    case ColumnsTypeVertical.Difference:
                        sortType = CoreDll.SortType.ByDifference;
                        break;
                    case ColumnsTypeVertical.Defect:
                        sortType = CoreDll.SortType.ByDefect;
                        break;
                    case ColumnsTypeVertical.Transform:
                        sortType = CoreDll.SortType.ByTransform;
                        break;
                    case ColumnsTypeVertical.Hint:
                        sortType = CoreDll.SortType.ByHint;
                        break;
                    case ColumnsTypeVertical.FileName:
                        sortType = CoreDll.SortType.BySortedName;
                        break;
                    case ColumnsTypeVertical.FileDirectory:
                        sortType = CoreDll.SortType.BySortedDirectory;
                        break;
                    case ColumnsTypeVertical.ImageSize:
                        sortType = CoreDll.SortType.BySortedArea;
                        break;
                    case ColumnsTypeVertical.ImageType:
                        sortType = CoreDll.SortType.BySortedType;
                        break;
                    case ColumnsTypeVertical.Blockiness:
                        sortType = CoreDll.SortType.BySortedBlockiness;
                        break;
                    case ColumnsTypeVertical.Blurring:
                        sortType = CoreDll.SortType.BySortedBlurring;
                        break;
                    case ColumnsTypeVertical.FileSize:
                        sortType = CoreDll.SortType.BySortedSize;
                        break;
                    case ColumnsTypeVertical.FileTime:
                        sortType = CoreDll.SortType.BySortedTime;
                        break;
                }
            }
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                switch ((ColumnsTypeHorizontal)e.ColumnIndex)
                {
                    case ColumnsTypeHorizontal.Type:
                        sortType = CoreDll.SortType.ByType;
                        break;
                    case ColumnsTypeHorizontal.Group:
                        sortType = CoreDll.SortType.ByGroup;
                        break;
                    case ColumnsTypeHorizontal.GroupSize:
                        sortType = CoreDll.SortType.ByGroupSize;
                        break;
                    case ColumnsTypeHorizontal.Difference:
                        sortType = CoreDll.SortType.ByDifference;
                        break;
                    case ColumnsTypeHorizontal.Defect:
                        sortType = CoreDll.SortType.ByDefect;
                        break;
                    case ColumnsTypeHorizontal.Transform:
                        sortType = CoreDll.SortType.ByTransform;
                        break;
                    case ColumnsTypeHorizontal.Hint:
                        sortType = CoreDll.SortType.ByHint;
                        break;
                    case ColumnsTypeHorizontal.FirstFileName:
                        sortType = CoreDll.SortType.ByFirstName;
                        break;
                    case ColumnsTypeHorizontal.FirstFileDirectory:
                        sortType = CoreDll.SortType.ByFirstDirectory;
                        break;
                    case ColumnsTypeHorizontal.FirstImageSize:
                        sortType = CoreDll.SortType.ByFirstArea;
                        break;
                    case ColumnsTypeHorizontal.FirstImageType:
                        sortType = CoreDll.SortType.ByFirstType;
                        break;
                    case ColumnsTypeHorizontal.FirstFileSize:
                        sortType = CoreDll.SortType.ByFirstSize;
                        break;
                    case ColumnsTypeHorizontal.FirstBlockiness:
                        sortType = CoreDll.SortType.ByFirstBlockiness;
                        break;
                    case ColumnsTypeHorizontal.FirstBlurring:
                        sortType = CoreDll.SortType.ByFirstBlurring;
                        break;
                    case ColumnsTypeHorizontal.FirstFileTime:
                        sortType = CoreDll.SortType.ByFirstTime;
                        break;
                    case ColumnsTypeHorizontal.SecondFileName:
                        sortType = CoreDll.SortType.BySecondName;
                        break;
                    case ColumnsTypeHorizontal.SecondFileDirectory:
                        sortType = CoreDll.SortType.BySecondDirectory;
                        break;
                    case ColumnsTypeHorizontal.SecondImageSize:
                        sortType = CoreDll.SortType.BySecondArea;
                        break;
                    case ColumnsTypeHorizontal.SecondImageType:
                        sortType = CoreDll.SortType.BySecondType;
                        break;
                    case ColumnsTypeHorizontal.SecondFileSize:
                        sortType = CoreDll.SortType.BySecondSize;
                        break;
                    case ColumnsTypeHorizontal.SecondBlockiness:
                        sortType = CoreDll.SortType.BySecondBlockiness;
                        break;
                    case ColumnsTypeHorizontal.SecondBlurring:
                        sortType = CoreDll.SortType.BySecondBlurring;
                        break;
                    case ColumnsTypeHorizontal.SecondFileTime:
                        sortType = CoreDll.SortType.BySecondTime;
                        break;
                }
            }

            ListSortDirection direction = ListSortDirection.Ascending;
            switch (dataGridViewColumn.HeaderCell.SortGlyphDirection)
            {
                case SortOrder.None:
                    direction = ListSortDirection.Ascending;
                    dataGridViewColumn.HeaderCell.SortGlyphDirection = SortOrder.Ascending;
                    break;
                case SortOrder.Ascending:
                    direction = ListSortDirection.Descending;
                    dataGridViewColumn.HeaderCell.SortGlyphDirection = SortOrder.Descending;
                    break;
                case SortOrder.Descending:
                    direction = ListSortDirection.Ascending;
                    dataGridViewColumn.HeaderCell.SortGlyphDirection = SortOrder.Ascending;
                    break;
            }

            for (int col = 0; col < ColumnCount; col++)
                if (col != e.ColumnIndex)
                    Columns[col].HeaderCell.SortGlyphDirection = SortOrder.None;

            m_options.resultsOptions.sortTypeDefault = (int)sortType;
            m_options.resultsOptions.increasingDefault = direction == ListSortDirection.Ascending;
            m_core.SortResult(sortType, direction == ListSortDirection.Ascending);

            m_mainSplitContainer.UpdateResults();
        }

        protected override void OnColumnWidthChanged(DataGridViewColumnEventArgs e)
        {
            base.OnColumnWidthChanged(e);
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                m_options.resultsOptions.columnOptionsVertical[e.Column.Index].width = Columns[e.Column.Index].Width;
            }
            if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                m_options.resultsOptions.columnOptionsHorizontal[e.Column.Index].width = Columns[e.Column.Index].Width;
            }
        }

        protected override void OnColumnDisplayIndexChanged(DataGridViewColumnEventArgs e)
        {
            base.OnColumnDisplayIndexChanged(e);
            if (m_updateColumnOrder)
            {
                if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
                {
                    m_options.resultsOptions.columnOptionsVertical[e.Column.Index].order = Columns[e.Column.Index].DisplayIndex;
                }
                if (m_options.resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
                {
                    m_options.resultsOptions.columnOptionsHorizontal[e.Column.Index].order = Columns[e.Column.Index].DisplayIndex;
                }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            InvalidateRow(m_currentRowIndex);
            base.OnResize(e);
            m_rowCountOnPage = Math.Max(1, ClientSize.Height / RowTemplate.Height - 1);
        }

        protected override void OnScroll(ScrollEventArgs e)
        {
            InvalidateRow(m_currentRowIndex);
            base.OnScroll(e);
        }

        private void OnContextMenuKeyUp(object sender, KeyEventArgs e)
        {
            m_isShiftDown = e.Shift;
            m_isControlDown = e.Control;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            m_isShiftDown = e.Shift;
            m_isControlDown = e.Control;
            base.OnKeyUp(e);
        }

        public void SetKeyDownEvent(KeyEventArgs e)
        {
            OnKeyDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            m_isShiftDown = e.Shift;
            m_isControlDown = e.Control;
            if (m_isShiftDown)
            {
                if (m_firstSelectedRowIndex == -1)
                    m_firstSelectedRowIndex = m_currentRowIndex;
            }
            if(HandleRemovalCategoryShortcut(e))
                return;
            base.OnKeyDown(e);
            MakeAction(e.KeyData);
        }

        protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
        {
            if (e != null && e.RowIndex >= 0 && e.RowIndex < Rows.Count)
            {
                if (e.Button == MouseButtons.Left)
                {
                    SetCurrentRow(e.RowIndex);
                    SetRowSelection(false);
                    Invalidate();
                    m_isMouseDragSelecting = true;
                    m_firstDragSelectedRowIndex = e.RowIndex;
                    m_lastDragSelectedRowIndex = e.RowIndex;
                    m_lowestDragSelectedIndex = e.RowIndex;
                    m_highestDragSelectedIndex = e.RowIndex;
                }
                else if (e.Button == MouseButtons.Right)
                {
                    DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[e.RowIndex];
                    if (!m_isControlDown && !row.selected)
                    {
                        SetCurrentRow(e.RowIndex);
                        SetRowSelection(false);
                        Invalidate();
                    }
                    ContextMenuStrip = m_core.CanApply(CoreDll.ActionEnableType.Any) ? m_contextMenuStrip : null;
                }
            }
            else
            {
                ContextMenuStrip = null;
            }
            base.OnCellMouseDown(e);
        }



        protected override void OnCellMouseEnter(DataGridViewCellEventArgs e)
        {
            if (m_isMouseDragSelecting && e != null && e.RowIndex >= 0 && e.RowIndex < Rows.Count)
            {
                // Drag-select a range of grid rows
                m_lastDragSelectedRowIndex = e.RowIndex;
                m_lowestDragSelectedIndex = Math.Min(m_lowestDragSelectedIndex, e.RowIndex);
                m_highestDragSelectedIndex = Math.Max(m_highestDragSelectedIndex, e.RowIndex);
                SetCurrentRow(e.RowIndex);
                if (m_lowestDragSelectedIndex < LowerDragSelectedRowIndex)
                {
                    SetRowSelection(m_lowestDragSelectedIndex, LowerDragSelectedRowIndex, false);
                }
                if (m_highestDragSelectedIndex > HigherDragSelectedRowIndex)
                {
                    SetRowSelection(HigherDragSelectedRowIndex + 1, m_highestDragSelectedIndex + 1, false);
                }
                SetRowSelection(LowerDragSelectedRowIndex, HigherDragSelectedRowIndex + 1, true);
                this.Refresh();
                m_mainSplitContainer.SelectedResultsChanged();
            }
            base.OnCellMouseEnter(e);
        }

        protected override void OnCellMouseUp(DataGridViewCellMouseEventArgs e)
        {
            if (e != null && e.Button == MouseButtons.Left)
            {
                m_isMouseDragSelecting = false;
            }
            base.OnCellMouseUp(e);
        }

        protected override bool ProcessDataGridViewKey(KeyEventArgs e)
        {
            Keys keyData = e.KeyData;
            if (e.KeyCode == Keys.Up)
            {
                SetCurrentRow(Math.Max(0, m_currentRowIndex - 1));
                keyData = (e.Shift ? Keys.Shift : 0) | e.KeyCode;
            }
            else if (e.KeyCode == Keys.Down)
            {
                SetCurrentRow(Math.Min(m_results.Length - 1, m_currentRowIndex + 1));
                keyData = (e.Shift ? Keys.Shift : 0) | e.KeyCode;
            }
            else if (e.KeyCode == Keys.PageUp)
            {
                SetCurrentRow(Math.Max(0, m_currentRowIndex - m_rowCountOnPage));
            }
            else if (e.KeyCode == Keys.PageDown)
            {
                SetCurrentRow(Math.Min(m_results.Length - 1, m_currentRowIndex + m_rowCountOnPage));
            }
            else if (e.KeyCode == Keys.Home)
            {
                SetCurrentRow(0);
                keyData = Keys.Up | Keys.Control;
            }
            else if (e.KeyCode == Keys.End)
            {
                SetCurrentRow(m_results.Length - 1);
                keyData = Keys.Down | Keys.Control;
            }

            if (e.KeyCode == Keys.A && m_isControlDown)
            {
                SetRowSelection(true);
            }
            else
            {
                if (!m_isControlDown || m_isShiftDown)
                {
                    SetRowSelection(false);
                }
            }
            Invalidate();
            return base.ProcessDataGridViewKey(new KeyEventArgs(keyData));
        }

        private void SetCurrentRow(int index)
        {
            if (index >= 0 && index < Rows.Count)
            {
                if (m_currentRowIndex >= 0 && m_currentRowIndex < Rows.Count)
                    ((DataGridViewCustomRow)Rows[m_currentRowIndex]).current = false;
                if (m_results.Length > 0)
                {
                    ((DataGridViewCustomRow)Rows[index]).current = true;
                    m_core.SetCurrent(index);
                }
                else
                {
                    m_core.SetCurrent(-1);
                }
                m_currentRowIndex = index;

                if (m_firstSelectedRowIndex >= Rows.Count)
                    m_firstSelectedRowIndex = m_currentRowIndex;

                if (m_makeAction)
                {
                    for (int col = 0; col < Rows[index].Cells.Count; col++)
                    {
                        if (Rows[index].Cells[col].Visible)
                        {
                            CurrentCell = Rows[index].Cells[col];
                            break;
                        }
                    }
                }
                m_mainSplitContainer.CurrentResultChanged();
            }
        }

        public void SetRowSelection(bool isControlA)
        {
            if (isControlA)
            {
                SetRowSelection(0, Rows.Count, true);
            }
            else
            {
                if (m_currentRowIndex != -1)
                {
                    if (m_isShiftDown)
                    {
                        if (m_firstSelectedRowIndex == -1 || m_firstSelectedRowIndex >= Rows.Count)
                            m_firstSelectedRowIndex = m_currentRowIndex;

                        int selectionBegin = Math.Min(m_firstSelectedRowIndex, m_currentRowIndex);
                        int selectionEnd = Math.Max(m_firstSelectedRowIndex, m_currentRowIndex);
                        SetRowSelection(0, selectionBegin, false);
                        SetRowSelection(selectionBegin, selectionEnd + 1, true);
                        SetRowSelection(selectionEnd + 1, Rows.Count, false);
                    }
                    else
                    {
                        m_firstSelectedRowIndex = -1;
                        if (!m_isControlDown)
                        {
                            SetRowSelection(0, Rows.Count, false);
                        }
                        bool value = !((DataGridViewCustomRow)Rows[m_currentRowIndex]).selected;
                        SetRowSelection(m_currentRowIndex, m_currentRowIndex + 1, value);
                    }
                }
            }
            m_mainSplitContainer.SelectedResultsChanged();
        }

        private void SetRowSelection(int beginRowIndex, int endRowIndex, bool value)
        {
            for (int i = beginRowIndex; i < endRowIndex; i++)
            {
                DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[i];
                row.selected = value;
            }
            m_core.SetSelection((UInt32)beginRowIndex, (UInt32)(endRowIndex - beginRowIndex), value);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (CanFocus)
            {
                Focus();
            }
        }

        public void SetViewMode(ResultsOptions.ViewMode viewMode)
        {
            if (m_viewMode != viewMode)
            {
                m_viewMode = viewMode;
                m_updateColumnOrder = false;
                SetColumns(viewMode);
                UpdateStrings();
                UpdateColumnsVisibility();
                ((ResultsListViewContextMenu)m_contextMenuStrip).SetViewMode(viewMode);
                m_updateColumnOrder = true;
            }
        }

        private void SetColumns(ResultsOptions.ViewMode viewMode)
        {
            Rows.Clear();
            RowCount = 1;
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                ColumnCount = (int)ColumnsTypeVertical.Size;
                for (int i = 0; i < (int)ColumnsTypeVertical.Size; i++)
                {
                    Columns[i].Name = ((ColumnsTypeVertical)i).ToString();
                    Columns[i].SortMode = DataGridViewColumnSortMode.Programmatic;
                    Columns[i].Width = m_options.resultsOptions.columnOptionsVertical[i].width;
                    Columns[i].DisplayIndex = m_options.resultsOptions.columnOptionsVertical[i].order;
                }
                Rows[0].Cells[0] = new DataGridViewDoubleTextBoxCell("0", "0");
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                ColumnCount = (int)ColumnsTypeHorizontal.Size;
                for (int i = 0; i < (int)ColumnsTypeHorizontal.Size; i++)
                {
                    Columns[i].Name = ((ColumnsTypeHorizontal)i).ToString();
                    Columns[i].SortMode = DataGridViewColumnSortMode.Programmatic;
                    Columns[i].Width = m_options.resultsOptions.columnOptionsHorizontal[i].width;
                    Columns[i].DisplayIndex = m_options.resultsOptions.columnOptionsHorizontal[i].order;
                }
                Rows[0].Cells[0] = new DataGridViewTextBoxCell();
                Rows[0].Cells[0].Value = "0";
            }
            RowTemplate = new DataGridViewCustomRow();
            RowTemplate.Height = Rows[0].Cells[0].PreferredSize.Height;
            Rows.Clear();
            UpdateRows();
        }

        public override DataObject GetClipboardContent()
        {
            DataObject dataObject = new DataObject();
            if (m_results.Length > 0)
            {
                ClipboardContentBuilder builder = new ClipboardContentBuilder(m_options.resultsOptions);
                for (int i = 0; i < Rows.Count; i++)
                {
                    DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[i];
                    if (row.selected)
                        builder.Add(m_results[i]);
                }
                dataObject.SetText(builder.ToString());
            }
            return dataObject;
        }

        public CoreResult GetCurrentResult()
        {
            if (m_currentRowIndex < m_results.Length && m_currentRowIndex >= 0)
                return m_results[m_currentRowIndex];
            return null;
        }

        public bool MoveEnable()
        {
            bool moveEnable = false;
            if (m_results.Length > 0)
            {
                for (int i = 0; i < Rows.Count; i++)
                {
                    DataGridViewCustomRow row = (DataGridViewCustomRow)Rows[i];
                    if (row.selected)
                    {
                        if (String.IsNullOrEmpty(m_results[i].second.path))
                            return false;
                        if (!Path.GetDirectoryName(m_results[i].first.path).Equals(Path.GetDirectoryName(m_results[i].second.path)))
                        {
                            moveEnable = true;
                            break;
                        }
                    }
                }
            }
            return moveEnable;
        }

        /// <summary>
        /// Returns true if the results list currently contains at least one duplicate
        /// pair. Defect images are not eligible for removal categories, so a list with
        /// only defect results returns false.
        /// </summary>
        public bool HasDuplPairResults()
        {
            for (int i = 0; i < m_results.Length; ++i)
            {
                if (m_results[i].type == CoreDll.ResultType.DuplImagePair)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Applies the given removal category to ALL duplicate pair results currently
        /// held by the results list (not only to the selected rows). Defect results are
        /// ignored.
        ///
        /// For every duplicate pair whose file name matches the category pattern and
        /// that is strictly smaller than its partner in both the file size and the pixel
        /// area, the matching file is deleted. Deletion goes through the core (the same
        /// undo/redo backed action used by the regular delete menu items), so the file
        /// is moved to the Recycle Bin and stays recoverable.
        ///
        /// Each pair is processed independently: an unexpected exception or a failed
        /// core call for one pair is recorded as a failure and does NOT abort the rest
        /// of the batch. When the run finishes a summary is shown to the user and the
        /// reasons of the failed items are written to the removal category log.
        /// </summary>
        public void ApplyRemovalCategory(RemovalCategory category)
        {
            ApplyRemovalCategory(category, null);
        }

        /// <summary>
        /// Applies the given removal category to the SELECTED duplicate pair results only.
        ///
        /// The rows which are selected in the results table at the moment of the call
        /// (the core keeps the selection flags of the results, so the same selection is
        /// used by 'Delete first pictures in selected results' and other actions) define
        /// which duplicate pairs are processed. Unselected pairs are never touched and
        /// defect results are always ignored.
        ///
        /// When no row is selected the method does nothing at all: no file is deleted and
        /// no message is shown to the user.
        ///
        /// The matching and the size/dimension conditions are the same as the ones used
        /// by <see cref="ApplyRemovalCategory(RemovalCategory)"/> because the very same
        /// code is applied to the filtered result list.
        /// </summary>
        public void ApplyRemovalCategoryToSelected(RemovalCategory category)
        {
            if (category == null)
                return;

            HashSet<string> selectedPairs = CollectSelectedDuplPairKeys();
            if (selectedPairs.Count == 0)
                return; // Nothing is selected: the operation must do nothing.

            ApplyRemovalCategory(category, selectedPairs);
        }

        /// <summary>
        /// Collects the keys (see <see cref="MakePairKey"/>) of the duplicate pair results
        /// which are selected right now. Selected defect results are skipped because they
        /// are never handled by removal categories.
        /// </summary>
        private HashSet<string> CollectSelectedDuplPairKeys()
        {
            HashSet<string> keys = new HashSet<string>();
            try
            {
                uint resultSize = m_core.GetResultSize();
                if (resultSize == 0)
                    return keys;

                CoreResult[] results = m_core.GetResult(0, resultSize);
                if (results == null)
                    return keys;

                bool[] selection = m_core.GetSelection(0, (uint)results.Length);
                if (selection == null)
                    return keys;

                for (int i = 0; i < results.Length && i < selection.Length; ++i)
                {
                    if (!selection[i])
                        continue;
                    CoreResult result = results[i];
                    if (result == null || result.type != CoreDll.ResultType.DuplImagePair)
                        continue;
                    if (result.first == null || result.second == null)
                        continue;
                    keys.Add(MakePairKey(result));
                }
            }
            catch (Exception exception)
            {
                // Without a reliable list of the selected pairs nothing may be deleted.
                keys.Clear();
                System.Diagnostics.Trace.WriteLine(string.Format("Reading the selected results failed: {0}", DescribeException(exception)));
            }
            return keys;
        }

        /// <summary>
        /// Builds the identifier of a duplicate pair result which is stable while the
        /// core compacts the result list after a deletion.
        /// </summary>
        private static string MakePairKey(CoreResult result)
        {
            return result.first.path + "\n" + result.second.path;
        }

        /// <summary>
        /// Common implementation of the removal categories. When selectedPairs is null
        /// the whole results list is processed, otherwise only the duplicate pairs whose
        /// key is contained in selectedPairs are eligible.
        /// </summary>
        private void ApplyRemovalCategory(RemovalCategory category, HashSet<string> selectedPairs)
        {
            if (category == null)
                return;

            int removedCount = 0;
            List<string> failures = new List<string>();

            // The regular delete actions push the current options into the core before
            // they change anything (see ProgressForm.CoreThreadTask). This is what makes
            // the core use the configured undo queue size and the 'delete to the recycle
            // bin' setting, so the removal categories must do the same - otherwise a
            // deletion could be irreversible.
            try
            {
                m_coreOptions.Set(m_core, m_options.onePath);
            }
            catch (Exception exception)
            {
                // Without the current options nothing may be deleted.
                failures.Add(string.Format("Applying the core options failed: {0}", DescribeException(exception)));
                LogRemovalCategoryFailures(category, failures);
                ShowRemovalCategorySummary(category, removedCount, failures);
                return;
            }

            // The core compacts the result list after every successful deletion, so
            // indices shift and the list must be read again after each delete. The
            // "attempted" set prevents an endless loop when a deletion cannot be done
            // (for example the file is locked or already gone).
            HashSet<string> attempted = new HashSet<string>();

            while (true)
            {
                uint resultSize;
                CoreResult[] results;
                try
                {
                    resultSize = m_core.GetResultSize();
                    if (resultSize == 0)
                        break;
                    results = m_core.GetResult(0, resultSize);
                }
                catch (Exception exception)
                {
                    // The result list cannot be read any more, so no further progress is
                    // possible: stop the batch but keep the failures collected so far.
                    failures.Add(string.Format("Reading the result list failed: {0}", DescribeException(exception)));
                    break;
                }

                if (results == null)
                    break;

                int candidateIndex = -1;
                RemovalCategoryPosition candidatePosition = RemovalCategoryPosition.None;
                string candidateKey = null;
                string candidatePath = null;

                for (int i = 0; i < results.Length; ++i)
                {
                    CoreResult result = results[i];
                    if (result == null)
                        continue;
                    if (result.type != CoreDll.ResultType.DuplImagePair) // defect results are skipped
                        continue;
                    if (result.first == null || result.second == null)
                        continue;

                    string key = MakePairKey(result);
                    if (selectedPairs != null && !selectedPairs.Contains(key)) // only selected rows
                        continue;
                    if (attempted.Contains(key))
                        continue;

                    RemovalCategoryPosition position;
                    try
                    {
                        position = category.Evaluate(
                            GetPathFileName(result.first.path), result.first.size, GetImageArea(result.first),
                            GetPathFileName(result.second.path), result.second.size, GetImageArea(result.second));
                    }
                    catch (Exception exception)
                    {
                        // A malformed pair must not abort the batch: remember it and move on.
                        attempted.Add(key);
                        failures.Add(string.Format("{0}: {1}", DescribePair(result), DescribeException(exception)));
                        continue;
                    }

                    if (position != RemovalCategoryPosition.None)
                    {
                        candidateIndex = i;
                        candidatePosition = position;
                        candidateKey = key;
                        candidatePath = position == RemovalCategoryPosition.First
                            ? result.first.path
                            : result.second.path;
                        break;
                    }
                }

                if (candidateIndex < 0)
                    break;

                // Try each candidate pair at most once.
                attempted.Add(candidateKey);

                try
                {
                    if (!m_core.SetCurrent(candidateIndex))
                    {
                        failures.Add(string.Format("{0}: the pair could not be selected in the core", candidatePath));
                        continue;
                    }

                    CoreDll.LocalActionType action = candidatePosition == RemovalCategoryPosition.First
                        ? CoreDll.LocalActionType.DeleteFirst
                        : CoreDll.LocalActionType.DeleteSecond;

                    if (m_core.ApplyToResult(action, CoreDll.TargetType.Current))
                    {
                        ++removedCount;
                    }
                    else
                    {
                        // The engine declined the deletion (for example the file is locked).
                        failures.Add(string.Format("{0}: the engine did not delete the file", candidatePath));
                    }
                }
                catch (Exception exception)
                {
                    // An unexpected failure (for example a P/Invoke or marshalling error)
                    // is isolated to this pair; the rest of the batch keeps running.
                    failures.Add(string.Format("{0}: {1}", candidatePath, DescribeException(exception)));
                }
            }

            // Delete the temporary (hidden) files of the undo stages which were dropped
            // from the undo queue. The regular action path does the same after every
            // action (see ProgressForm.CoreThreadTask). It must never break the operation.
            try
            {
                m_core.Clear(CoreDll.FileType.Temporary);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.WriteLine(string.Format("Clearing the temporary files failed: {0}", DescribeException(exception)));
            }

            m_mainSplitContainer.UpdateResults();
            LogRemovalCategoryFailures(category, failures);
            ShowRemovalCategorySummary(category, removedCount, failures);
        }

        /// <summary>
        /// Shows the "X removed, Y skipped/failed" summary of the last removal category run.
        /// When there are failures, up to five of them are listed as well. This is an
        /// informational message (a single OK button); it is never a confirmation prompt.
        /// </summary>
        private void ShowRemovalCategorySummary(RemovalCategory category, int removedCount, List<string> failures)
        {
            int failedCount = failures != null ? failures.Count : 0;
            Strings s = Resources.Strings.Current;

            string title = s != null ? s.ResultsListViewContextMenu_RemovalCategorySummary_Title : null;
            if (string.IsNullOrEmpty(title))
                title = "Removal category";

            string template = s != null ? s.ResultsListViewContextMenu_RemovalCategorySummary_Text : null;
            if (string.IsNullOrEmpty(template))
                template = "Category \"{0}\": {1} file(s) removed, {2} skipped/failed.";

            StringBuilder message = new StringBuilder();
            message.Append(string.Format(template, category.Name, removedCount, failedCount));

            if (failedCount > 0)
            {
                string failuresHeader = s != null ? s.ResultsListViewContextMenu_RemovalCategoryFailures_Text : null;
                if (string.IsNullOrEmpty(failuresHeader))
                    failuresHeader = "Skipped/failed items:";

                message.Append(Environment.NewLine);
                message.Append(Environment.NewLine);
                message.Append(failuresHeader);

                const int maxShown = 5;
                int shown = Math.Min(failedCount, maxShown);
                for (int i = 0; i < shown; ++i)
                {
                    message.Append(Environment.NewLine);
                    message.Append(failures[i]);
                }
                if (failedCount > shown)
                {
                    message.Append(Environment.NewLine);
                    message.Append(string.Format("... and {0} more (see the log).", failedCount - shown));
                }
            }

            MessageBox.Show(
                message.ToString(),
                title,
                MessageBoxButtons.OK,
                failedCount > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        /// <summary>
        /// Appends the reasons of the failed items of the last removal category run to the
        /// removal category log so that a failure can be investigated later. Logging never
        /// breaks the operation.
        /// </summary>
        private static void LogRemovalCategoryFailures(RemovalCategory category, List<string> failures)
        {
            if (failures == null || failures.Count == 0)
                return;

            foreach (string failure in failures)
                System.Diagnostics.Trace.WriteLine(string.Format("Removal category \"{0}\": {1}", category.Name, failure));

            try
            {
                using (StreamWriter writer = File.AppendText(Resources.Logs.RemovalCategory))
                {
                    writer.WriteLine("---------------------------------------------------------------");
                    writer.WriteLine(string.Format("Removal category \"{0}\" at {1}", category.Name, DateTime.Now.ToString()));
                    foreach (string failure in failures)
                        writer.WriteLine(failure);
                }
            }
            catch (Exception exception)
            {
                // Logging must never break the operation.
                System.Diagnostics.Trace.WriteLine(string.Format("Removal category log failed: {0}", exception.Message));
            }
        }

        private static string DescribePair(CoreResult result)
        {
            string firstName = result.first != null ? result.first.path : "?";
            string secondName = result.second != null ? result.second.path : "?";
            return string.Format("{0} <-> {1}", firstName, secondName);
        }

        private static string DescribeException(Exception exception)
        {
            if (exception == null)
                return "unknown error";
            return string.Format("{0}: {1}", exception.GetType().Name, exception.Message);
        }

        private static string GetPathFileName(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;
            return Path.GetFileName(path);
        }

        private static ulong GetImageArea(CoreImageInfo imageInfo)
        {
            return (ulong)imageInfo.width * (ulong)imageInfo.height;
        }
    }
}
