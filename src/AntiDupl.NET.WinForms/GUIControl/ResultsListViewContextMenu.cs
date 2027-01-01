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
using System.ComponentModel;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Контекстное меню для списка дубликатов.
    /// </summary>
    public class ResultsListViewContextMenu : ContextMenuStrip
    {
        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_coreOptions;
        private MainSplitContainer m_mainSplitContainer;

        private ToolStripMenuItem m_deleteDefectItem;
        private ToolStripMenuItem m_deleteFirstItem;
        private ToolStripMenuItem m_deleteSecondItem;
        private ToolStripMenuItem m_deleteBothItem;
        private ToolStripMenuItem m_renameFirstToSecond;
        private ToolStripMenuItem m_renameSecondToFirst;
        private ToolStripMenuItem m_renameFirstLikeSecond;
        private ToolStripMenuItem m_renameSecondLikeFirst;
        private ToolStripMenuItem m_moveFirstToSecond;
        private ToolStripMenuItem m_moveSecondToFirst;
        private ToolStripMenuItem m_performHintItem;
        private ToolStripMenuItem m_mistakeItem;
        private List<ToolStripMenuItem> m_removalCategoryItems = new List<ToolStripMenuItem>();
        private ToolStripMenuItem m_customRemovalCategoryItem;

        public ResultsListViewContextMenu(CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            m_core = core;
            m_options = options;
            m_coreOptions = coreOptions;
            m_mainSplitContainer = mainSplitContainer;
            InitializeComponents();
            UpdateStrings();
            OnOptionsChanged();
        }

        private void InitializeComponents()
        {
            RenderMode = ToolStripRenderMode.System;
            ThemedToolStripRenderer.Set(this);

            m_deleteDefectItem = InitFactory.MenuItem.Create("DeleteDefectsVerticalMenu", CoreDll.LocalActionType.DeleteDefect, MakeAction);
            m_deleteFirstItem = InitFactory.MenuItem.Create("DeleteFirstsVerticalMenu", CoreDll.LocalActionType.DeleteFirst, MakeAction);
            m_deleteSecondItem = InitFactory.MenuItem.Create("DeleteSecondsVerticalMenu", CoreDll.LocalActionType.DeleteSecond, MakeAction);
            m_deleteBothItem = InitFactory.MenuItem.Create("DeleteBothesVerticalMenu", CoreDll.LocalActionType.DeleteBoth, MakeAction);

            m_renameFirstToSecond = InitFactory.MenuItem.Create("RenameFirstToSecondVerticalMenu", CoreDll.LocalActionType.RenameFirstToSecond, MakeAction);
            m_renameSecondToFirst = InitFactory.MenuItem.Create("RenameSecondToFirstVerticalMenu", CoreDll.LocalActionType.RenameSecondToFirst, MakeAction);
            m_renameFirstLikeSecond = InitFactory.MenuItem.Create("RenameFirstLikeSecondVerticalMenu", CoreDll.LocalActionType.RenameFirstLikeSecond, MakeAction);
            m_renameSecondLikeFirst = InitFactory.MenuItem.Create("RenameSecondLikeFirstVerticalMenu", CoreDll.LocalActionType.RenameSecondLikeFirst, MakeAction);
            m_moveFirstToSecond = InitFactory.MenuItem.Create("MoveFirstToSecondVerticalMenu", CoreDll.LocalActionType.MoveFirstToSecond, MakeAction);
            m_moveSecondToFirst = InitFactory.MenuItem.Create("MoveSecondToFirstVerticalMenu", CoreDll.LocalActionType.MoveSecondToFirst, MakeAction);

            m_performHintItem = InitFactory.MenuItem.Create("PerformHintMenu", CoreDll.LocalActionType.PerformHint, MakeAction);
            m_mistakeItem = InitFactory.MenuItem.Create("MistakesMenu", CoreDll.LocalActionType.Mistake, MakeAction);

            foreach (RemovalCategory category in RemovalCategories.All)
            {
                m_removalCategoryItems.Add(InitFactory.MenuItem.Create(null, category, MakeRemovalCategoryAction));
            }
            m_customRemovalCategoryItem = InitFactory.MenuItem.Create(null, null, MakeCustomRemovalCategoryAction);

            Opening += new CancelEventHandler(OnOpening);
            m_mainSplitContainer.OnUpdateResults += new MainSplitContainer.UpdateResultsHandler(UpdateResults);
            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
            m_options.OnChange += new Options.ChangeHandler(OnOptionsChanged);
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_deleteDefectItem.Text = s.ResultsListViewContextMenu_DeleteDefectItem_Text;
            m_deleteFirstItem.Text = s.ResultsListViewContextMenu_DeleteFirstItem_Text;
            m_deleteSecondItem.Text = s.ResultsListViewContextMenu_DeleteSecondItem_Text;
            m_deleteBothItem.Text = s.ResultsListViewContextMenu_DeleteBothItem_Text;

            m_renameFirstToSecond.Text = s.ResultsListViewContextMenu_RenameFirstToSecondIcon_ToolTip_Text;
            m_renameSecondToFirst.Text = s.ResultsListViewContextMenu_RenameSecondToFirstIcon_ToolTip_Text;
            m_renameFirstLikeSecond.Text = s.ResultsListViewContextMenu_RenameFirstLikeSecondButton_ToolTip_Text;
            m_renameSecondLikeFirst.Text = s.ResultsListViewContextMenu_RenameSecondLikeFirstButton_ToolTipText;
            m_moveFirstToSecond.Text = s.ResultsListViewContextMenu_MoveFirstToSecondButton_ToolTipText;
            m_moveSecondToFirst.Text = s.ResultsListViewContextMenu_MoveSecondToFirstButton_ToolTipText;

            m_mistakeItem.Text = s.ResultsListViewContextMenu_MistakeItem_Text;
            m_performHintItem.Text = s.ResultsListViewContextMenu_PerformHintItem_Text;

            string removalCategoryTemplate = s.ResultsListViewContextMenu_RemovalCategoryItem_Text;
            if (string.IsNullOrEmpty(removalCategoryTemplate))
                removalCategoryTemplate = "{0}";
            for (int i = 0; i < m_removalCategoryItems.Count && i < RemovalCategories.All.Count; ++i)
            {
                m_removalCategoryItems[i].Text = string.Format(removalCategoryTemplate, RemovalCategories.All[i].Name);
            }
            m_customRemovalCategoryItem.Text = s.ResultsListViewContextMenu_CustomRemovalCategoryItem_Text;
        }

        private void OnOpening(object sender, EventArgs e)
        {
            Items.Clear();

            if (m_mainSplitContainer.resultsListView.GetTotalResultCount() > 0)
            {
                if (m_core.CanApply(CoreDll.ActionEnableType.Defect))
                {
                    Items.Add(m_deleteDefectItem);
                    Items.Add(new ToolStripSeparator());
                }
                if (m_core.CanApply(CoreDll.ActionEnableType.DuplPair)) //проверяется тип результата в выделенных
                {
                    Items.Add(m_deleteFirstItem);
                    Items.Add(m_deleteSecondItem);
                    Items.Add(m_renameFirstToSecond);
                    Items.Add(m_renameSecondToFirst);
                    Items.Add(m_deleteBothItem);
                    Items.Add(new ToolStripSeparator());
                    Items.Add(m_renameFirstLikeSecond);
                    Items.Add(m_renameSecondLikeFirst);
                    if (m_mainSplitContainer.resultsListView.MoveEnable())
                    {
                        Items.Add(m_moveFirstToSecond);
                        Items.Add(m_moveSecondToFirst);
                    }
                    Items.Add(new ToolStripSeparator());
                }
                if (m_core.CanApply(CoreDll.ActionEnableType.PerformHint))
                {
                    Items.Add(m_performHintItem);
                    Items.Add(new ToolStripSeparator());
                }
                if (m_core.CanApply(CoreDll.ActionEnableType.Any))
                {
                    Items.Add(m_mistakeItem);
                }
                if (m_mainSplitContainer.resultsListView.HasDuplPairResults())
                {
                    Items.Add(new ToolStripSeparator());
                    foreach (ToolStripMenuItem item in m_removalCategoryItems)
                        Items.Add(item);
                    Items.Add(m_customRemovalCategoryItem);
                }
            }
        }

        private void MakeAction(object sender, EventArgs e)
        {
            ToolStripItem item = (ToolStripItem)sender;
            CoreDll.LocalActionType action = (CoreDll.LocalActionType)item.Tag;
            m_mainSplitContainer.resultsListView.MakeAction(action, CoreDll.TargetType.Selected);
        }

        private void MakeRemovalCategoryAction(object sender, EventArgs e)
        {
            ToolStripItem item = (ToolStripItem)sender;
            RemovalCategory category = item.Tag as RemovalCategory;
            if (category != null)
                m_mainSplitContainer.resultsListView.ApplyRemovalCategoryToSelected(category);
        }

        /// <summary>
        /// Handles the "Remove smaller files of category..." item: asks the user for the
        /// category name, the file name pattern and the case sensitivity, and applies the
        /// entered category to the selected results only. The entered values are not saved
        /// anywhere - they are asked again on the next invocation.
        /// </summary>
        private void MakeCustomRemovalCategoryAction(object sender, EventArgs e)
        {
            // Nothing selected - nothing to do: no dialog at all. The core reports whether
            // at least one selected result is a duplicate pair (the same check which
            // enables the 'Delete first/second pictures in selected results' items).
            if (!m_core.CanApply(CoreDll.ActionEnableType.DuplPair))
                return;

            RemovalCategory category = null;
            using (RemovalCategoryForm form = new RemovalCategoryForm())
            {
                if (form.ShowDialog() != DialogResult.OK)
                    return;
                category = form.Category;
            }
            if (category != null)
                m_mainSplitContainer.resultsListView.ApplyRemovalCategoryToSelected(category);
        }

        private void UpdateResults()
        {
            if (m_mainSplitContainer.resultsListView != null && 
                m_mainSplitContainer.resultsListView.GetTotalResultCount() > 0)
            {
                Items.Add(new ToolStripSeparator());
            }
            else
            {
                Items.Clear();
            }
        }

        private void OnOptionsChanged()
        {
            m_mistakeItem.Enabled = m_coreOptions.advancedOptions.mistakeDataBase;
        }
        
        public void SetViewMode(ResultsOptions.ViewMode viewMode)
        {
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                m_deleteDefectItem.Image = Resources.Images.Get("DeleteDefectsVerticalMenu");
                m_deleteFirstItem.Image = Resources.Images.Get("DeleteFirstsVerticalMenu");
                m_deleteSecondItem.Image = Resources.Images.Get("DeleteSecondsVerticalMenu");
                m_renameFirstToSecond.Image = Resources.Images.Get("RenameFirstToSecondVerticalMenu");
                m_renameSecondToFirst.Image = Resources.Images.Get("RenameSecondToFirstVerticalMenu");
                m_renameFirstLikeSecond.Image = Resources.Images.Get("RenameFirstLikeSecondVerticalMenu");
                m_renameSecondLikeFirst.Image = Resources.Images.Get("RenameSecondLikeFirstVerticalMenu");
                m_moveFirstToSecond.Image = Resources.Images.Get("MoveFirstToSecondVerticalMenu");
                m_moveSecondToFirst.Image = Resources.Images.Get("MoveSecondToFirstVerticalMenu");
                m_deleteBothItem.Image = Resources.Images.Get("DeleteBothesVerticalMenu");
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                m_deleteDefectItem.Image = Resources.Images.Get("DeleteDefectsHorizontalMenu");
                m_deleteFirstItem.Image = Resources.Images.Get("DeleteFirstsHorizontalMenu");
                m_deleteSecondItem.Image = Resources.Images.Get("DeleteSecondsHorizontalMenu");
                m_renameFirstToSecond.Image = Resources.Images.Get("RenameFirstToSecondHorizontalMenu");
                m_renameSecondToFirst.Image = Resources.Images.Get("RenameSecondToFirstHorizontalMenu");
                m_renameFirstLikeSecond.Image = Resources.Images.Get("RenameFirstLikeSecondHorizontalMenu");
                m_renameSecondLikeFirst.Image = Resources.Images.Get("RenameSecondLikeFirstHorizontalMenu");
                m_moveFirstToSecond.Image = Resources.Images.Get("MoveFirstToSecondHorizontalMenu");
                m_moveSecondToFirst.Image = Resources.Images.Get("MoveSecondToFirstHorizontalMenu");
                m_deleteBothItem.Image = Resources.Images.Get("DeleteBothesHorizontalMenu");
            }
        }
    }
}
