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

namespace AntiDupl.NET.WinForms
{
    internal sealed class GroupComparisonView : Panel
    {
        private const int ThumbnailWidth = 112;
        private const int ThumbnailHeight = 74;

        private readonly CoreLib m_core;
        private readonly Action m_refreshResults;
        private readonly GroupComparisonCanvas m_top = new();
        private readonly GroupComparisonCanvas m_bottom = new();
        private readonly ComboBox m_groupSelector = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
        private readonly Button m_previous = new() { Text = "‹", AutoSize = true };
        private readonly Button m_next = new() { Text = "›", AutoSize = true };
        private readonly Button m_fit = new() { AutoSize = true };
        private readonly Button m_actualSize = new() { Text = "100 %", AutoSize = true };
        private readonly Button m_ignore = new() { AutoSize = true };
        private readonly Button m_recycle = new() { AutoSize = true };
        private readonly Button m_star = new() { Text = "★", AutoSize = true };
        private readonly Label m_topName = new() { AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label m_bottomName = new() { AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly CheckBox m_markTop = new() { AutoSize = true, Anchor = AnchorStyles.Right };
        private readonly CheckBox m_markBottom = new() { AutoSize = true, Anchor = AnchorStyles.Right };
        private readonly FlowLayoutPanel m_thumbnails = new()
        {
            Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(3), Margin = Padding.Empty
        };
        private readonly Label m_empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
        private readonly TableLayoutPanel m_pictures = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly ToolTip m_tips = new();
        private readonly Queue<Thumbnail> m_pendingThumbnails = new();
        private readonly System.Windows.Forms.Timer m_thumbnailTimer = new() { Interval = 15 };
        private readonly HashSet<string> m_recycledPaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ComparisonGroup> m_savedGroups = new(StringComparer.OrdinalIgnoreCase);

        private ComparisonGroup m_group;
        private bool m_syncingControls;

        private static Strings Texts => Resources.Strings.Current;

        public GroupComparisonView(CoreLib core, Action refreshResults)
        {
            m_core = core;
            m_refreshResults = refreshResults;
            Dock = DockStyle.Fill;

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(4)
            };
            toolbar.Controls.AddRange(new Control[] {
                m_previous, m_groupSelector, m_next, m_fit, m_actualSize, m_ignore, m_recycle
            });

            var sidebar = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            m_thumbnails.Dock = DockStyle.Bottom;
            sidebar.Controls.Add(m_thumbnails);
            sidebar.SizeChanged += (_, _) => SizeThumbnailStrip();

            m_pictures.ColumnCount = 2;
            m_pictures.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 73));
            m_pictures.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
            m_pictures.RowCount = 2;
            m_pictures.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            m_pictures.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            m_pictures.Controls.Add(CreatePreview(m_top, m_topName, m_markTop), 0, 0);
            m_pictures.Controls.Add(CreatePreview(m_bottom, m_bottomName, m_markBottom, m_star), 0, 1);
            m_pictures.Controls.Add(sidebar, 1, 1);

            Controls.Add(m_pictures);
            Controls.Add(m_empty);
            Controls.Add(toolbar);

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
            m_ignore.Click += (_, _) => IgnoreGroup();
            m_recycle.Click += (_, _) => RecycleMarked();
            m_top.ViewChanged += (zoom, center) => SetView(zoom, center);
            m_bottom.ViewChanged += (zoom, center) => SetView(zoom, center);
            m_top.ImageOpened += () => OpenImage(m_group?.Reference);
            m_bottom.ImageOpened += () => OpenImage(m_group?.Candidate);
            m_markTop.CheckedChanged += (_, _) => SetMarked(m_group?.Reference, m_markTop.Checked);
            m_markBottom.CheckedChanged += (_, _) => SetMarked(m_group?.Candidate, m_markBottom.Checked);
            m_thumbnailTimer.Tick += (_, _) => LoadNextThumbnail();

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

        public void UpdateGroups()
        {
            var visible = new List<ComparisonGroup>();
            foreach (CoreGroup group in m_core.GetGroup(0, m_core.GetGroupSize()) ?? Array.Empty<CoreGroup>())
            {
                var images = group?.images?.Where(image => image != null && image.width > 0 && image.height > 0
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

                if (!entry.Ignored)
                {
                    entry.Title = string.Format(Texts.GroupComparison_Group, visible.Count + 1, images.Length);
                    visible.Add(entry);
                }
            }

            int index = m_groupSelector.SelectedIndex;
            int retainedIndex = visible.IndexOf(m_group);
            m_syncingControls = true;
            m_groupSelector.BeginUpdate();
            m_groupSelector.Items.Clear();
            m_groupSelector.Items.AddRange(visible.ToArray());
            m_groupSelector.SelectedIndex = visible.Count == 0 ? -1
                : retainedIndex >= 0 ? retainedIndex : Math.Clamp(index, 0, visible.Count - 1);
            m_groupSelector.EndUpdate();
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
            m_fit.Enabled = m_actualSize.Enabled = m_ignore.Enabled = group != null;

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
            if (m_group == null)
                return;

            m_thumbnails.SuspendLayout();
            foreach (CoreImageInfo image in m_group.Images.Where(image => image != m_group.Reference))
            {
                var thumbnail = new Thumbnail(image, Texts.GroupComparison_Mark);
                thumbnail.Preview.Click += (_, _) => SelectCandidate(thumbnail.File);
                thumbnail.Preview.MouseDoubleClick += (_, e) =>
                {
                    if (e.Button == MouseButtons.Left)
                        OpenImage(thumbnail.File);
                };
                thumbnail.Mark.CheckedChanged += (_, _) => SetMarked(thumbnail.File, thumbnail.Mark.Checked);
                m_tips.SetToolTip(thumbnail.Preview, image.path);
                m_thumbnails.Controls.Add(thumbnail);
                m_pendingThumbnails.Enqueue(thumbnail);
            }
            m_thumbnails.ResumeLayout();
            SizeThumbnailStrip();
            m_thumbnailTimer.Start();
        }

        private void SizeThumbnailStrip()
        {
            if (m_thumbnails.Parent == null || m_thumbnails.Controls.Count == 0)
                return;

            Control tile = m_thumbnails.Controls[0];
            int width = m_thumbnails.Parent.ClientSize.Width - m_thumbnails.Padding.Horizontal;
            int totalHeight = m_thumbnails.Parent.ClientSize.Height;
            int columns = Math.Max(1, width / (tile.Width + tile.Margin.Horizontal));
            int rows = (m_thumbnails.Controls.Count + columns - 1) / columns;
            m_thumbnails.Height = Math.Min(totalHeight,
                rows * (tile.Height + tile.Margin.Vertical) + m_thumbnails.Padding.Vertical);
        }

        private void ClearThumbnails()
        {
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
            if (m_pendingThumbnails.TryDequeue(out Thumbnail thumbnail))
            {
                CoreImageInfo image = thumbnail.File;
                double scale = Math.Min(ThumbnailWidth / (double)image.width, ThumbnailHeight / (double)image.height);
                var size = new Size(Math.Max(1, (int)(image.width * scale)), Math.Max(1, (int)(image.height * scale)));
                thumbnail.Preview.Image = BitmapWorker.LoadBitmap(m_core, size, image.path);
            }
            if (m_pendingThumbnails.Count == 0)
                m_thumbnailTimer.Stop();
        }

        private void SelectCandidate(CoreImageInfo image)
        {
            if (image == m_group.Candidate)
                return;
            m_group.Candidate = image;
            SetPreview(m_bottom, m_bottomName, image, Texts.GroupComparison_Candidate);
            SyncMarks();
        }

        private void PromoteCandidate()
        {
            (m_group.Reference, m_group.Candidate) = (m_group.Candidate, m_group.Reference);
            SetPreview(m_top, m_topName, m_group.Reference, Texts.GroupComparison_Reference);
            SetPreview(m_bottom, m_bottomName, m_group.Candidate, Texts.GroupComparison_Candidate);
            RebuildThumbnails();
            SyncMarks();
        }

        private void IgnoreGroup()
        {
            m_group.Ignored = true;
            m_group.Marked.Clear();
            UpdateGroups();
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
            string names = string.Join(Environment.NewLine, marked.Take(12).Select(Path.GetFileName));
            if (marked.Length > 12)
                names += Environment.NewLine + "…";

            if (MessageBox.Show(this, string.Format(Texts.GroupComparison_ConfirmRecycle, marked.Length, names),
                    Resources.ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            var failures = new List<string>();
            var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in marked)
            {
                try
                {
                    if (!GroupPhotoRecycleBin.Move(path, FindForm().Handle))
                    {
                        failures.Add(path);
                        continue;
                    }
                    m_group.Marked.Remove(path);
                    removed.Add(path);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException)
                {
                    failures.Add(path + Environment.NewLine + error.Message);
                }
            }
            if (removed.Count > 0)
            {
                CoreImageInfo[] remaining = m_group.Images.Where(image => !removed.Contains(image.path)).ToArray();
                m_savedGroups.Remove(GroupKey(m_group.Images));
                if (remaining.Length >= 2)
                    m_savedGroups[GroupKey(remaining)] = m_group;
                m_recycledPaths.UnionWith(removed);
                m_thumbnailTimer.Stop();
                m_refreshResults();
            }

            if (failures.Count > 0)
                MessageBox.Show(this, Texts.GroupComparison_RecycleFailed + Environment.NewLine + string.Join(Environment.NewLine, failures),
                    Resources.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            m_ignore.Text = Texts.GroupComparison_Ignore;
            m_empty.Text = Texts.GroupComparison_Empty;
            m_markTop.Text = m_markBottom.Text = Texts.GroupComparison_Mark;
            m_star.AccessibleName = Texts.GroupComparison_Promote;
            m_groupSelector.AccessibleName = Texts.ViewModeMenuItem_GroupComparison_Text;
            m_previous.AccessibleName = Texts.ResultsPreviewBase_PreviousButton_ToolTip_Text;
            m_next.AccessibleName = Texts.ResultsPreviewBase_NextButton_ToolTip_Text;
            m_tips.SetToolTip(m_star, m_star.AccessibleName);
            m_tips.SetToolTip(m_previous, m_previous.AccessibleName);
            m_tips.SetToolTip(m_next, m_next.AccessibleName);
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
                m_tips.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class ComparisonGroup
        {
            public CoreImageInfo[] Images { get; private set; }
            public CoreImageInfo Reference { get; set; }
            public CoreImageInfo Candidate { get; set; }
            public HashSet<string> Marked { get; } = new(StringComparer.OrdinalIgnoreCase);
            public bool Ignored { get; set; }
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
                Width = ThumbnailWidth + Padding.Horizontal;
                Height = ThumbnailHeight + Padding.Vertical + 22;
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

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    Preview.Image?.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
