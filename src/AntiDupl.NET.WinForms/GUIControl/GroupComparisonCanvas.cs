using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    internal sealed class GroupComparisonCanvas : Panel
    {
        private Bitmap m_image;
        private Point? m_dragOrigin;
        private PointF m_dragCenter;

        public GroupComparisonCanvas()
        {
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            BackColor = ThemeColors.PreviewBackground;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }

        // Shared normalized center keeps the same part of each image in view.
        public PointF Center { get; private set; } = new PointF(0.5f, 0.5f);
        public float? Zoom { get; private set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string EmptyText { get; set; }
        public event Action<float, PointF> ViewChanged;
        public event Action ImageOpened;

        private float FitScale => m_image == null ? 1f : Math.Max(0.001f, Math.Min(1f,
            Math.Min(ClientSize.Width / (float)m_image.Width, ClientSize.Height / (float)m_image.Height)));
        private float ScaleFactor => Zoom ?? FitScale;

        public void SetImage(Bitmap image)
        {
            m_image?.Dispose();
            m_image = image;
            Invalidate();
        }

        public void SetView(float? zoom, PointF center)
        {
            Zoom = zoom;
            Center = center;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (m_image == null)
            {
                TextRenderer.DrawText(e.Graphics, EmptyText, Font, ClientRectangle, ThemeColors.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            float scale = ScaleFactor;
            float width = m_image.Width * scale;
            float height = m_image.Height * scale;
            var bounds = new RectangleF(
                ClientSize.Width / 2f - Center.X * width,
                ClientSize.Height / 2f - Center.Y * height, width, height);

            e.Graphics.InterpolationMode = scale < 1f
                ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.DrawImage(m_image, bounds,
                new RectangleF(0, 0, m_image.Width, m_image.Height), GraphicsUnit.Pixel);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (m_image == null || e.Delta == 0)
                return;

            float oldScale = ScaleFactor;
            float scale = Math.Clamp(oldScale * (float)Math.Pow(1.25, e.Delta / 120.0), 0.001f, 8f);
            float centerShift = 1 / oldScale - 1 / scale;
            float x = Center.X + (e.X - ClientSize.Width / 2f) * centerShift / m_image.Width;
            float y = Center.Y + (e.Y - ClientSize.Height / 2f) * centerShift / m_image.Height;
            ViewChanged?.Invoke(scale, ClampCenter(x, y));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (m_image != null)
                Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (m_image == null || e.Button != MouseButtons.Left)
                return;

            m_dragOrigin = e.Location;
            m_dragCenter = Center;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (m_dragOrigin is not Point origin || m_image == null || Zoom == null)
                return;

            float x = m_dragCenter.X - (e.X - origin.X) / (ScaleFactor * m_image.Width);
            float y = m_dragCenter.Y - (e.Y - origin.Y) / (ScaleFactor * m_image.Height);
            ViewChanged?.Invoke(ScaleFactor, ClampCenter(x, y));
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture)
                m_dragOrigin = null;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
                Capture = false;
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left)
                ImageOpened?.Invoke();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                m_image?.Dispose();
            base.Dispose(disposing);
        }

        private static PointF ClampCenter(float x, float y) =>
            new PointF(Math.Clamp(x, 0f, 1f), Math.Clamp(y, 0f, 1f));
    }
}
