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
using System.Diagnostics;
using System.Drawing;
using System.ComponentModel;
using System.IO;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class ImagePreviewPanel : TableLayoutPanel
    {
        private const int MAX_PATH = 260;

        public enum Position
        {
            Left,
            Top,
            Right,
            Bottom
        }
        private Position m_position;

        private CoreDll.RenameCurrentType m_renameCurrentType;
        /// <summary>
        /// Переименовывать первую или вторую картинку.
        /// </summary>
        public CoreDll.RenameCurrentType RenameCurrentType {get{return m_renameCurrentType;}}
        
        private const int IBW = 1;//Internal border width
        private const int EBW = 2;//External border width

        private CoreLib m_core;
        private Options m_options;
        private ResultsListView m_resultsListView;

        private int m_group;
        /// <summary>
        /// Группа дубликатов.
        /// </summary>
        public int Group { get { return m_group; } }
        
        private CoreImageInfo m_currentImageInfo;
        public CoreImageInfo CurrentImageInfo { get { return m_currentImageInfo; } }
        private CoreImageInfo m_neighbourImageInfo;
        public CoreImageInfo NeighbourImageInfo { get { return m_neighbourImageInfo; } }
        
        private PictureBoxPanel m_pictureBoxPanel;
        private SelectableLabel m_fileSizeLabel;
        private SelectableLabel m_imageSizeLabel;
        private SelectableLabel m_imageTypeLabel;
        private SelectableLabel m_imageBlocknessLabel;
        private SelectableLabel m_imageBlurringLabel;
        private Label m_imageExifLabel;
        private SelectableLabel m_pathLabel;
        private ToolTip m_toolTip;

        public ImagePreviewPanel(CoreLib core, Options options, ResultsListView resultsListView, Position position)
        {
            m_core = core;
            m_options = options;
            m_resultsListView = resultsListView;
            InitializeComponents();
            SetPosition(position);
        }
        
        // Запускается инициализация один раз при создание формы.
        private void InitializeComponents()
        {
            Strings s = Resources.Strings.Current;

            Location = new System.Drawing.Point(0, 0);
            Margin = new Padding(0);
            Padding = new Padding(0);
            Dock = DockStyle.Fill;
            
            ColumnCount = 1;
            RowCount = 2;

            m_pictureBoxPanel = new PictureBoxPanel(m_core, m_options);
            m_pictureBoxPanel.ContextMenuStrip = new ImagePreviewContextMenu(m_core, m_options, m_resultsListView.CoreOptions, this, m_resultsListView);
            
            m_fileSizeLabel = new SelectableLabel();
            m_fileSizeLabel.Release = ReleaseLabel;
            m_fileSizeLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_fileSizeLabel);
            m_fileSizeLabel.Padding = new Padding(1, 3, 1, 0);
            m_fileSizeLabel.TextAlign = ContentAlignment.TopCenter;
            m_fileSizeLabel.AutoSize = true;
            
            m_imageSizeLabel = new SelectableLabel();
            m_imageSizeLabel.Release = ReleaseLabel;
            m_imageSizeLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_imageSizeLabel);
            m_imageSizeLabel.Padding = new Padding(1, 3, 1, 0);
            m_imageSizeLabel.Margin = new Padding(IBW, 0, 0, 0);
            m_imageSizeLabel.TextAlign = ContentAlignment.TopCenter;
            m_imageSizeLabel.AutoSize = true;

            m_imageBlocknessLabel = new SelectableLabel();
            m_imageBlocknessLabel.Release = ReleaseLabel;
            m_imageBlocknessLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_imageBlocknessLabel);
            m_imageBlocknessLabel.Padding = new Padding(1, 3, 1, 0);
            m_imageBlocknessLabel.Margin = new Padding(IBW, 0, 0, 0);
            m_imageBlocknessLabel.TextAlign = ContentAlignment.TopCenter;
            m_imageBlocknessLabel.AutoSize = true;

            m_imageBlurringLabel = new SelectableLabel();
            m_imageBlurringLabel.Release = ReleaseLabel;
            m_imageBlurringLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_imageBlurringLabel);
            m_imageBlurringLabel.Padding = new Padding(1, 3, 1, 0);
            m_imageBlurringLabel.Margin = new Padding(IBW, 0, 0, 0);
            m_imageBlurringLabel.TextAlign = ContentAlignment.TopCenter;
            m_imageBlurringLabel.AutoSize = true;

            m_imageTypeLabel = new SelectableLabel();
            m_imageTypeLabel.Release = ReleaseLabel;
            m_imageTypeLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_imageTypeLabel);
            m_imageTypeLabel.Padding = new Padding(1, 3, 1, 0);
            m_imageTypeLabel.Margin = new Padding(IBW, 0, 0, 0);
            m_imageTypeLabel.TextAlign = ContentAlignment.TopCenter;
            m_imageTypeLabel.AutoSize = true;

            m_imageExifLabel = new Label();
            m_imageExifLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_imageExifLabel);
            m_imageExifLabel.Padding = new Padding(1, 3, 1, 0);
            m_imageExifLabel.Margin = new Padding(IBW, 0, 0, 0);
            m_imageExifLabel.TextAlign = ContentAlignment.TopCenter;
            m_imageExifLabel.AutoSize = true;
            m_imageExifLabel.Text = s.ImagePreviewPanel_EXIF_Text;
            m_imageExifLabel.Visible = false;

            m_pathLabel = new SelectableLabel();
            m_pathLabel.Release = ReleaseLabel;
            m_pathLabel.Location = new Point(0, 0);
            m_pathLabel.Dock = DockStyle.Fill;
            ThemeColors.SetBorder(m_pathLabel);
            m_pathLabel.Padding = new Padding(1, 3, 1, 0);
            m_pathLabel.MiddleEllipsis = true;
            m_pathLabel.DoubleClick += new EventHandler(RenameImage);

            m_toolTip = new ToolTip();
            m_toolTip.ShowAlways = true;
            m_toolTip.SetToolTip(m_imageBlocknessLabel, s.ResultsListView_Blockiness_Column_Text);
            m_toolTip.SetToolTip(m_imageBlurringLabel, s.ResultsListView_Blurring_Column_Text);
            // Свойство AutomaticDelay позволяет установить одно значение задержки, которое затем используется для установки значений свойствAutoPopDelay, InitialDelay и ReshowDelay. Каждый раз при установке свойства AutomaticDelay устанавливаются следующие значения по умолчанию.
            //m_toolTip.AutomaticDelay = 500;
            // Интервал времени, в миллисекундах, в течение которого указатель мыши должен оставаться в границах элемента управления, прежде чем появится окно всплывающей подсказки.
            // Равно значению свойства AutomaticDelay. 
            m_toolTip.InitialDelay = 500;
            // Получает или задает интервал времени, который должен пройти перед появлением окна очередной всплывающей подсказки при перемещении указателя мыши с одного элемента управления на другой.
            // Одна пятая значения свойства AutomaticDelay. 
            m_toolTip.ReshowDelay = 1;
            // Период времени, в миллисекундах, ToolTip остается видимыми, когда указатель неподвижн на элементе управления. Значение по умолчанию - 5000. 
            // В десять раз больше, чем значение свойства AutomaticDelay. 
            // you cannot set the AutoPopDelay time higher than an Int16.MaxValue (i.e. 32767) and have it working. Using the tooltip Show() method leads to the same result. Any value higher than 32767 leads the timer to be reset to 5000ms.
            m_toolTip.AutoPopDelay = Int16.MaxValue;
        }

        /// <summary>
        /// Set information in image panel.
        /// Установка информации в панели изображения.
        /// </summary>
        private void SetImageInfo(CoreImageInfo currentImageInfo, CoreImageInfo neighbourImageInfo)
        {
            /*bool updateCurrent = UpdateImageInfo(ref m_currentImageInfo, currentImageInfo);
            bool updateNeighbour = UpdateImageInfo(ref m_neighbourImageInfo, neighbourImageInfo);*/
            bool updateCurrent = true;
            bool updateNeighbour = true;
            if (!m_options.resultsOptions.ShowNeighboursImages)
            {
                m_currentImageInfo = currentImageInfo;
                m_neighbourImageInfo = neighbourImageInfo;
            }
            else
            {
                updateCurrent = UpdateImageInfo(ref m_currentImageInfo, currentImageInfo);
                updateNeighbour = UpdateImageInfo(ref m_neighbourImageInfo, neighbourImageInfo);
            }
            if (updateCurrent)
            {
                m_pictureBoxPanel.UpdateImage(currentImageInfo);
                m_fileSizeLabel.Text = m_currentImageInfo.GetFileSizeString();
                m_imageSizeLabel.Text = m_currentImageInfo.GetImageSizeString();
                m_imageBlocknessLabel.Text = m_currentImageInfo.GetBlockinessString();
                m_imageBlurringLabel.Text = m_currentImageInfo.GetBlurringString();
                m_imageTypeLabel.Text = m_currentImageInfo.type == CoreDll.ImageType.None ? "   " : m_currentImageInfo.GetImageTypeString();
                if (currentImageInfo.exifInfo.isEmpty == CoreDll.FALSE)
                {
                    m_imageExifLabel.Visible = true;
                    SetExifTooltip(currentImageInfo);
                }
                else
                    m_imageExifLabel.Visible = false;
                m_pathLabel.Text = m_currentImageInfo.path;
                if (m_neighbourImageInfo != null) //подсветка highlight
                {
                    MarkDifferences();
                    m_imageTypeLabel.ForeColor = m_currentImageInfo.type != m_neighbourImageInfo.type ?
                            ThemeColors.Worse : ThemeColors.Text;
                    m_fileSizeLabel.ForeColor = m_currentImageInfo.size < m_neighbourImageInfo.size ?
                            ThemeColors.Worse : ThemeColors.Text;
                    m_imageBlocknessLabel.ForeColor = m_currentImageInfo.blockiness > m_neighbourImageInfo.blockiness ?
                            ThemeColors.Worse : ThemeColors.Text;
                    m_imageBlurringLabel.ForeColor = m_currentImageInfo.blurring > m_neighbourImageInfo.blurring ?
                            ThemeColors.Worse : ThemeColors.Text;
                    m_imageExifLabel.ForeColor = ExifEqual(m_currentImageInfo.exifInfo, m_neighbourImageInfo.exifInfo) ?
                        ThemeColors.Text : ThemeColors.Worse;
                }
            }
            else if (m_neighbourImageInfo != null)
            {
                    MarkDifferences();
                m_imageTypeLabel.ForeColor = m_currentImageInfo.type != m_neighbourImageInfo.type ?
                        ThemeColors.Worse : ThemeColors.Text;
                m_fileSizeLabel.ForeColor = m_currentImageInfo.size < m_neighbourImageInfo.size ?
                        ThemeColors.Worse : ThemeColors.Text;
                m_imageBlocknessLabel.ForeColor = m_currentImageInfo.blockiness > m_neighbourImageInfo.blockiness ?
                        ThemeColors.Worse : ThemeColors.Text;
                m_imageBlurringLabel.ForeColor = m_currentImageInfo.blurring > m_neighbourImageInfo.blurring ?
                        ThemeColors.Worse : ThemeColors.Text;
                m_imageExifLabel.ForeColor = ExifEqual(m_currentImageInfo.exifInfo, m_neighbourImageInfo.exifInfo) ?
                    ThemeColors.Text : ThemeColors.Worse;
            }
            if (updateCurrent || updateNeighbour)
            {
                Size neighbourSizeMax = new Size(0, 0);
                if(m_neighbourImageInfo != null)
                    neighbourSizeMax = new Size((int)m_neighbourImageInfo.width, (int)m_neighbourImageInfo.height);
                m_pictureBoxPanel.UpdateImagePadding(neighbourSizeMax);
                Refresh();
            }
        }

        // Back to the results list, with the key that ended the selecting.
        private void ReleaseLabel(KeyEventArgs key)
        {
            m_resultsListView.Focus();
            if (key != null)
                m_resultsListView.SetKeyDownEvent(key);
        }

        // Against the other image: each number of the resolution that is
        // lesser, and what differs in the file name.
        private void MarkDifferences()
        {
            m_imageSizeLabel.ClearMarks();
            foreach (CharacterRange number in DataGridViewMarkedTextBoxCell.LesserNumbers(m_currentImageInfo, m_neighbourImageInfo))
                m_imageSizeLabel.AddMark(number.First, number.Length, ThemeColors.Worse);

            m_pathLabel.ClearMarks();
            string name = Path.GetFileName(m_currentImageInfo.path);
            string other = Path.GetFileName(m_neighbourImageInfo.path);
            if (name != other)
            {
                int place = m_currentImageInfo.path.Length - name.Length;
                foreach (DataGridViewDoubleTextBoxCell.DiffSegment segment in DataGridViewDoubleTextBoxCell.BuildDiffSegments(name, other))
                {
                    if (segment.IsDifferent)
                        m_pathLabel.AddMark(place, segment.Text.Length, ThemeColors.Worse);
                    place += segment.Text.Length;
                }
            }
        }

        /// <summary>
        /// Проверяет, нужно ли обновление текущей информации об изображении.
        /// </summary>
        static private bool UpdateImageInfo(ref CoreImageInfo oldImageInfo, CoreImageInfo newImageInfo)
        {
            if (oldImageInfo == null || 
                oldImageInfo.path.CompareTo(newImageInfo.path) != 0 ||
                oldImageInfo.size != newImageInfo.size || 
                oldImageInfo.time != newImageInfo.time)
            {
                oldImageInfo = newImageInfo;
                return true;
            }
            return false;
        }

        public void SetResult(CoreResult result)
        {
            if(result.type == CoreDll.ResultType.None)
                throw new Exception("Bad result type!");

            m_group = result.group;

            switch(m_position)
            {
            case Position.Left:
            case Position.Top:
                if (result.type == CoreDll.ResultType.DuplImagePair)
                    SetImageInfo(result.first, result.second);
                else
                    SetImageInfo(result.first, null);

                break;
            case Position.Right:
            case Position.Bottom:
                if (result.type == CoreDll.ResultType.DuplImagePair)
                    SetImageInfo(result.second, result.first);
                else
                    SetImageInfo(result.second, null);
                break;
            }
        }
        
        /// <summary>
        /// Adding controls in panel
        /// Добавление контролеров на панель
        /// </summary>
        public void SetPosition(Position position)
        {
            m_position = position;
            switch (m_position)
            {
                case Position.Left:
                case Position.Top:
                    m_renameCurrentType = CoreDll.RenameCurrentType.First;
                    break;
                case Position.Right:
                case Position.Bottom:
                    m_renameCurrentType = CoreDll.RenameCurrentType.Second;
                    break;
            }

            m_pictureBoxPanel.Position = m_position;
            
            TableLayoutPanel infoLayout = InitFactory.Layout.Create(7, 1); //number of controls in panel
            infoLayout.Height = m_imageSizeLabel.Height;
            if (m_position != Position.Left)
            {
                m_pathLabel.TextAlign = ContentAlignment.TopLeft;
            
                m_fileSizeLabel.Margin = new Padding(EBW, 0, 0, 0);
                m_pathLabel.Margin = new Padding(IBW, 0, EBW, 0);

                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//fileSizeLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageSizeLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageBlocknessLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageBlurringLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageTypeLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageExifLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));//pathLabel

                infoLayout.Controls.Add(m_fileSizeLabel, 0, 0);
                infoLayout.Controls.Add(m_imageSizeLabel, 1, 0);
                infoLayout.Controls.Add(m_imageBlocknessLabel, 2, 0);
                infoLayout.Controls.Add(m_imageBlurringLabel, 3, 0);
                infoLayout.Controls.Add(m_imageTypeLabel, 4, 0);
                infoLayout.Controls.Add(m_imageExifLabel, 5, 0);
                infoLayout.Controls.Add(m_pathLabel, 6, 0);
            }
            else
            {
                m_pathLabel.TextAlign = ContentAlignment.TopRight;
                
                m_pathLabel.Margin = new Padding(EBW, 0, 0, 0);
                m_fileSizeLabel.Margin = new Padding(IBW, 0, EBW, 0);

                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));//pathLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageExifLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageTypeLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageBlurringLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageBlocknessLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//imageSizeLabel
                infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));//fileSizeLabel

                infoLayout.Controls.Add(m_pathLabel, 0, 0);
                infoLayout.Controls.Add(m_imageTypeLabel, 1, 0);
                infoLayout.Controls.Add(m_imageBlurringLabel, 2, 0);
                infoLayout.Controls.Add(m_imageBlocknessLabel, 3, 0); 
                infoLayout.Controls.Add(m_imageSizeLabel, 4, 0);
                infoLayout.Controls.Add(m_imageExifLabel, 5, 0);
                infoLayout.Controls.Add(m_fileSizeLabel, 6, 0);
            }

            Controls.Clear();
            RowStyles.Clear();
            if(m_position == Position.Bottom)
            {
                m_pictureBoxPanel.Margin = new Padding(EBW, IBW, EBW, EBW);
                infoLayout.Margin = new Padding(0, EBW, 0, 0);
                
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                Controls.Add(infoLayout, 0, 0);
                Controls.Add(m_pictureBoxPanel, 0, 1);
            }
            else
            {
                m_pictureBoxPanel.Margin = new Padding(EBW, EBW, EBW, IBW);
                infoLayout.Margin = new Padding(0, 0, 0, EBW);
                
                RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                Controls.Add(m_pictureBoxPanel, 0, 0);
                Controls.Add(infoLayout, 0, 1);
            }
        }

        public void RenameImage(object sender, EventArgs e)
        {
            FileInfo fileInfo = new FileInfo(m_currentImageInfo.path);
            SaveFileDialog dialog = new SaveFileDialog();
            dialog.FileName = fileInfo.FullName;
            dialog.OverwritePrompt = false;
            dialog.AddExtension = true;
            dialog.CheckPathExists = true;
            dialog.DefaultExt = fileInfo.Extension;
            dialog.FileOk += new System.ComponentModel.CancelEventHandler(OnRenameImageDialogFileOk);
            dialog.Title = Resources.Strings.Current.ImagePreviewContextMenu_RenameImageItem_Text;
            dialog.InitialDirectory = fileInfo.Directory.ToString();
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                m_resultsListView.RenameCurrent(m_renameCurrentType, dialog.FileName);
            }
        }

        private void OnRenameImageDialogFileOk(object sender, CancelEventArgs e)
        {
            SaveFileDialog dialog = (SaveFileDialog)sender;
            FileInfo oldFileInfo = new FileInfo(m_currentImageInfo.path);
            FileInfo newFileInfo = new FileInfo(dialog.FileName);
            if (newFileInfo.FullName != oldFileInfo.FullName && newFileInfo.Exists)
            {
                MessageBox.Show(Resources.Strings.Current.ErrorMessage_FileAlreadyExists,
                    dialog.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                e.Cancel = true;
            }
            else if (newFileInfo.Extension != oldFileInfo.Extension && newFileInfo.Extension.Length > 0)
            {
                e.Cancel = MessageBox.Show(Resources.Strings.Current.WarningMessage_ChangeFileExtension, 
                    dialog.Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.Cancel;
            }
        }

        private List<string> GetExifList(CoreImageInfo currentImageInfo, Strings s)
        {
            List<string> exifList = new List<string>();
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.imageDescription))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_ImageDescription + currentImageInfo.exifInfo.imageDescription);
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.equipMake))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_EquipMake + currentImageInfo.exifInfo.equipMake);
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.equipModel))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_EquipModel + currentImageInfo.exifInfo.equipModel);
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.softwareUsed))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_SoftwareUsed + currentImageInfo.exifInfo.softwareUsed);
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.dateTime))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_DateTime + currentImageInfo.exifInfo.dateTime);
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.artist))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_Artist + currentImageInfo.exifInfo.artist);
            if (!String.IsNullOrEmpty(currentImageInfo.exifInfo.userComment))
                exifList.Add(s.ImagePreviewPanel_EXIF_Tooltip_UserComment + currentImageInfo.exifInfo.userComment);
            return exifList;
        }

        /// <summary>
        /// Устанавливает значение подсказки tooltip для надписи EXIF.
        /// </summary>
        private void SetExifTooltip(CoreImageInfo currentImageInfo)
        {
            Strings s = Resources.Strings.Current;
            string exifSting = String.Empty;

            List<string> exifList = GetExifList(currentImageInfo, s);

            if (exifList.Count > 0)
            {
                for (int i = 0; i < exifList.Count - 1; i++)
                {
                    exifSting = exifSting + exifList[i];
                    exifSting = exifSting + Environment.NewLine;
                }
                exifSting = exifSting + exifList[exifList.Count - 1];

                m_toolTip.SetToolTip(m_imageExifLabel, exifSting);
            }
        }

        /// <summary>
        /// Изменение подсказки EXIF при смене языка.
        /// </summary>
        /// <param name="result"></param>
        public void UpdateExifTooltip(CoreResult result)
        {
            if (result.type == CoreDll.ResultType.None)
                throw new Exception("Bad result type!");

            switch (m_position)
            {
                case Position.Left:
                case Position.Top:
                    if (result.first.exifInfo.isEmpty == CoreDll.FALSE)
                        SetExifTooltip(result.first);
                    break;
                case Position.Right:
                case Position.Bottom:
                    if (result.second.exifInfo.isEmpty == CoreDll.FALSE)
                        SetExifTooltip(result.second);
                    break;
            }
        }

        /// <summary>
        /// Проверка равны ли Exif.
        /// </summary>
        private bool ExifEqual(CoreDll.adImageExifW imageExif1, CoreDll.adImageExifW imageExif2)
        {
            if (imageExif1.isEmpty != imageExif2.isEmpty)
                return false;
            if (imageExif1.isEmpty != CoreDll.FALSE)
                return true;

            return string.Equals(imageExif1.artist, imageExif2.artist, StringComparison.CurrentCulture) &&
                string.Equals(imageExif1.dateTime, imageExif2.dateTime, StringComparison.CurrentCulture) &&
                string.Equals(imageExif1.equipMake, imageExif2.equipMake, StringComparison.CurrentCulture) &&
                string.Equals(imageExif1.equipModel, imageExif2.equipModel, StringComparison.CurrentCulture) &&
                string.Equals(imageExif1.imageDescription, imageExif2.imageDescription, StringComparison.CurrentCulture) &&
                string.Equals(imageExif1.softwareUsed, imageExif2.softwareUsed, StringComparison.CurrentCulture) &&
                string.Equals(imageExif1.userComment, imageExif2.userComment, StringComparison.CurrentCulture);
        }

        /// <summary>The shown picture, or null.</summary>
        public Bitmap GetBitmap()
        {
            return m_pictureBoxPanel.Bitmap;
        }

        /// <summary>
        /// A picture resized to the normalized size the highlighted
        /// differences are found on, or null.
        /// </summary>
        public static Bitmap Normalize(Bitmap bitmap, ResultsOptions options)
        {
            if (bitmap != null && options.NormalizedSizeOfImage > 16)
            {
                Size smallSize = new Size(options.NormalizedSizeOfImage, options.NormalizedSizeOfImage);
                return ResizeImage(bitmap, smallSize);
            }
            return null;
        }

        /// <summary>
        /// A normalized picture (Normalize) cut into the fragments
        /// the highlighted differences are found in.
        /// </summary>
        public static ComparableBitmap[] GetImageFragments(Bitmap bitmap, ResultsOptions options)
        {
            int amountOfFragments = options.AmountOfFragmentsOnX * options.AmountOfFragmentsOnY;
            ComparableBitmap[] fragments = new ComparableBitmap[amountOfFragments];
            int widthOfFragment = bitmap.Width / options.AmountOfFragmentsOnX;
            int heightOfFragment = bitmap.Height / options.AmountOfFragmentsOnX;

            for (int i = 0, x = 0, y = 0; i < amountOfFragments; i++)
            {
                Rectangle rectangle = new Rectangle(x, y, widthOfFragment, heightOfFragment);
                fragments[i] = new ComparableBitmap(bitmap, rectangle);

                x += widthOfFragment;
                if (x >= bitmap.Width)
                {
                    x = 0;
                    y = y + heightOfFragment;
                }
            }

            return fragments;
        }

        public void SetDifference(List<Rectangle> rectangles)
        {
            m_pictureBoxPanel.SetDifference(rectangles);
        }

        public void ClearDifference()
        {
            m_pictureBoxPanel.ClearDifference();
        }

        public static Bitmap ResizeImage(Bitmap imgToResize, Size size)
        {
            try
            {
                Bitmap b = new Bitmap(size.Width, size.Height);
                using (Graphics g = Graphics.FromImage((Image)b))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(imgToResize, new Rectangle(0, 0, size.Width, size.Height),
                       0, 0, imgToResize.Width, imgToResize.Height, GraphicsUnit.Pixel);
                }
                return b;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
            return null;
        }

    }
}
