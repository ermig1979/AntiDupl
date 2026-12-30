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
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Plays the animated pictures of one view on a common clock, so that
    /// the two pictures of a pair show the same moment and a difference in
    /// their timing is the files' own. Playback starts only once every
    /// panel showing an animation has its frames ready, and each panel's
    /// frame is taken from the time since that start rather than advanced
    /// tick by tick: a panel that paints late skips a frame instead of
    /// falling behind the other.
    /// </summary>
    public class AnimationClock
    {
        private readonly List<PictureBoxPanel> m_panels = new List<PictureBoxPanel>();
        private readonly Stopwatch m_watch = new Stopwatch();
        private readonly Timer m_timer = new Timer();
        private int m_holds;

        public AnimationClock()
        {
            m_timer.Interval = 10;
            m_timer.Tick += (sender, e) => ShowFrames();
        }

        /// <summary>
        /// Keeps playback from starting until Release, while several panels
        /// load their pictures one after another.
        /// </summary>
        public void Hold()
        {
            m_holds++;
            Stop();
        }

        public void Release()
        {
            if (m_holds > 0)
                m_holds--;
            TryStart();
        }

        /// <summary>A panel that is loading an animation: playback waits for it.</summary>
        internal void Add(PictureBoxPanel panel)
        {
            if (!m_panels.Contains(panel))
                m_panels.Add(panel);
            Stop();
        }

        internal void Remove(PictureBoxPanel panel)
        {
            if (m_panels.Remove(panel))
            {
                Stop();
                TryStart();
            }
        }

        /// <summary>Called by a panel once its animation's frames are ready.</summary>
        internal void Ready()
        {
            TryStart();
        }

        // Every waiting panel shows its first frame, so all start from it.
        private void Stop()
        {
            m_timer.Stop();
            m_watch.Reset();
            ShowFramesAt(0);
        }

        private void TryStart()
        {
            if (m_holds > 0 || m_panels.Count == 0 || m_timer.Enabled)
                return;
            foreach (PictureBoxPanel panel in m_panels)
                if (!panel.AnimationReady)
                    return;
            m_watch.Restart();
            m_timer.Start();
        }

        private void ShowFrames()
        {
            ShowFramesAt(m_watch.ElapsedMilliseconds);
        }

        // Every panel's new frame is made ready before any is invalidated, so
        // that painting them takes no decoding or scaling; the pair view
        // paints its two panels as one picture (ResultsPreviewDuplPair).
        private void ShowFramesAt(long ms)
        {
            List<PictureBoxPanel> changed = new List<PictureBoxPanel>();
            foreach (PictureBoxPanel panel in m_panels)
                if (panel.ShowAnimationAt(ms))
                    changed.Add(panel);
            foreach (PictureBoxPanel panel in changed)
                panel.Invalidate();
        }
    }

    /// <summary>
    /// An animated picture's timing and, unless it is too large to keep,
    /// its frames decoded in advance, so that drawing one costs no decoding.
    /// </summary>
    internal sealed class AnimationFrames : IDisposable
    {
        // Decoded frames kept for one picture, in bytes. A larger animation
        // is played by selecting each frame in the picture itself, which
        // decodes it while it is painted.
        public const long DECODED_BYTES_MAX = 512L * 1024 * 1024;

        private const int PROPERTY_TAG_FRAME_DELAY = 0x5100;
        private const int PROPERTY_TAG_LOOP_COUNT = 0x5101;
        // The delay given to a frame whose own is 0, as ImageAnimator does.
        private const int ZERO_DELAY_MS = 40;

        /// <summary>The decoded frames; null when the picture is too large to keep them.</summary>
        public Bitmap[] Frames { get; private set; }
        public int Count { get { return m_frameEnds.Length; } }

        private long[] m_frameEnds;
        private long m_duration;
        private int m_loopCount;

        /// <summary>
        /// Reads the timing of an animated picture and decodes its frames.
        /// The picture's active frame is changed: give it one of its own.
        /// </summary>
        public static AnimationFrames Read(Image image)
        {
            AnimationFrames animation = new AnimationFrames();
            int count = image.GetFrameCount(FrameDimension.Time);
            byte[] delays = PropertyValue(image, PROPERTY_TAG_FRAME_DELAY);
            byte[] loops = PropertyValue(image, PROPERTY_TAG_LOOP_COUNT);
            animation.m_loopCount = loops != null && loops.Length >= 2 ? BitConverter.ToInt16(loops, 0) : 0;
            animation.m_frameEnds = new long[count];
            for (int i = 0; i < count; i++)
            {
                int delay = delays != null && delays.Length >= 4 * (i + 1) ? BitConverter.ToInt32(delays, 4 * i) * 10 : 0;
                animation.m_duration += delay > 0 ? delay : ZERO_DELAY_MS;
                animation.m_frameEnds[i] = animation.m_duration;
            }
            if ((long)image.Width * image.Height * 4 * count <= DECODED_BYTES_MAX)
            {
                Bitmap[] frames = new Bitmap[count];
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        image.SelectActiveFrame(FrameDimension.Time, i);
                        frames[i] = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics graphics = Graphics.FromImage(frames[i]))
                        {
                            graphics.CompositingMode = CompositingMode.SourceCopy;
                            graphics.DrawImage(image, 0, 0, image.Width, image.Height);
                        }
                    }
                    animation.Frames = frames;
                }
                catch
                {
                    foreach (Bitmap frame in frames)
                        frame?.Dispose();
                }
            }
            return animation;
        }

        private static byte[] PropertyValue(Image image, int id)
        {
            if (Array.IndexOf(image.PropertyIdList, id) < 0)
                return null;
            return image.GetPropertyItem(id).Value;
        }

        /// <summary>
        /// The frame shown this many milliseconds after the start. A loop
        /// count, where the file gives one, is kept as ImageAnimator keeps it:
        /// the animation plays once more than the count and stops on its
        /// last frame.
        /// </summary>
        public int FrameAt(long ms)
        {
            if (m_duration <= 0)
                return 0;
            if (m_loopCount > 0 && ms >= m_duration * (m_loopCount + 1))
                return Count - 1;
            long t = ms % m_duration;
            int index = Array.BinarySearch(m_frameEnds, t);
            index = index >= 0 ? index + 1 : ~index;
            return Math.Min(index, Count - 1);
        }

        public void Dispose()
        {
            if (Frames != null)
                foreach (Bitmap frame in Frames)
                    frame.Dispose();
            Frames = null;
        }
    }
}
