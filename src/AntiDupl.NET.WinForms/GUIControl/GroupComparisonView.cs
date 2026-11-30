using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    internal sealed class GroupComparisonView : Panel
    {
        private readonly CoreLib m_core;
        private readonly Action m_refreshResults;
        private readonly GroupComparisonCanvas m_top = new();
        private readonly GroupComparisonCanvas m_bottom = new();
        private readonly ToolStripComboBox m_groupSelector = new()
        {
            DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 148, Overflow = ToolStripItemOverflow.Never
        };
        private readonly ToolStripButton m_previous = new("‹") { Overflow = ToolStripItemOverflow.Never };
        private readonly ToolStripButton m_next = new("›") { Overflow = ToolStripItemOverflow.Never };
        private readonly ToolStripButton m_fit = new();
        private readonly ToolStripButton m_actualSize = new("100 %");
        private readonly ToolStripButton m_recycle = new();
        private readonly ToolStripButton m_toggleList = new() { Overflow = ToolStripItemOverflow.Never };
        private readonly ToolStripButton m_deleteTop = ActionButton("DeleteFirstVerticalButton");
        private readonly ToolStripButton m_deleteBottom = ActionButton("DeleteSecondVerticalButton");
        private readonly ToolStripButton m_deleteBoth = ActionButton("DeleteBothVerticalButton");
        private readonly ToolStripButton m_mistake = ActionButton("MistakeButton");
        private readonly Button m_star = new() { AutoSize = true };
        private readonly Label m_topName = new() { AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label m_bottomName = new() { AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly CheckBox m_markTop = new() { AutoSize = true, Anchor = AnchorStyles.Right };
        private readonly CheckBox m_markBottom = new() { AutoSize = true, Anchor = AnchorStyles.Right };
        private readonly FlowLayoutPanel m_thumbnails = new()
        {
            Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(3), Margin = Padding.Empty
        };
        private readonly Label m_empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
        private readonly TableLayoutPanel m_pictures = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly ToolTip m_tips = new();
        private readonly Queue<Thumbnail> m_pendingThumbnails = new();
        private readonly System.Windows.Forms.Timer m_thumbnailTimer = new() { Interval = 15 };
        private readonly System.Windows.Forms.Timer m_thumbnailClickTimer = new() { Interval = SystemInformation.DoubleClickTime };
        private Thumbnail m_clickedThumbnail;
        private CoreImageInfo m_previousCandidate;
        private readonly HashSet<string> m_recycledPaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ComparisonGroup> m_savedGroups = new(StringComparer.OrdinalIgnoreCase);

        private ComparisonGroup m_group;
        private bool m_syncingControls;
        private bool m_listVisible;
        private CoreImageInfo[][] m_groups = Array.Empty<CoreImageInfo[]>();
        public event Action ToggleList;
        public Func<CoreImageInfo, CoreImageInfo, CoreDll.LocalActionType, bool> ApplyPairAction { get; set; }
        public Action<string> ReportFileAction { get; set; }
        internal ToolStripItem[] ToolbarItems { get; }

        private static Strings Texts => Resources.Strings.Current;

        private static ToolStripButton ActionButton(string icon) => new()
        {
            Image = Resources.Images.Get(icon),
            ImageScaling = ToolStripItemImageScaling.None,
            DisplayStyle = ToolStripItemDisplayStyle.Image
        };

        public GroupComparisonView(CoreLib core, Action refreshResults)
        {
            m_core = core;
            m_refreshResults = refreshResults;
            Dock = DockStyle.Fill;

            ToolbarItems = new ToolStripItem[] {
                new ToolStripSeparator(), m_previous, m_groupSelector, m_next, m_fit, m_actualSize,
                m_toggleList, m_deleteTop, m_deleteBottom, m_deleteBoth, m_mistake, m_recycle
            };
            m_thumbnails.ClientSizeChanged += (_, _) => SizeThumbnailTiles();

            m_pictures.ColumnCount = 2;
            m_pictures.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            m_pictures.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            m_pictures.RowCount = 2;
            m_pictures.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            m_pictures.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            m_pictures.Controls.Add(CreatePreview(m_top, m_topName, m_markTop), 0, 0);
            m_pictures.Controls.Add(CreatePreview(m_bottom, m_bottomName, m_markBottom, m_star), 0, 1);
            m_pictures.Controls.Add(m_thumbnails, 1, 0);
            m_pictures.SetRowSpan(m_thumbnails, 2);

            Controls.Add(m_pictures);
            Controls.Add(m_empty);

            m_groupSelector.SelectedIndexChanged += (_, _) =>
            {
                if (!m_syncingControls)
                    ShowGroup((ComparisonGroup)m_groupSelector.SelectedItem);
            };
            m_previous.Click += (_, _) => m_groupSelector.SelectedIndex--;
            m_next.Click += (_, _) => m_groupSelector.SelectedIndex++;
            m_fit.Click += (_, _) => FitImages();
            m_actualSize.Click += (_, _) => SetView(1f, m_top.Center);
            m_star.Click += (_, _) => PromoteCandidate();
            m_recycle.Click += (_, _) => RecycleMarked();
            m_toggleList.Click += (_, _) => ToggleList?.Invoke();
            m_deleteTop.Click += (_, _) => DeletePairImages(CoreDll.LocalActionType.DeleteFirst, m_group.Reference.path);
            m_deleteBottom.Click += (_, _) => DeletePairImages(CoreDll.LocalActionType.DeleteSecond, m_group.Candidate.path);
            m_deleteBoth.Click += (_, _) => DeletePairImages(CoreDll.LocalActionType.DeleteBoth, m_group.Reference.path, m_group.Candidate.path);
            m_mistake.Click += (_, _) => ApplyPairAction?.Invoke(m_group.Reference, m_group.Candidate, CoreDll.LocalActionType.Mistake);
            m_top.ViewChanged += (zoom, center) => SetView(zoom, center);
            m_bottom.ViewChanged += (zoom, center) => SetView(zoom, center);
            m_top.ImageOpened += () => OpenImage(m_group?.Reference);
            m_bottom.ImageOpened += () => OpenImage(m_group?.Candidate);
            m_markTop.CheckedChanged += (_, _) => SetMarked(m_group?.Reference, m_markTop.Checked);
            m_markBottom.CheckedChanged += (_, _) => SetMarked(m_group?.Candidate, m_markBottom.Checked);
            m_thumbnailTimer.Tick += (_, _) => LoadNextThumbnail();
            m_thumbnailClickTimer.Tick += (_, _) => FinishThumbnailClick();

            Resources.Strings.OnCurrentChange += UpdateStrings;
            UpdateStrings();
            ShowGroup(null);
        }

        private static Control CreatePreview(GroupComparisonCanvas canvas, Label name, CheckBox mark, Button star = null)
        {
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(2), ColumnCount = 1, RowCount = 2 };
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var caption = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, Padding = new Padding(4, 0, 2, 0),
                ColumnCount = 3
            };
            caption.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            caption.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            caption.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            caption.Controls.Add(name, 0, 0);
            caption.Controls.Add(mark, 1, 0);
            if (star != null)
                caption.Controls.Add(star, 2, 0);
            panel.Controls.Add(canvas, 0, 0);
            panel.Controls.Add(caption, 0, 1);
            return panel;
        }

        public void SetGroups(IEnumerable<CoreImageInfo[]> groups)
        {
            m_groups = groups.ToArray();
            UpdateGroups();
        }

        public void SetListVisible(bool visible)
        {
            m_listVisible = visible;
            m_toggleList.Checked = visible;
            m_toggleList.Text = Texts.GroupComparison_List;
            m_toggleList.ToolTipText = visible ? Texts.GroupComparison_HideList : Texts.GroupComparison_ShowList;
            m_toggleList.AccessibleName = m_toggleList.ToolTipText;
        }

        public void ShowPair(CoreResult result)
        {
            var path = StringComparer.OrdinalIgnoreCase;
            if (result?.first == null || result.second == null)
                return;
            foreach (ComparisonGroup group in m_groupSelector.Items)
            {
                CoreImageInfo first = group.Images.FirstOrDefault(image => path.Equals(image.path, result.first.path));
                CoreImageInfo second = group.Images.FirstOrDefault(image => path.Equals(image.path, result.second.path));
                if (first == null || second == null)
                    continue;
                group.Reference = first;
                group.Candidate = second;
                if (m_groupSelector.SelectedItem == group)
                    ShowGroup(group);
                else
                    m_groupSelector.SelectedItem = group;
                return;
            }
        }

        private void UpdateGroups()
        {
            var visible = new List<ComparisonGroup>();
            foreach (CoreImageInfo[] group in m_groups)
            {
                var images = group.Where(image => image != null
                        && !string.IsNullOrEmpty(image.path) && !m_recycledPaths.Contains(image.path))
                    .DistinctBy(image => image.path, StringComparer.OrdinalIgnoreCase).ToArray();
                if (images == null || images.Length < 2)
                    continue;

                string key = GroupKey(images);
                if (!m_savedGroups.TryGetValue(key, out ComparisonGroup entry))
                {
                    entry = new ComparisonGroup(images);
                    m_savedGroups.Add(key, entry);
                }
                else
                {
                    entry.ReplaceImages(images);
                }

                entry.Title = string.Format(Texts.GroupComparison_Group, visible.Count + 1, images.Length);
                visible.Add(entry);
            }

            int index = m_groupSelector.SelectedIndex;
            int retainedIndex = visible.IndexOf(m_group);
            m_syncingControls = true;
            m_groupSelector.ComboBox.BeginUpdate();
            m_groupSelector.Items.Clear();
            m_groupSelector.Items.AddRange(visible.ToArray());
            m_groupSelector.SelectedIndex = visible.Count == 0 ? -1
                : retainedIndex >= 0 ? retainedIndex : Math.Clamp(index, 0, visible.Count - 1);
            m_groupSelector.ComboBox.EndUpdate();
            m_syncingControls = false;
            ShowGroup((ComparisonGroup)m_groupSelector.SelectedItem);
        }

        private static string GroupKey(IEnumerable<CoreImageInfo> images) =>
            string.Join("\0", images.Select(image => image.path).Order(StringComparer.OrdinalIgnoreCase));

        public void ReleasePreviews()
        {
            ClearThumbnails();
            m_top.SetImage(null);
            m_bottom.SetImage(null);
        }

        public void ClearGroups()
        {
            m_groups = Array.Empty<CoreImageInfo[]>();
            m_savedGroups.Clear();
            m_recycledPaths.Clear();
            m_syncingControls = true;
            m_groupSelector.Items.Clear();
            m_syncingControls = false;
            ShowGroup(null);
        }

        private void ShowGroup(ComparisonGroup group)
        {
            m_group = group;
            m_pictures.Visible = group != null;
            m_empty.Visible = group == null;
            m_groupSelector.Enabled = group != null;
            m_previous.Enabled = m_groupSelector.SelectedIndex > 0;
            m_next.Enabled = group != null && m_groupSelector.SelectedIndex < m_groupSelector.Items.Count - 1;
            m_fit.Enabled = m_actualSize.Enabled = m_star.Enabled = group != null;
            m_deleteTop.Enabled = m_deleteBottom.Enabled = m_deleteBoth.Enabled = m_mistake.Enabled = group != null;

            SetPreview(m_top, m_topName, group?.Reference, Texts.GroupComparison_Reference);
            SetPreview(m_bottom, m_bottomName, group?.Candidate, Texts.GroupComparison_Candidate);
            FitImages();
            RebuildThumbnails();
            SyncMarks();
        }

        private void SetPreview(GroupComparisonCanvas canvas, Label label, CoreImageInfo image, string role)
        {
            canvas.AccessibleName = role;
            canvas.EmptyText = Texts.GroupComparison_PreviewUnavailable;
            canvas.SetImage(image == null ? null : BitmapWorker.LoadBitmap(m_core, image));
            label.Text = image == null ? "" : role + " · " + Path.GetFileName(image.path) + " · " + image.GetImageSizeString();
            m_tips.SetToolTip(label, image?.path);
        }

        private void RebuildThumbnails()
        {
            ClearThumbnails();
            m_thumbnails.SuspendLayout();
            if (m_group != null)
                foreach (CoreImageInfo image in m_group.Images.Where(IsThumbnail))
                    AddThumbnail(image);
            bool hasThumbnails = m_thumbnails.Controls.Count > 0;
            m_pictures.ColumnStyles[0].Width = hasThumbnails ? 68 : 100;
            m_pictures.ColumnStyles[1].Width = hasThumbnails ? 32 : 0;
            m_thumbnails.Visible = hasThumbnails;
            SizeThumbnailTiles();
            m_thumbnails.ResumeLayout();
            m_thumbnails.AutoScrollPosition = Point.Empty;
            if (hasThumbnails)
                m_thumbnailTimer.Start();
        }

        private bool IsThumbnail(CoreImageInfo image) => image != m_group.Reference && image != m_group.Candidate;

        private Thumbnail AddThumbnail(CoreImageInfo image)
        {
            var thumbnail = new Thumbnail(image, Texts.GroupComparison_Mark);
            thumbnail.Preview.MouseClick += (_, e) =>
            {
                if (e.Button != MouseButtons.Left)
                    return;
                FinishThumbnailClick();
                if (thumbnail.IsDisposed || m_group == null || !IsThumbnail(image))
                    return;
                // Update the comparison immediately; keep the tile just long enough
                // for Windows to deliver a possible double-click to the same image.
                m_previousCandidate = m_group.Candidate;
                m_clickedThumbnail = thumbnail;
                SetCandidate(image);
                m_thumbnailClickTimer.Start();
            };
            thumbnail.Preview.MouseDoubleClick += (_, e) =>
            {
                if (e.Button != MouseButtons.Left)
                    return;
                FinishThumbnailClick();
                SelectCandidate(image);
                OpenImage(image);
            };
            thumbnail.Mark.CheckedChanged += (_, _) => SetMarked(image, thumbnail.Mark.Checked);
            m_tips.SetToolTip(thumbnail.Preview, image.path);
            m_thumbnails.Controls.Add(thumbnail);
            m_pendingThumbnails.Enqueue(thumbnail);
            return thumbnail;
        }

        private void CancelThumbnailClick()
        {
            m_thumbnailClickTimer.Stop();
            m_clickedThumbnail = null;
            m_previousCandidate = null;
        }

        private void FinishThumbnailClick()
        {
            if (m_clickedThumbnail == null)
                return;
            CoreImageInfo clicked = m_clickedThumbnail.File;
            CoreImageInfo previous = m_previousCandidate;
            CancelThumbnailClick();
            ReplaceSelectedThumbnail(clicked, previous);
        }

        private void SizeThumbnailTiles()
        {
            int scrollbar = m_thumbnails.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
            int available = m_thumbnails.ClientSize.Width - m_thumbnails.Padding.Horizontal - scrollbar;
            m_thumbnails.SuspendLayout();
            foreach (Thumbnail tile in m_thumbnails.Controls)
                tile.ResizeToWidth(available);
            m_thumbnails.ResumeLayout();
        }

        private void ClearThumbnails()
        {
            CancelThumbnailClick();
            m_thumbnailTimer.Stop();
            m_pendingThumbnails.Clear();
            m_thumbnails.SuspendLayout();
            while (m_thumbnails.Controls.Count > 0)
                m_thumbnails.Controls[0].Dispose();
            m_thumbnails.ResumeLayout();
        }

        private void LoadNextThumbnail()
        {
            if (!Visible || Form.ActiveForm != FindForm())
                return;
            while (m_pendingThumbnails.TryDequeue(out Thumbnail thumbnail))
            {
                if (thumbnail.IsDisposed)
                    continue;
                CoreImageInfo image = thumbnail.File;
                int width = Math.Clamp(thumbnail.Preview.ClientSize.Width, 320, 640);
                double scale = Math.Min(1, Math.Min(width / (double)Math.Max(1, image.width),
                    (width * 2 / 3) / (double)Math.Max(1, image.height)));
                var size = new Size(Math.Max(1, (int)(image.width * scale)), Math.Max(1, (int)(image.height * scale)));
                thumbnail.Preview.Image = BitmapWorker.LoadBitmap(m_core, size, image.path);
                break;
            }
            if (m_pendingThumbnails.Count == 0)
                m_thumbnailTimer.Stop();
        }

        private void SelectCandidate(CoreImageInfo image)
        {
            FinishThumbnailClick();
            if (m_group == null || !IsThumbnail(image))
                return;
            CoreImageInfo previous = m_group.Candidate;
            SetCandidate(image);
            ReplaceSelectedThumbnail(image, previous);
        }

        private void SetCandidate(CoreImageInfo image)
        {
            m_group.Candidate = image;
            SetPreview(m_bottom, m_bottomName, image, Texts.GroupComparison_Candidate);
            SyncMarks();
        }

        private void ReplaceSelectedThumbnail(CoreImageInfo image, CoreImageInfo previous)
        {
            int scroll = -m_thumbnails.AutoScrollPosition.Y;
            m_thumbnails.SuspendLayout();
            m_thumbnails.Controls.OfType<Thumbnail>().FirstOrDefault(tile => tile.File == image)?.Dispose();
            Thumbnail returned = AddThumbnail(previous);
            int index = m_group.Images.Where(IsThumbnail).TakeWhile(photo => photo != previous).Count();
            m_thumbnails.Controls.SetChildIndex(returned, index);
            SizeThumbnailTiles();
            m_thumbnails.ResumeLayout();
            m_thumbnails.AutoScrollPosition = new Point(0, scroll);
            m_thumbnailTimer.Start();
            SyncMarks();
        }

        private void PromoteCandidate()
        {
            FinishThumbnailClick();
            (m_group.Reference, m_group.Candidate) = (m_group.Candidate, m_group.Reference);
            SetPreview(m_top, m_topName, m_group.Reference, Texts.GroupComparison_Reference);
            SetPreview(m_bottom, m_bottomName, m_group.Candidate, Texts.GroupComparison_Candidate);
            SyncMarks();
        }

        private void FitImages() => SetView(null, new PointF(0.5f, 0.5f));

        private void SetView(float? zoom, PointF center)
        {
            m_top.SetView(zoom, center);
            m_bottom.SetView(zoom, center);
        }

        private void SetMarked(CoreImageInfo image, bool marked)
        {
            if (m_syncingControls || image == null)
                return;
            if (marked)
                m_group.Marked.Add(image.path);
            else
                m_group.Marked.Remove(image.path);
            SyncMarks();
        }

        private void SyncMarks()
        {
            m_syncingControls = true;
            m_markTop.Checked = m_group?.Marked.Contains(m_group.Reference.path) == true;
            m_markBottom.Checked = m_group?.Marked.Contains(m_group.Candidate.path) == true;
            foreach (Thumbnail thumbnail in m_thumbnails.Controls)
            {
                thumbnail.Mark.Checked = m_group.Marked.Contains(thumbnail.File.path);
                thumbnail.BackColor = thumbnail.File == m_group.Candidate ? ThemeColors.Selection : SystemColors.Control;
                thumbnail.Mark.ForeColor = thumbnail.File == m_group.Candidate ? ThemeColors.SelectionText : ThemeColors.Text;
            }
            m_syncingControls = false;
            int count = m_group?.Marked.Count ?? 0;
            m_recycle.Text = string.Format(Texts.GroupComparison_Recycle, count);
            m_recycle.Enabled = count > 0;
        }

        private void RecycleMarked()
        {
            string[] marked = m_group.Images.Where(image => m_group.Marked.Contains(image.path))
                .Select(image => image.path).ToArray();
            DeleteFiles(marked, true);
        }

        private void DeletePairImages(CoreDll.LocalActionType action, params string[] paths)
        {
            if (ApplyPairAction?.Invoke(m_group.Reference, m_group.Candidate, action) != true)
                DeleteFiles(paths, true);
        }

        internal void DeleteFiles(IEnumerable<string> paths, bool toRecycleBin)
        {
            ReportFileAction?.Invoke("");
            var failures = new List<string>();
            var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (toRecycleBin)
                    {
                        if (!GroupPhotoRecycleBin.Move(path, FindForm()?.Handle ?? IntPtr.Zero))
                        {
                            failures.Add(path);
                            continue;
                        }
                    }
                    else
                    {
                        File.Delete(path);
                    }
                    removed.Add(path);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException
                    or ArgumentException or NotSupportedException or InvalidCastException)
                {
                    failures.Add(path);
                }
            }
            if (removed.Count > 0)
            {
                if (m_group != null)
                {
                    m_group.Marked.ExceptWith(removed);
                    CoreImageInfo[] remaining = m_group.Images.Where(image => !removed.Contains(image.path)).ToArray();
                    m_savedGroups.Remove(GroupKey(m_group.Images));
                    if (remaining.Length >= 2)
                        m_savedGroups[GroupKey(remaining)] = m_group;
                }
                m_recycledPaths.UnionWith(removed);
                m_thumbnailTimer.Stop();
                m_refreshResults();
            }

            if (failures.Count > 0)
                ReportFileAction?.Invoke(Texts.GroupComparison_DeleteFailed + " " + string.Join(", ", failures.Select(Path.GetFileName)));
        }

        private void OpenImage(CoreImageInfo image)
        {
            if (image == null)
                return;
            try
            {
                using Process process = Process.Start(new ProcessStartInfo(image.path) { UseShellExecute = true, Verb = "open" });
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException)
            {
                MessageBox.Show(this, error.Message, Resources.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateStrings()
        {
            m_fit.Text = Texts.GroupComparison_Fit;
            SetListVisible(m_listVisible);
            m_deleteTop.ToolTipText = Texts.ResultsPreviewDuplPair_DeleteFirstButton_ToolTip_Text;
            m_deleteBottom.ToolTipText = Texts.ResultsPreviewDuplPair_DeleteSecondButton_ToolTip_Text;
            m_deleteBoth.ToolTipText = Texts.ResultsPreviewDuplPair_DeleteBothButton_ToolTip_Text;
            m_mistake.AccessibleName = m_mistake.ToolTipText = Texts.GroupComparison_Ignore;
            m_empty.Text = Texts.GroupComparison_Empty;
            m_markTop.Text = m_markBottom.Text = Texts.GroupComparison_MarkShort;
            m_markTop.AccessibleName = m_markBottom.AccessibleName = Texts.GroupComparison_Mark;
            m_tips.SetToolTip(m_markTop, Texts.GroupComparison_Mark);
            m_tips.SetToolTip(m_markBottom, Texts.GroupComparison_Mark);
            m_star.AccessibleName = Texts.GroupComparison_Promote;
            m_star.Text = "★ " + Texts.GroupComparison_Promote;
            m_groupSelector.AccessibleName = Texts.ViewModeMenuItem_GroupComparison_Text;
            m_previous.AccessibleName = Texts.ResultsPreviewBase_PreviousButton_ToolTip_Text;
            m_next.AccessibleName = Texts.ResultsPreviewBase_NextButton_ToolTip_Text;
            m_tips.SetToolTip(m_star, m_star.AccessibleName);
            m_previous.ToolTipText = m_previous.AccessibleName;
            m_next.ToolTipText = m_next.AccessibleName;
            if (m_groupSelector.Items.Count > 0 && Parent != null)
                UpdateGroups();
            else
                SyncMarks();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Resources.Strings.OnCurrentChange -= UpdateStrings;
                m_thumbnailTimer.Dispose();
                m_thumbnailClickTimer.Dispose();
                m_tips.Dispose();
                foreach (ToolStripItem item in ToolbarItems)
                    item.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class ComparisonGroup
        {
            public CoreImageInfo[] Images { get; private set; }
            public CoreImageInfo Reference { get; set; }
            public CoreImageInfo Candidate { get; set; }
            public HashSet<string> Marked { get; } = new(StringComparer.OrdinalIgnoreCase);
            public string Title { get; set; }

            public ComparisonGroup(CoreImageInfo[] images) => ReplaceImages(images);

            public void ReplaceImages(CoreImageInfo[] images)
            {
                Images = images;
                Reference = Find(Reference?.path) ?? images[0];
                Candidate = Find(Candidate?.path);
                if (Candidate == null || Candidate == Reference)
                    Candidate = images.First(image => image != Reference);
            }

            private CoreImageInfo Find(string path) =>
                Images.FirstOrDefault(image => StringComparer.OrdinalIgnoreCase.Equals(path, image.path));

            public override string ToString() => Title;
        }

        private sealed class Thumbnail : TableLayoutPanel
        {
            public CoreImageInfo File { get; }
            public PictureBox Preview { get; }
            public CheckBox Mark { get; }

            public Thumbnail(CoreImageInfo image, string markLabel)
            {
                File = image;
                string name = Path.GetFileName(image.path);
                Padding = new Padding(3);
                Margin = new Padding(2);
                Preview = new PictureBox
                {
                    Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Margin = Padding.Empty,
                    Cursor = Cursors.Hand, AccessibleName = name
                };
                Mark = new CheckBox
                {
                    Dock = DockStyle.Fill, AutoEllipsis = true, Text = name, Margin = Padding.Empty,
                    AccessibleName = markLabel + " " + name
                };
                ColumnCount = 1;
                RowCount = 2;
                RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
                Controls.Add(Preview, 0, 0);
                Controls.Add(Mark, 0, 1);
            }

            public void ResizeToWidth(int available)
            {
                int width = Math.Max(1, available - Margin.Horizontal);
                Size = new Size(width, Math.Max(48, (width - Padding.Horizontal) * 2 / 3) + Padding.Vertical + 22);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    Preview.Image?.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
