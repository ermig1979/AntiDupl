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
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class PictureBoxPanel : Panel
    {
        private const int MAX_PATH = 260;

        private CoreLib m_core;
        private Options m_options;
        private CoreImageInfo m_currentImageInfo;
        private Size m_neighbourSizeMax;

        private Rectangle m_bitmapRect;
        private MemoryStream m_memoryStream;
        private Bitmap m_bitmap;
        /// <summary>
        /// Изображение загруженное из файла.
        /// </summary>
        public Bitmap Bitmap { get 
        {
            if (m_bitmap != m_originalBitmap && m_originalBitmap != null)
            {
                return m_originalBitmap;
            }
            return m_bitmap; 
        } }
        private bool m_animationEnable = false;

        // The clock this panel's animation plays on: shared by the two
        // panels of a pair, so that both play in step.
        private AnimationClock m_clock = new AnimationClock();
        // Null while the animation's frames are being decoded.
        private AnimationFrames m_animation;
        private int m_animationFrame;
        private Bitmap m_scaledFrame;
        private int m_scaledFrameIndex = -1;
        // Counts the pictures loaded, so that frames decoded for a picture
        // no longer shown are thrown away.
        private int m_loadGeneration;

        private Bitmap m_originalBitmap;
        private Rectangle[] m_rectanglesOfDifferences;
        private Pen penForDifferences = new Pen(new SolidBrush(Color.Red), 4);

        private ImagePreviewPanel.Position m_position;
        public ImagePreviewPanel.Position Position
        {
            get { return m_position; }
            set
            {
                m_position = value;
            }
        }
        private string m_prevFile;
        private string m_nextFile;
        private Bitmap m_prevBitmap;
        private Bitmap m_nextBitmap;
        private Rectangle m_prevBitmapRect;
        private Rectangle m_nextBitmapRect;
        private enum Neighbour
        {
            Previous,
            Next,
        }


        public PictureBoxPanel(CoreLib core, Options options)
        {
            m_core = core;
            m_options = options;
            InitializeComponents();
            m_options.resultsOptions.OnImageViewChange += new ResultsOptions.ImageViewChangeHandler(OnImageViewChange);
        }

        private void InitializeComponents()
        {
            Location = new System.Drawing.Point(0, 0);
            Dock = DockStyle.Fill;
            ThemeColors.SetBorder(this);
            BackColor = ThemeColors.PreviewBackground;
            DoubleBuffered = true;

            DoubleClick += new EventHandler(OnImageDoubleClicked);
            SizeChanged += new EventHandler(OnSizeChanged);
        }

        public void UpdateImage(CoreImageInfo currentImageInfo)
        {
            if (m_originalBitmap != null)
            {
                m_originalBitmap.Dispose();
                m_originalBitmap = null;
            }
            m_currentImageInfo = currentImageInfo;
            if (currentImageInfo != null)
            {
                StopAnimate();
                if (m_currentImageInfo.type != CoreDll.ImageType.None)
                {
                    if (m_currentImageInfo.path.Length < MAX_PATH && m_currentImageInfo.type <= CoreDll.ImageType.Icon)
                    {
                        try
                        {
                            byte[] file;
                            if (LoadFileToMemoryStream(ref m_memoryStream, m_currentImageInfo.path, out file))
                            {
                                m_bitmap = new Bitmap(m_memoryStream);
                                m_animationEnable = ImageAnimator.CanAnimate(m_bitmap);
                                if (m_animationEnable)
                                    StartAnimation(file);
                            }
                            else
                            {
                                m_bitmap = null;
                            }
                        }
                        catch
                        {
                            m_bitmap = BitmapWorker.LoadBitmap(m_core, m_currentImageInfo);
                        }
                    }
                    else
                    {
                        m_bitmap = BitmapWorker.LoadBitmap(m_core, m_currentImageInfo);
                    }
                }
                else
                {
                    m_bitmap = null;
                }

                if (m_options.resultsOptions.ShowNeighboursImages)
                    ShowNeighboursImages(true);
            }
        }

        private bool LoadFileToMemoryStream(ref MemoryStream memoryStream, string path)
        {
            byte[] file;
            return LoadFileToMemoryStream(ref memoryStream, path, out file);
        }

        private bool LoadFileToMemoryStream(ref MemoryStream memoryStream, string path, out byte[] file)
        {
            file = null;
            if (memoryStream != null)
            {
                memoryStream.Close();
                memoryStream.Dispose();
                memoryStream = null;
            }
            FileInfo fileInfo = new FileInfo(path);
            if (fileInfo.Exists)
            {
                try
                {
                    FileStream fileStream = new FileStream(fileInfo.FullName, FileMode.Open, FileAccess.Read);
                    byte[] buffer = new byte[fileStream.Length];
                    fileStream.Read(buffer, 0, buffer.Length);
                    fileStream.Close();
                    memoryStream = new MemoryStream(buffer);
                    file = buffer;
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }


        /// <summary>Plays this panel's animation on the given clock, shared with other panels.</summary>
        public void SetAnimationClock(AnimationClock clock)
        {
            m_clock.Remove(this);
            m_clock = clock;
            if (m_animationEnable)
            {
                m_clock.Add(this);
                m_clock.Ready();
            }
        }

        // The frames are decoded from a picture of their own, away from the
        // window's thread, while this one shows the first frame; the clock
        // starts once every panel on it is ready.
        private void StartAnimation(byte[] file)
        {
            int generation = m_loadGeneration;
            m_clock.Add(this);
            Task.Run(() =>
            {
                using (MemoryStream stream = new MemoryStream(file))
                using (Bitmap bitmap = new Bitmap(stream))
                    return AnimationFrames.Read(bitmap);
            }).ContinueWith(task =>
            {
                AnimationFrames animation = task.IsFaulted ? null : task.Result;
                if (generation != m_loadGeneration || IsDisposed)
                {
                    animation?.Dispose();
                    return;
                }
                if (animation == null)
                {
                    m_animationEnable = false;
                    m_clock.Remove(this);
                    return;
                }
                m_animation = animation;
                m_animationFrame = 0;
                m_clock.Ready();
                Invalidate();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void StopAnimate()
        {
            m_animationEnable = false;
            m_loadGeneration++;
            m_clock.Remove(this);
            m_animation?.Dispose();
            m_animation = null;
            m_animationFrame = 0;
            m_scaledFrame?.Dispose();
            m_scaledFrame = null;
        }

        internal bool AnimationReady { get { return m_animation != null; } }

        /// <summary>
        /// Makes ready the frame due this many milliseconds after the clock
        /// started, scaled to the panel; true when it is another frame, which
        /// the clock then paints.
        /// </summary>
        internal bool ShowAnimationAt(long ms)
        {
            if (m_animation == null)
                return false;
            int frame = m_animation.FrameAt(ms);
            if (frame == m_animationFrame)
                return false;
            if (m_animation.Frames == null)
            {
                try
                {
                    m_bitmap.SelectActiveFrame(FrameDimension.Time, frame);
                }
                catch
                {
                    return false;
                }
            }
            m_animationFrame = frame;
            ScaleFrame();
            return true;
        }

        private Image CurrentFrame
        {
            get { return m_animation != null && m_animation.Frames != null ? m_animation.Frames[m_animationFrame] : m_bitmap; }
        }

        // The panels of a pair are painted one after the other. Scaling a
        // large frame while painting would put the second panel's new frame
        // on the screen that much later than the first's, so each frame is
        // scaled before the clock paints the panels, and painting copies it.
        private void ScaleFrame()
        {
            Size size = m_bitmapRect.Size;
            if (size.Width <= 0 || size.Height <= 0)
                return;
            if (m_scaledFrame == null || m_scaledFrame.Size != size)
            {
                m_scaledFrame?.Dispose();
                m_scaledFrame = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            }
            using (Graphics graphics = Graphics.FromImage(m_scaledFrame))
            {
                graphics.Clear(Color.Transparent);
                graphics.DrawImage(CurrentFrame, 0, 0, size.Width, size.Height);
            }
            m_scaledFrameIndex = m_animationFrame;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                StopAnimate();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (m_animation != null)
            {
                if (m_scaledFrame == null || m_scaledFrame.Size != m_bitmapRect.Size || m_scaledFrameIndex != m_animationFrame)
                    ScaleFrame();
                if (m_scaledFrame != null)
                    e.Graphics.DrawImage(m_scaledFrame, m_bitmapRect, new Rectangle(Point.Empty, m_scaledFrame.Size), GraphicsUnit.Pixel);
            }
            else if (m_bitmap != null)
            {
                e.Graphics.DrawImage(m_bitmap, m_bitmapRect);
            }
            if (m_options.resultsOptions.ShowNeighboursImages)
            {
                if (m_prevBitmap != null)
                    e.Graphics.DrawImage(m_prevBitmap, m_prevBitmapRect);
                if (m_nextBitmap != null)
                    e.Graphics.DrawImage(m_nextBitmap, m_nextBitmapRect);
            }
        }

        private void OnImageDoubleClicked(object sender, System.EventArgs e)
        {
            ImageOpener.OpenFile(m_currentImageInfo.path);
        }

        private void OnSizeChanged(object sender, EventArgs e)
        {
            UpdateImagePadding(m_neighbourSizeMax);
            if (m_options.resultsOptions.ShowNeighboursImages)
                ShowNeighboursImages(false);
            Refresh();
        }

        private void OnImageViewChange()
        {
            UpdateImagePadding(m_neighbourSizeMax);
            if (m_options.resultsOptions.ShowNeighboursImages)
                ShowNeighboursImages(true);
            Refresh();
        }

        public void UpdateImagePadding(Size neighbourSizeMax)
        {
            m_neighbourSizeMax = neighbourSizeMax;
            if (m_currentImageInfo != null)
            {
                int horizontalPosition = 0, verticalPosition = 0;
                int clientWidth = ClientSize.Width;
                int clientHeight = ClientSize.Height;
                int currentWidth = (int)m_currentImageInfo.width;
                int currentHeight = (int)m_currentImageInfo.height;
                int targetWidth = 100;
                int targetHeight = 100;
                if (currentWidth > 0 && currentHeight > 0)
                {
                    if (m_options.resultsOptions.ProportionalImageSize)
                    {
                        int neighbourWidth = (int)m_neighbourSizeMax.Width;
                        int neighbourHeight = (int)m_neighbourSizeMax.Height;
                        int maxWidth = Math.Max(currentWidth, neighbourWidth);
                        int maxHeight = Math.Max(currentHeight, neighbourHeight);
                        if (m_options.resultsOptions.StretchSmallImages || maxWidth >= clientWidth || maxHeight >= clientHeight)
                        {
                            if (maxWidth * clientHeight > maxHeight * clientWidth)
                            {
                                targetHeight = currentHeight * clientWidth / maxWidth;
                                targetWidth = currentWidth * clientWidth / maxWidth;

                                verticalPosition = (clientHeight - targetHeight) / 2;
                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                    {
                                        horizontalPosition = clientWidth - targetWidth; //сдвигаем влево
                                        verticalPosition = (clientHeight - targetHeight) / 2;
                                    }
                                    else
                                    {
                                        horizontalPosition = (clientWidth - targetWidth) / 2;
                                        verticalPosition = 0;
                                    }
                                }
                                else
                                {
                                    horizontalPosition = (clientWidth - targetWidth) / 2;
                                    verticalPosition = (clientHeight - targetHeight) / 2;
                                }
                            }
                            else
                            {
                                targetHeight = currentHeight * clientHeight / maxHeight;
                                targetWidth = currentWidth * clientHeight / maxHeight;

                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                    {
                                        horizontalPosition = clientWidth - targetWidth; //сдвигаем влево
                                        verticalPosition = (clientHeight - targetHeight) / 2; //посеридине
                                    }
                                    else
                                    {
                                        horizontalPosition = (clientWidth - targetWidth) / 2;
                                        verticalPosition = 0;
                                    }
                                }
                                else
                                {
                                    verticalPosition = (clientHeight - targetHeight) / 2;
                                    horizontalPosition = (clientWidth - targetWidth) / 2;
                                }
                            }
                        }
                        else
                        {
                            targetHeight = currentHeight;
                            targetWidth = currentWidth;
                            if (m_options.resultsOptions.ShowNeighboursImages)
                            {
                                if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                {
                                    verticalPosition = (clientHeight - currentHeight) / 2;
                                    horizontalPosition = clientWidth - currentWidth;
                                }
                                else
                                {
                                    verticalPosition = 0;
                                    horizontalPosition = (clientWidth - currentWidth) / 2;
                                }
                            }
                            else
                            {
                                verticalPosition = (clientHeight - currentHeight) / 2;
                                horizontalPosition = (clientWidth - currentWidth) / 2;
                            }
                        }
                    }
                    else // если не надо пропорциональными делать
                    {
                        if (m_options.resultsOptions.StretchSmallImages || currentWidth >= clientWidth || currentHeight >= clientHeight)
                        {
                            if (currentWidth * clientHeight > currentHeight * clientWidth) //если ширина больше
                            {
                                targetWidth = clientWidth;
                                targetHeight = clientWidth * currentHeight / currentWidth;
                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                        verticalPosition = (clientHeight - targetHeight) / 2;
                                    else
                                        verticalPosition = 0;
                                }
                                else
                                    verticalPosition = (clientHeight - targetHeight) / 2;

                            }
                            else
                            {
                                targetWidth = clientHeight * currentWidth / currentHeight;
                                targetHeight = clientHeight;
                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                        horizontalPosition = clientWidth - targetWidth;
                                }
                                else
                                    horizontalPosition = (clientWidth - targetWidth) / 2;
                            }
                        }
                        else
                        {
                            if (m_options.resultsOptions.ShowNeighboursImages)
                            {
                                if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                    horizontalPosition = clientWidth - currentWidth;
                                else
                                    verticalPosition = 0;
                            }
                            else
                            {
                                verticalPosition = (clientHeight - currentHeight) / 2;
                                horizontalPosition = (clientWidth - currentWidth) / 2;
                            }
                            targetWidth = currentWidth;
                            targetHeight = currentHeight;
                        }
                    }
                }
                // Neighbour images have the room beside the image.
                if (m_options.resultsOptions.AlignImagesToDivider && !m_options.resultsOptions.ShowNeighboursImages)
                {
                    switch (m_position)
                    {
                        case ImagePreviewPanel.Position.Left:
                            horizontalPosition = clientWidth - targetWidth;
                            break;
                        case ImagePreviewPanel.Position.Right:
                            horizontalPosition = 0;
                            break;
                        case ImagePreviewPanel.Position.Top:
                            verticalPosition = clientHeight - targetHeight;
                            break;
                        case ImagePreviewPanel.Position.Bottom:
                            verticalPosition = 0;
                            break;
                    }
                }
                m_bitmapRect = new Rectangle(horizontalPosition, verticalPosition, targetWidth, targetHeight);
            }
            //Refresh();
        }

        /// <summary>
        /// Рисует в храящемся изображение m_bitmap бордюры отличий.
        /// </summary>
        public bool SetDifference(List<Rectangle> rectanglesOfDifferenceIn)
        {
            if (!m_animationEnable)
            {
                if (m_originalBitmap == null)
                    m_originalBitmap = m_bitmap.Clone() as Bitmap;
                else if (m_bitmap != m_originalBitmap)
                    m_bitmap = m_originalBitmap.Clone() as Bitmap;

                m_rectanglesOfDifferences = new Rectangle[rectanglesOfDifferenceIn.Count];
                rectanglesOfDifferenceIn.CopyTo(m_rectanglesOfDifferences);

                //преобразуем в соответсвии с размером полного изображения
                double multiplierX = m_bitmap.Width / (double)m_options.resultsOptions.NormalizedSizeOfImage;
                double multiplierY = m_bitmap.Height / (double)m_options.resultsOptions.NormalizedSizeOfImage;

                for (int i = 0; i < m_rectanglesOfDifferences.Length; i++)
                {
                    m_rectanglesOfDifferences[i] = new Rectangle((int)(m_rectanglesOfDifferences[i].X * multiplierX),
                        (int)(m_rectanglesOfDifferences[i].Y * multiplierY),
                        (int)(m_rectanglesOfDifferences[i].Width * multiplierX),
                        (int)(m_rectanglesOfDifferences[i].Height * multiplierY));
                }

                int penThickness = Math.Min(m_bitmap.Width, m_bitmap.Height) * m_options.resultsOptions.PenThickness / m_options.resultsOptions.NormalizedSizeOfImage;
                penForDifferences = new Pen(new SolidBrush(Color.Red), penThickness);
                try
                {
                    using (Graphics gr = Graphics.FromImage(m_bitmap))
                    {
                        for (int i = 0; i < m_rectanglesOfDifferences.Length; i++)
                            gr.DrawRectangle(penForDifferences, m_rectanglesOfDifferences[i]);
                    }
                    this.Invalidate();
                    return true;
                }
                catch (Exception)
                {
                    //на этом изображение не получается рисовать
                    return false;
                }
            }
            return false;
        }

        public void ClearDifference()
        {
            if (m_originalBitmap != null)
            {
                m_bitmap = m_originalBitmap.Clone() as Bitmap;
                m_originalBitmap.Dispose();
                m_originalBitmap = null;
            }
            m_rectanglesOfDifferences = null;
            this.Invalidate();
        }

        private void ShowNeighboursImages(bool forceLoad)
        {
            if (m_options.resultsOptions.ShowNeighboursImages && m_currentImageInfo != null)
            {
                if (forceLoad)
                {
                    CleanNeighbours();
                    GetNeighboursFileNames(m_currentImageInfo.path, ref m_prevFile, ref m_nextFile);
                }
                if (m_prevFile != null)
                    m_prevBitmap = GetBitmap(m_prevFile);
                if (m_prevBitmap != null)
                    m_prevBitmapRect = GetRectangle(m_position, m_prevBitmap, Neighbour.Previous);
                if (m_nextFile != null)
                    m_nextBitmap = GetBitmap(m_nextFile);
                if (m_nextBitmap != null)
                    m_nextBitmapRect = GetRectangle(m_position, m_nextBitmap, Neighbour.Next);
            }
            else
            {
                CleanNeighbours();
            }
        }

        private void CleanNeighbours()
        {
            if (m_prevFile != null)
                m_prevFile = null;
            if (m_nextFile != null)
                m_nextFile = null;
            if (m_prevBitmap != null)
                m_prevBitmap = null;
            if (m_nextBitmap != null)
                m_nextBitmap = null;
        }

        private Rectangle GetRectangle(ImagePreviewPanel.Position position, Bitmap bitmap, Neighbour neighbour)
        {
            const float PERCENT_OF_NEIGHBOUR = 0.30F;
            int clientWidth = ClientSize.Width;
            int clientHeight = ClientSize.Height;
            int neighbourMaxWidth = (int)((float)clientWidth * PERCENT_OF_NEIGHBOUR);
            int neighbourMaxHeight = (int)((float)clientHeight * PERCENT_OF_NEIGHBOUR);
            int currentWidth = bitmap.Width;
            int currentHeight = bitmap.Height;
            int horizontalPosition = 0, verticalPosition = 0;
            int neighbourWidth, neighbourHeight;

            if (currentWidth > currentHeight)
            {
                neighbourWidth = neighbourMaxWidth;
                neighbourHeight = neighbourMaxWidth * currentHeight / currentWidth;
            }
            else if (currentWidth < currentHeight)
            {
                neighbourHeight = neighbourMaxHeight;
                neighbourWidth = neighbourMaxHeight * currentWidth / currentHeight;
            }
            else
            {
                neighbourWidth = neighbourMaxWidth;
                neighbourHeight = neighbourMaxHeight;
            }

            if (position == ImagePreviewPanel.Position.Top || position == ImagePreviewPanel.Position.Bottom)
            {
                if (neighbour == Neighbour.Next)
                {
                    verticalPosition = clientHeight - neighbourHeight;
                }
            }
            else
            {
                verticalPosition = clientHeight - neighbourHeight;
                if (neighbour == Neighbour.Next)
                {
                    horizontalPosition = clientWidth - neighbourWidth;
                }
            }

            return new Rectangle(horizontalPosition, verticalPosition, neighbourWidth, neighbourHeight);
        }

        private Bitmap GetBitmap(string m_fileName)
        {
            try
            {
                if (m_fileName != null)
                {
                    MemoryStream memoryStream = null;
                    if (LoadFileToMemoryStream(ref memoryStream, m_fileName))
                    {
                        return new Bitmap(memoryStream);
                    }
                }
            }
            catch
            {
                return BitmapWorker.LoadBitmap(m_core, m_currentImageInfo);
            }

            return null;
        }

        private void GetNeighboursFileNames(string filePreview, ref string m_prevFile, ref string m_nextFile)
        {
            if (m_prevFile == null && m_nextFile == null)
            {
                DirectoryInfo directoryInfo = new DirectoryInfo(Path.GetDirectoryName(filePreview));
                if (directoryInfo.Exists)
                {
                    FileInfo[] filesInfos = directoryInfo.GetFiles();

                    Array.Sort(filesInfos, new Comparison<FileInfo>((f, f2) => f.FullName.CompareTo(f2.FullName)));

                    for (int i = 0; i < filesInfos.Length; i++)
                    {
                        if (filesInfos[i].FullName == filePreview)
                        {
                            if (i > 0)  //previos
                                if (File.Exists(filesInfos[i - 1].FullName))
                                    m_prevFile = filesInfos[i - 1].FullName;
                            if (i < filesInfos.Length - 1) //next
                                if (File.Exists(filesInfos[i + 1].FullName))
                                    m_nextFile = filesInfos[i + 1].FullName;
                            break;
                        }
                    }
                }
            }
        }
    }
}
