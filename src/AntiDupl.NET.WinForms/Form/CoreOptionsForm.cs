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
using System.IO;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;
using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.WinForms
{
    public class CoreOptionsForm : Form
    {
        static public int THRESHOLD_DIFFERENCE_MAX_SQUARED_SUM = 15;
        static public int THRESHOLD_DIFFERENCE_MAX_SSIM = 50;
        static public int THRESHOLD_DIFFERENCE_DEFAULT_SQUARED_SUM = 5;
        static public int THRESHOLD_DIFFERENCE_DEFAULT_SSIM = 20;
        static public int THRESHOLD_DIFFERENCE_MAX_LOCAL_COLOR = 50;
        static public int THRESHOLD_DIFFERENCE_DEFAULT_LOCAL_COLOR = 4;
        // In Butteraugli's own units, not percent, and they grow with the
        // working size: a default per size, between the largest score of a
        // compressed or resized copy and the closest version in test pictures.
        static public int THRESHOLD_DIFFERENCE_MAX_BUTTERAUGLI = 50;
        static private readonly Dictionary<int, double> THRESHOLD_DIFFERENCE_DEFAULT_BUTTERAUGLI =
            new Dictionary<int, double> { { 384, 7.5 }, { 512, 9 }, { 768, 12 }, { 1024, 13 } };
        // The second threshold worth using, shown beside the list: it adds the
        // copies the default misses, and some versions. Above it, on pairs
        // judged by hand, versions outnumber copies.
        static private readonly Dictionary<int, double> THRESHOLD_DIFFERENCE_WIDE_BUTTERAUGLI =
            new Dictionary<int, double> { { 384, 11 }, { 512, 13 }, { 768, 15 }, { 1024, 16 } };

        /// <summary>Whether an algorithm's differences are Butteraugli's scores.</summary>
        static public bool IsButteraugli(AlgorithmComparing algorithm)
        {
            return algorithm == AlgorithmComparing.Butteraugli || algorithm == AlgorithmComparing.ButteraugliAligned;
        }

        /// <summary>The highest threshold the lists offer for an algorithm.</summary>
        static public int ThresholdMax(AlgorithmComparing algorithm)
        {
            if (algorithm == AlgorithmComparing.SquaredSum)
                return THRESHOLD_DIFFERENCE_MAX_SQUARED_SUM;
            if (algorithm == AlgorithmComparing.LocalColor)
                return THRESHOLD_DIFFERENCE_MAX_LOCAL_COLOR;
            if (IsButteraugli(algorithm))
                return THRESHOLD_DIFFERENCE_MAX_BUTTERAUGLI;
            return THRESHOLD_DIFFERENCE_MAX_SSIM;
        }

        /// <summary>
        /// The threshold an algorithm starts with when it is chosen, and
        /// Butteraugli's when its working size is.
        /// </summary>
        static public double ThresholdDefault(AlgorithmComparing algorithm, int butteraugliSize)
        {
            if (algorithm == AlgorithmComparing.SquaredSum)
                return THRESHOLD_DIFFERENCE_DEFAULT_SQUARED_SUM;
            if (algorithm == AlgorithmComparing.LocalColor)
                return THRESHOLD_DIFFERENCE_DEFAULT_LOCAL_COLOR;
            if (IsButteraugli(algorithm))
            {
                double threshold;
                return THRESHOLD_DIFFERENCE_DEFAULT_BUTTERAUGLI.TryGetValue(butteraugliSize, out threshold) ? threshold :
                    THRESHOLD_DIFFERENCE_DEFAULT_BUTTERAUGLI[CoreCompareOptions.BUTTERAUGLI_SIZE_DEFAULT];
            }
            return THRESHOLD_DIFFERENCE_DEFAULT_SSIM;
        }

        /// <summary>
        /// What a threshold is measured on: the algorithm, and for Butteraugli
        /// also the working size, since its scores grow with it.
        /// </summary>
        static public string ThresholdScale(AlgorithmComparing algorithm, int butteraugliSize)
        {
            return IsButteraugli(algorithm) ? algorithm + " " + butteraugliSize : algorithm.ToString();
        }

        /// <summary>
        /// Keeps the threshold in use on the scale being left, and returns the
        /// one for the new scale: the one last used there, else its default.
        /// Without remember, only the new scale's default.
        /// </summary>
        static public double SwitchThreshold(Options options, bool remember, string from, double threshold,
            AlgorithmComparing algorithm, int butteraugliSize)
        {
            if (!remember)
                return ThresholdDefault(algorithm, butteraugliSize);
            options.RememberThreshold(from, threshold);
            return options.RememberedThreshold(ThresholdScale(algorithm, butteraugliSize), ThresholdDefault(algorithm, butteraugliSize));
        }

        /// <summary>
        /// The thresholds the lists offer for an algorithm. Butteraugli's
        /// copies and versions lie apart by points, not fractions: halves up
        /// to 10, then whole points to 20, then fives.
        /// </summary>
        static public double[] ThresholdValues(AlgorithmComparing algorithm)
        {
            if (!IsButteraugli(algorithm))
                return CoreCompareOptions.ThresholdSteps(ThresholdMax(algorithm));
            var steps = new List<double>();
            for (int i = 0; i <= 20; i++)
                steps.Add(i * 0.5);
            for (int i = 11; i <= 20; i++)
                steps.Add(i);
            for (int i = 25; i <= THRESHOLD_DIFFERENCE_MAX_BUTTERAUGLI; i += 5)
                steps.Add(i);
            return steps.ToArray();
        }

        /// <summary>
        /// Fills a list with an algorithm's thresholds. An item's value is the
        /// threshold in hundredths, since LabeledComboBox.Value holds a whole
        /// number. Butteraugli's have no unit.
        /// </summary>
        static public void FillThresholds(ComboBox comboBox, AlgorithmComparing algorithm)
        {
            string format = IsButteraugli(algorithm) ? "{0:0.##}" : "{0:0.##} %";
            comboBox.Items.Clear();
            foreach (double value in ThresholdValues(algorithm))
                comboBox.Items.Add(new LabeledComboBox.Value((int)Math.Round(value * 100), string.Format(format, value)));
        }

        /// <summary>Selects the listed threshold nearest to the value.</summary>
        static public void SelectThreshold(ComboBox comboBox, double value)
        {
            int best = -1;
            for (int i = 0; i < comboBox.Items.Count; i++)
                if (best < 0 || Math.Abs(((LabeledComboBox.Value)comboBox.Items[i]).value - value * 100) <
                    Math.Abs(((LabeledComboBox.Value)comboBox.Items[best]).value - value * 100))
                    best = i;
            comboBox.SelectedIndex = best;
        }

        static public double SelectedThreshold(ComboBox comboBox)
        {
            return ((LabeledComboBox.Value)comboBox.SelectedItem).value / 100.0;
        }

        static public int THRESHOLD_BLOCKINESS_MAX = 60;
        static public int THRESHOLD_BLURRING_MAX = 32;
        static public int IGNORE_FRAME_WIDTH_MAX = 12;
        static public int IGNORE_FRAME_WIDTH_STEP = 3;
        
        static public int FORM_WIDTH = 459;
        static public int FORM_HEIGHT = 565;
        static public int COMBO_BOX_WIDTH = 65;
        static public int COMBO_BOX_HEIGHT = 20;

        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_oldCoreOptions;
        private CoreOptions m_newCoreOptions;
        private CoreOptions m_defaultCoreOptions;
        private ResultsOptions m_oldResultsOptions;
        // Switching the algorithm remembers thresholds as it goes; Cancel
        // puts these back.
        private List<ThresholdChoice> m_oldThresholdChoices;
        private bool m_accepted = false;

        private Button m_okButton;
        private Button m_cancelButton;
        private Button m_setDefaultButton;
        private TabControl m_mainTabControl;

        private TabPage m_compareTabPage;
        private CheckBox m_checkOnEqualityCheckBox;
        private CheckBox m_transformedImageCheckBox;
        private CheckBox m_shiftedImageCheckBox;
        private CheckBox m_sizeControlCheckBox;
        private CheckBox m_typeControlCheckBox;
        private CheckBox m_ratioControlCheckBox;
        private LabeledComboBox m_algorithmComparingLabeledComboBox;
        private LabeledComboBox m_thresholdDifferenceLabeledComboBox;
        private Label m_thresholdHintLabel;
        private LabeledComboBox m_butteraugliSizeLabeledComboBox;
        private LabeledIntegerEdit m_minimalImageSizeLabeledIntegerEdit;
        private LabeledIntegerEdit m_maximalImageSizeLabeledIntegerEdit;
        private CheckBox m_compareInsideOneFolderCheckBox;
        private CheckBox m_compareInsideOneSearchPathCheckBox;
        private CheckBox m_skipHardlinksCheckBox;
        private CheckBox m_rememberThresholdsCheckBox;
        private CheckBox m_transparentAsShownCheckBox;
        private CheckBox m_ignoreTransparentCheckBox;

        private TabPage m_defectTabPage;
        private CheckBox m_checkOnDefectCheckBox;
        private CheckBox m_checkOnBlockinessCheckBox;
        private LabeledComboBox m_blockinessThresholdLabeledComboBox;
        private CheckBox m_checkOnBlockinessOnlyNotJpegCheckBox;
        private CheckBox m_checkOnBlurringCheckBox;
        private LabeledComboBox m_blurringThresholdLabeledComboBox;

        private TabPage m_searchTabPage;
        private GroupBox m_searchFileTypeGroupBox;
        private CheckBox m_bmpCheckBox;
        private CheckBox m_gifCheckBox;
        private CheckBox m_jpegCheckBox;
        private CheckBox m_pngCheckBox;
        private CheckBox m_tiffCheckBox;
        private CheckBox m_emfCheckBox;
        private CheckBox m_wmfCheckBox;
        private CheckBox m_exifCheckBox;
        private CheckBox m_iconCheckBox;
        private CheckBox m_jp2CheckBox;
        private CheckBox m_psdCheckBox;
        private CheckBox m_ddsCheckBox;
        private CheckBox m_tgaCheckBox;
        private CheckBox m_webpCheckBox;
        private CheckBox m_heifCheckBox;
        private CheckBox m_avifCheckBox;
        private CheckBox m_jxlCheckBox;
        private CheckBox m_searchSystemCheckBox;
        private CheckBox m_searchHiddenCheckBox;

        private TabPage m_advancedTabPage;
        private CheckBox m_deleteToRecycleBinCheckBox;
        private CheckBox m_mistakeDataBaseCheckBox;
        private LabeledComboBox m_ratioResolutionLabeledComboBox;
        private LabeledComboBox m_compareThreadCountLabeledComboBox;
        private LabeledComboBox m_collectThreadCountLabeledComboBox;
        private LabeledComboBox m_reducedImageSizeLabeledComboBox;
        private LabeledIntegerEdit m_undoQueueSizeLabeledIntegerEdit;
        private LabeledIntegerEdit m_resultCountMaxLabeledIntegerEdit;
        private LabeledIntegerEdit m_butteraugliCacheSizeLabeledIntegerEdit;
        private LabeledIntegerEdit m_butteraugliCachePercentLabeledIntegerEdit;
        private LabeledComboBox m_ignoreFrameWidthLabeledComboBox;
        private CheckBox m_useLibJpegTurboCheckBox;
        private LabeledComboBox m_alignedLevelLabeledComboBox;
        private LabeledIntegerEdit m_alignedTimeLimitLabeledIntegerEdit;

        private TabPage m_highlightTabPage;
        private CheckBox m_highlightDifferenceCheckBox;
        private LabeledNumericUpDown m_difrentValue;
        private CheckBox m_notHighlightIfFragmentsMoreThemCheckBox;
        private LabeledIntegerEdit m_maxFragmentsForDisableHighlightLabeledIntegerEdit;
        private CheckBox m_highlightAllDifferencesCheckBox;
        private LabeledIntegerEdit m_maxFragmentsForHighlightLabeledIntegerEdit;
        private LabeledIntegerEdit m_amountOfFragmentsOnXLabeledIntegerEdit;
        private LabeledIntegerEdit m_amountOfFragmentsOnYLabeledIntegerEdit;
        private LabeledIntegerEdit m_normalizedSizeOfImageLabeledIntegerEdit;
        private LabeledIntegerEdit m_penThicknessLabeledIntegerEdit;

        private TabPage m_imageDiffTabPage;
        private LabeledStringEdit m_imageDiffExecutablePathLabeledStringEdit;
        private LabeledStringEdit m_imageDiffExecutableArgumentsLabeledStringEdit;
        private LabeledStringEdit m_imageDiff2ExecutablePathLabeledStringEdit;
        private LabeledStringEdit m_imageDiff2ExecutableArgumentsLabeledStringEdit;

        /// <summary>
        /// Все компоненты иницализированы.
        /// </summary>
        private bool m_inited = false;
        // The algorithm the threshold list was filled for, and the
        // Butteraugli working size its threshold was chosen for.
        private AlgorithmComparing m_thresholdAlgorithm;
        private int m_thresholdButteraugliSize;

        public CoreOptionsForm(CoreLib core, Options options, CoreOptions coreOptions)
        {
            m_core = core;
            m_options = options;
            m_oldCoreOptions = coreOptions; //old options - cancel
            m_newCoreOptions = m_oldCoreOptions.Clone();  //new created options
            m_defaultCoreOptions = new CoreOptions(m_core, m_options.onePath); //default options
            m_oldResultsOptions = m_options.resultsOptions.Clone();
            m_oldThresholdChoices = ThresholdChoice.Clone(m_options.thresholdChoices);
            InitializeComponent();
            ThemeColors.Apply(this);
            UpdateStrings();
            GetOptions();
            UpdateItemsEnabling();
            m_inited = true;
        }

        void InitializeComponent()
        {
            ClientSize = new System.Drawing.Size(FORM_WIDTH, FORM_HEIGHT);
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            FormClosing += new FormClosingEventHandler(OnFormClosing);

            Resources.Help.Bind(this, Resources.Help.Options);

            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 2, 5);
            // The buttons need less than their row's share; the Compare tab's
            // last check box gets the rest, clear of the tab's bottom edge.
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 89F));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 11F));
            Controls.Add(mainTableLayoutPanel);

            m_mainTabControl = new TabControl();
            m_mainTabControl.Dock = DockStyle.Fill;
            m_mainTabControl.Location = new System.Drawing.Point(0, 0);
            mainTableLayoutPanel.Controls.Add(m_mainTabControl, 0, 0);

            InitilizeCompareTabPage();

            InitilizeDefectTabPage();

            InitilizeSearchTabPage();

            InitilizeAdvancedTabPage();

            InitilizeHighlightTabPage();

            InitilizeImageDiffTabPage();

            TableLayoutPanel mainButtonsTableLayoutPanel = InitFactory.Layout.Create(4, 1);
            mainButtonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            mainButtonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            mainButtonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            mainButtonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            mainTableLayoutPanel.Controls.Add(mainButtonsTableLayoutPanel, 0, 1);

            m_okButton = new Button();
            m_okButton.Click += new EventHandler(OnOkButtonClick);
            mainButtonsTableLayoutPanel.Controls.Add(m_okButton, 1, 0);

            m_cancelButton = new Button();
            m_cancelButton.Click += new EventHandler(OnCancelButtonClick);
            mainButtonsTableLayoutPanel.Controls.Add(m_cancelButton, 2, 0);
            CancelButton = m_cancelButton;

            m_setDefaultButton = new Button();
            m_setDefaultButton.AutoSize = true;
            m_setDefaultButton.Width = 100;
            m_setDefaultButton.Click += new EventHandler(OnSetDefaultButtonClick);
            mainButtonsTableLayoutPanel.Controls.Add(m_setDefaultButton, 3, 0);
        }

        private void InitilizeCompareTabPage()
        {
            m_compareTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_compareTabPage);

            TableLayoutPanel checkTableLayoutPanel = InitFactory.Layout.Create(1, 15, 5); //column, row, padding
            checkTableLayoutPanel.AutoScroll = true;
            m_compareTabPage.Controls.Add(checkTableLayoutPanel);

            m_checkOnEqualityCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_checkOnEqualityCheckBox, 0, 0); //control, column, row

            m_transformedImageCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_transformedImageCheckBox, 0, 1);

            m_shiftedImageCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_shiftedImageCheckBox, 0, 2);

            m_sizeControlCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_sizeControlCheckBox, 0, 3);

            m_typeControlCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_typeControlCheckBox, 0, 4);

            m_ratioControlCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_ratioControlCheckBox, 0, 5);

            m_algorithmComparingLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH + 115, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_algorithmComparingLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(0, Resources.Strings.Current.CoreOptionsForm_AlgorithmComparingLabeledComboBox_SquaredSum));
            m_algorithmComparingLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(1, "SSIM"));
            m_algorithmComparingLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value((int)AlgorithmComparing.LocalColor, Resources.Strings.Current.CoreOptionsForm_AlgorithmComparingLabeledComboBox_LocalColor));
            m_algorithmComparingLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value((int)AlgorithmComparing.Butteraugli, Resources.Strings.Current.CoreOptionsForm_AlgorithmComparingLabeledComboBox_Butteraugli));
            m_algorithmComparingLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value((int)AlgorithmComparing.ButteraugliAligned, Resources.Strings.Current.CoreOptionsForm_AlgorithmComparingLabeledComboBox_ButteraugliAligned));
            checkTableLayoutPanel.Controls.Add(m_algorithmComparingLabeledComboBox, 0, 6);

            m_thresholdDifferenceLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_thresholdAlgorithm = m_newCoreOptions.compareOptions.algorithmComparing;
            m_thresholdButteraugliSize = m_newCoreOptions.compareOptions.butteraugliSize;
            FillThresholds(m_thresholdDifferenceLabeledComboBox.comboBox, m_thresholdAlgorithm);
            m_thresholdHintLabel = InitFactory.Label.Create();
            m_thresholdHintLabel.Padding = new Padding(0, 5, 0, 5);
            m_thresholdHintLabel.ForeColor = ThemeColors.Remark;
            m_thresholdDifferenceLabeledComboBox.ColumnCount = 3;
            m_thresholdDifferenceLabeledComboBox.Controls.Add(m_thresholdHintLabel, 2, 0);
            checkTableLayoutPanel.Controls.Add(m_thresholdDifferenceLabeledComboBox, 0, 7);

            m_rememberThresholdsCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_rememberThresholdsCheckBox, 0, 8);

            m_butteraugliSizeLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            foreach (int size in CoreCompareOptions.BUTTERAUGLI_SIZES)
                m_butteraugliSizeLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(size, string.Format("{0} px", size)));
            checkTableLayoutPanel.Controls.Add(m_butteraugliSizeLabeledComboBox, 0, 9);

            m_minimalImageSizeLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_minimalImageSizeLabeledIntegerEdit.Min = 0;
            m_minimalImageSizeLabeledIntegerEdit.Default = m_defaultCoreOptions.compareOptions.minimalImageSize;
            checkTableLayoutPanel.Controls.Add(m_minimalImageSizeLabeledIntegerEdit, 0, 10);

            m_maximalImageSizeLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_maximalImageSizeLabeledIntegerEdit.Min = 0;
            m_maximalImageSizeLabeledIntegerEdit.Default = m_defaultCoreOptions.compareOptions.maximalImageSize;
            checkTableLayoutPanel.Controls.Add(m_maximalImageSizeLabeledIntegerEdit, 0, 11);

            m_compareInsideOneFolderCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_compareInsideOneFolderCheckBox, 0, 12);
            m_compareInsideOneSearchPathCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_compareInsideOneSearchPathCheckBox, 0, 13);

            m_skipHardlinksCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            checkTableLayoutPanel.Controls.Add(m_skipHardlinksCheckBox, 0, 14);
        }

        private void InitilizeDefectTabPage()
        {
            m_defectTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_defectTabPage);

            TableLayoutPanel defectTableLayoutPanel = InitFactory.Layout.Create(1, 6, 5); //column, row, padding
            defectTableLayoutPanel.AutoScroll = true;
            m_defectTabPage.Controls.Add(defectTableLayoutPanel);

            m_checkOnDefectCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            defectTableLayoutPanel.Controls.Add(m_checkOnDefectCheckBox, 0, 0);

            m_checkOnBlockinessCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            defectTableLayoutPanel.Controls.Add(m_checkOnBlockinessCheckBox, 0, 1);

            m_blockinessThresholdLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            for (int i = 0; i <= THRESHOLD_BLOCKINESS_MAX; i++)
                m_blockinessThresholdLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(i, string.Format("{0}", i)));
            defectTableLayoutPanel.Controls.Add(m_blockinessThresholdLabeledComboBox, 0, 2);

            m_checkOnBlockinessOnlyNotJpegCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            defectTableLayoutPanel.Controls.Add(m_checkOnBlockinessOnlyNotJpegCheckBox, 0, 3);

            m_checkOnBlurringCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            defectTableLayoutPanel.Controls.Add(m_checkOnBlurringCheckBox, 0, 4);

            m_blurringThresholdLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            for (int i = 0; i <= THRESHOLD_BLURRING_MAX; i++)
                m_blurringThresholdLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(i, string.Format("{0}", i)));
            defectTableLayoutPanel.Controls.Add(m_blurringThresholdLabeledComboBox, 0, 5);
        }

        private void InitilizeSearchTabPage()
        {
            m_searchTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_searchTabPage);

            TableLayoutPanel searchTableLayoutPanel = InitFactory.Layout.Create(1, 4, 5);
            searchTableLayoutPanel.AutoScroll = true;
            m_searchTabPage.Controls.Add(searchTableLayoutPanel);

            m_searchFileTypeGroupBox = new GroupBox();
            m_searchFileTypeGroupBox.Size = new System.Drawing.Size(245, 160);
            searchTableLayoutPanel.Controls.Add(m_searchFileTypeGroupBox, 0, 0);

            TableLayoutPanel searchFileTypeTableLayoutPanel = InitFactory.Layout.Create(4, 5, 5);
            searchFileTypeTableLayoutPanel.AutoScroll = true;
            m_searchFileTypeGroupBox.Controls.Add(searchFileTypeTableLayoutPanel);

            m_bmpCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_bmpCheckBox, 0, 0);

            m_gifCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_gifCheckBox, 0, 1);

            m_jpegCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_jpegCheckBox, 0, 2);

            m_pngCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_pngCheckBox, 0, 3);

            m_tiffCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_tiffCheckBox, 0, 4);

            m_emfCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_emfCheckBox, 1, 0);

            m_wmfCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_wmfCheckBox, 1, 1);

            m_exifCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_exifCheckBox, 1, 2);

            m_iconCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_iconCheckBox, 1, 3);

            m_jp2CheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_jp2CheckBox, 1, 4);

            m_psdCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_psdCheckBox, 2, 0);

            m_ddsCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_ddsCheckBox, 2, 1);

            m_tgaCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_tgaCheckBox, 2, 2);

            m_webpCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_webpCheckBox, 2, 3);

            m_heifCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_heifCheckBox, 2, 4);

            m_avifCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_avifCheckBox, 3, 0);

            m_jxlCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchFileTypeTableLayoutPanel.Controls.Add(m_jxlCheckBox, 3, 1);

            m_searchSystemCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchTableLayoutPanel.Controls.Add(m_searchSystemCheckBox, 0, 1);

            m_searchHiddenCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            searchTableLayoutPanel.Controls.Add(m_searchHiddenCheckBox, 0, 2);
        }

        private void InitilizeAdvancedTabPage()
        {
            m_advancedTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_advancedTabPage);

            TableLayoutPanel advancedTableLayoutPanel = InitFactory.Layout.Create(1, 15, 5);
            advancedTableLayoutPanel.AutoScroll = true;
            m_advancedTabPage.Controls.Add(advancedTableLayoutPanel);

            m_deleteToRecycleBinCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            advancedTableLayoutPanel.Controls.Add(m_deleteToRecycleBinCheckBox, 0, 1);

            m_mistakeDataBaseCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            advancedTableLayoutPanel.Controls.Add(m_mistakeDataBaseCheckBox, 0, 2);

            m_ratioResolutionLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_ratioResolutionLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(8, "1/8"));
            m_ratioResolutionLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(16, "1/16"));
            m_ratioResolutionLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(32, "1/32"));
            m_ratioResolutionLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(64, "1/64"));
            advancedTableLayoutPanel.Controls.Add(m_ratioResolutionLabeledComboBox, 0, 3);

            m_compareThreadCountLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_compareThreadCountLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(0, "auto"));
            for (int i = 0; i < Environment.ProcessorCount; i ++)
                m_compareThreadCountLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(i + 1, (i + 1).ToString()));
            advancedTableLayoutPanel.Controls.Add(m_compareThreadCountLabeledComboBox, 0, 4);

            m_collectThreadCountLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_collectThreadCountLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(0, "auto"));
            for (int i = 0; i < Environment.ProcessorCount; i++)
                m_collectThreadCountLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(i + 1, (i + 1).ToString()));
            advancedTableLayoutPanel.Controls.Add(m_collectThreadCountLabeledComboBox, 0, 5);

            m_reducedImageSizeLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_reducedImageSizeLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(16, "16x16"));
            m_reducedImageSizeLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(32, "32x32"));
            m_reducedImageSizeLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(64, "64x64"));
            m_reducedImageSizeLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(128, "128x128"));
            advancedTableLayoutPanel.Controls.Add(m_reducedImageSizeLabeledComboBox, 0, 6);

            m_undoQueueSizeLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_undoQueueSizeLabeledIntegerEdit.Min = 0;
            m_undoQueueSizeLabeledIntegerEdit.Default = m_defaultCoreOptions.advancedOptions.undoQueueSize;
            m_undoQueueSizeLabeledIntegerEdit.Max = 16;
            advancedTableLayoutPanel.Controls.Add(m_undoQueueSizeLabeledIntegerEdit, 0, 7);

            m_resultCountMaxLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_resultCountMaxLabeledIntegerEdit.Min = 1;
            m_resultCountMaxLabeledIntegerEdit.Default = m_defaultCoreOptions.advancedOptions.resultCountMax;
            advancedTableLayoutPanel.Controls.Add(m_resultCountMaxLabeledIntegerEdit, 0, 8);

            m_butteraugliCachePercentLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_butteraugliCachePercentLabeledIntegerEdit.Min = 1;
            m_butteraugliCachePercentLabeledIntegerEdit.Max = 90;
            m_butteraugliCachePercentLabeledIntegerEdit.Default = m_defaultCoreOptions.advancedOptions.butteraugliCachePercent;
            advancedTableLayoutPanel.Controls.Add(m_butteraugliCachePercentLabeledIntegerEdit, 0, 9);

            m_butteraugliCacheSizeLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_butteraugliCacheSizeLabeledIntegerEdit.Min = 0;
            m_butteraugliCacheSizeLabeledIntegerEdit.Max = 99999;
            m_butteraugliCacheSizeLabeledIntegerEdit.Default = m_defaultCoreOptions.advancedOptions.butteraugliCacheSize;
            advancedTableLayoutPanel.Controls.Add(m_butteraugliCacheSizeLabeledIntegerEdit, 0, 10);

            m_ignoreFrameWidthLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            advancedTableLayoutPanel.Controls.Add(m_ignoreFrameWidthLabeledComboBox, 0, 11);

            m_transparentAsShownCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            advancedTableLayoutPanel.Controls.Add(m_transparentAsShownCheckBox, 0, 12);

            m_ignoreTransparentCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            advancedTableLayoutPanel.Controls.Add(m_ignoreTransparentCheckBox, 0, 13);

            m_alignedLevelLabeledComboBox = new LabeledComboBox(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            {
                Strings s = Resources.Strings.Current;
                string[] levels = { s.CoreOptionsForm_AlignedLevelLabeledComboBox_Level1,
                    s.CoreOptionsForm_AlignedLevelLabeledComboBox_Level2, s.CoreOptionsForm_AlignedLevelLabeledComboBox_Level3,
                    s.CoreOptionsForm_AlignedLevelLabeledComboBox_Level4 };
                m_alignedLevelLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(
                    CoreCompareOptions.ALIGNED_LEVEL_AUTO, s.CoreOptionsForm_AlignedLevelLabeledComboBox_Auto));
                for (int level = 1; level <= CoreCompareOptions.ALIGNED_LEVEL_COUNT; level++)
                    m_alignedLevelLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(level, levels[level - 1]));
            }
            advancedTableLayoutPanel.Controls.Add(m_alignedLevelLabeledComboBox, 0, 12);

            m_alignedTimeLimitLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_alignedTimeLimitLabeledIntegerEdit.Min = 0;
            m_alignedTimeLimitLabeledIntegerEdit.Max = CoreCompareOptions.ALIGNED_TIME_LIMIT_MAX;
            m_alignedTimeLimitLabeledIntegerEdit.Default = m_defaultCoreOptions.compareOptions.alignedTimeLimit;
            advancedTableLayoutPanel.Controls.Add(m_alignedTimeLimitLabeledIntegerEdit, 0, 13);

            m_useLibJpegTurboCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            advancedTableLayoutPanel.Controls.Add(m_useLibJpegTurboCheckBox, 0, 14);
        }

        private void InitilizeHighlightTabPage()
        {
            m_highlightTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_highlightTabPage);

            TableLayoutPanel highlightTableLayoutPanel = InitFactory.Layout.Create(1, 10, 5);
            highlightTableLayoutPanel.AutoScroll = true;
            m_highlightTabPage.Controls.Add(highlightTableLayoutPanel);

            m_highlightDifferenceCheckBox = InitFactory.CheckBox.Create(OnHighlightChanged);
            m_highlightDifferenceCheckBox.Checked = m_options.resultsOptions.HighlightDifference;
            highlightTableLayoutPanel.Controls.Add(m_highlightDifferenceCheckBox, 0, 1);

            m_difrentValue = new LabeledNumericUpDown(2, 
                                                new decimal(new int[] { 1, 0, 0, 65536}), 
                                                new decimal(0), 
                                                new decimal(m_options.resultsOptions.DifferenceThreshold), 
                                                OnHighlightChanged);
            /*m_difrentNumericUpDown = new System.Windows.Forms.NumericUpDown();
            m_difrentNumericUpDown.Margin = new Padding(0);
            m_difrentNumericUpDown.DecimalPlaces = 2;
            m_difrentNumericUpDown.Increment = new decimal(new int[] { 1, 0, 0, 65536});
            m_difrentNumericUpDown.Minimum = new decimal(0);
            m_difrentNumericUpDown.Value = new decimal(m_options.resultsOptions.DiffrentThreshold);
            m_difrentNumericUpDown.ValueChanged += new System.EventHandler(OnHighlightChanged);*/
            highlightTableLayoutPanel.Controls.Add(m_difrentValue, 0, 2);

            m_notHighlightIfFragmentsMoreThemCheckBox = InitFactory.CheckBox.Create(OnHighlightChanged);
            m_notHighlightIfFragmentsMoreThemCheckBox.Checked = m_options.resultsOptions.NotHighlightIfFragmentsMoreThan;
            highlightTableLayoutPanel.Controls.Add(m_notHighlightIfFragmentsMoreThemCheckBox, 0, 3);

            m_maxFragmentsForDisableHighlightLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnHighlightChanged);
            m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Min = 0;
            m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Max = 4000;
            m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Value = m_options.resultsOptions. NotHighlightMaxFragments;
            highlightTableLayoutPanel.Controls.Add(m_maxFragmentsForDisableHighlightLabeledIntegerEdit, 0, 4);

            m_highlightAllDifferencesCheckBox = InitFactory.CheckBox.Create(OnHighlightChanged);
            m_highlightAllDifferencesCheckBox.Checked = m_options.resultsOptions.HighlightAllDifferences;
            highlightTableLayoutPanel.Controls.Add(m_highlightAllDifferencesCheckBox, 0, 5);

            m_maxFragmentsForHighlightLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnHighlightChanged);
            m_maxFragmentsForHighlightLabeledIntegerEdit.Min = 0;
            m_maxFragmentsForHighlightLabeledIntegerEdit.Max = 4000;
            m_maxFragmentsForHighlightLabeledIntegerEdit.Value = m_options.resultsOptions.MaxFragmentsForHighlight;
            highlightTableLayoutPanel.Controls.Add(m_maxFragmentsForHighlightLabeledIntegerEdit, 0, 6);

            m_amountOfFragmentsOnXLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnHighlightChanged);
            m_amountOfFragmentsOnXLabeledIntegerEdit.Min = 1;
            m_amountOfFragmentsOnXLabeledIntegerEdit.Max = 100;
            m_amountOfFragmentsOnXLabeledIntegerEdit.Value = m_options.resultsOptions.AmountOfFragmentsOnX;
            highlightTableLayoutPanel.Controls.Add(m_amountOfFragmentsOnXLabeledIntegerEdit, 0, 7);

            m_amountOfFragmentsOnYLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnHighlightChanged);
            m_amountOfFragmentsOnYLabeledIntegerEdit.Min = 1;
            m_amountOfFragmentsOnYLabeledIntegerEdit.Max = 100;
            m_amountOfFragmentsOnYLabeledIntegerEdit.Value = m_options.resultsOptions.AmountOfFragmentsOnY;
            highlightTableLayoutPanel.Controls.Add(m_amountOfFragmentsOnYLabeledIntegerEdit, 0, 8);

            m_normalizedSizeOfImageLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnHighlightChanged);
            m_normalizedSizeOfImageLabeledIntegerEdit.Min = 0;
            m_normalizedSizeOfImageLabeledIntegerEdit.Max = 2048;
            m_normalizedSizeOfImageLabeledIntegerEdit.Value = m_options.resultsOptions.NormalizedSizeOfImage;
            highlightTableLayoutPanel.Controls.Add(m_normalizedSizeOfImageLabeledIntegerEdit, 0, 9);

            m_penThicknessLabeledIntegerEdit = new LabeledIntegerEdit(COMBO_BOX_WIDTH, COMBO_BOX_HEIGHT, OnHighlightChanged);
            m_penThicknessLabeledIntegerEdit.Min = 0;
            m_penThicknessLabeledIntegerEdit.Max = 100;
            m_penThicknessLabeledIntegerEdit.Value = m_options.resultsOptions.PenThickness;
            highlightTableLayoutPanel.Controls.Add(m_penThicknessLabeledIntegerEdit, 0, 10);

            UpdateHighlightItemsEnabling();
        }

        private void InitilizeImageDiffTabPage()
        {
            m_imageDiffTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_imageDiffTabPage);

            TableLayoutPanel imageDiffTableLayoutPanel = InitFactory.Layout.Create(1, 11, 5);
            imageDiffTableLayoutPanel.AutoScroll = true;
            m_imageDiffTabPage.Controls.Add(imageDiffTableLayoutPanel);

            m_imageDiffExecutablePathLabeledStringEdit = new LabeledStringEdit(COMBO_BOX_WIDTH + 300, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_imageDiffExecutablePathLabeledStringEdit.Value = m_options.imageDiffExecutablePath;
            imageDiffTableLayoutPanel.Controls.Add(m_imageDiffExecutablePathLabeledStringEdit, 0, 11);

            m_imageDiffExecutableArgumentsLabeledStringEdit = new LabeledStringEdit(COMBO_BOX_WIDTH + 300, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_imageDiffExecutableArgumentsLabeledStringEdit.Value = m_options.imageDiffExecutableArguments;
            imageDiffTableLayoutPanel.Controls.Add(m_imageDiffExecutableArgumentsLabeledStringEdit, 0, 12);

            m_imageDiff2ExecutablePathLabeledStringEdit = new LabeledStringEdit(COMBO_BOX_WIDTH + 300, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_imageDiff2ExecutablePathLabeledStringEdit.Value = m_options.imageDiff2ExecutablePath;
            imageDiffTableLayoutPanel.Controls.Add(m_imageDiff2ExecutablePathLabeledStringEdit, 0, 13);

            m_imageDiff2ExecutableArgumentsLabeledStringEdit = new LabeledStringEdit(COMBO_BOX_WIDTH + 300, COMBO_BOX_HEIGHT, OnOptionChanged);
            m_imageDiff2ExecutableArgumentsLabeledStringEdit.Value = m_options.imageDiff2ExecutableArguments;
            imageDiffTableLayoutPanel.Controls.Add(m_imageDiff2ExecutableArgumentsLabeledStringEdit, 0, 14);
        }

        private void OnHighlightChanged(object sender, EventArgs e)
        {
            if (m_inited)
            {
                m_options.resultsOptions.HighlightDifference = m_highlightDifferenceCheckBox.Checked;
                m_options.resultsOptions.DifferenceThreshold = m_difrentValue.Value;
                m_options.resultsOptions.NotHighlightIfFragmentsMoreThan = m_notHighlightIfFragmentsMoreThemCheckBox.Checked;
                m_options.resultsOptions.NotHighlightMaxFragments = m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Value;
                m_options.resultsOptions.HighlightAllDifferences = m_highlightAllDifferencesCheckBox.Checked;
                m_options.resultsOptions.MaxFragmentsForHighlight = m_maxFragmentsForHighlightLabeledIntegerEdit.Value;
                m_options.resultsOptions.AmountOfFragmentsOnX = m_amountOfFragmentsOnXLabeledIntegerEdit.Value;
                m_options.resultsOptions.AmountOfFragmentsOnY = m_amountOfFragmentsOnYLabeledIntegerEdit.Value;
                m_options.resultsOptions.NormalizedSizeOfImage = m_normalizedSizeOfImageLabeledIntegerEdit.Value;
                m_options.resultsOptions.PenThickness = m_penThicknessLabeledIntegerEdit.Value;
                UpdateHighlightItemsEnabling();
                UpdateOkButton();
                m_options.resultsOptions.RaiseEventOnHighlightDifferenceChange();
            }
        }

        /// <summary>
        /// Проверка возмодных состояний настроек.
        /// </summary>
        private void UpdateHighlightItemsEnabling()
        {
            if (m_highlightDifferenceCheckBox.Checked)
            {
                m_difrentValue.Enabled = true;
                m_highlightAllDifferencesCheckBox.Enabled = true;
                m_notHighlightIfFragmentsMoreThemCheckBox.Enabled = true;
                m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Enabled = m_notHighlightIfFragmentsMoreThemCheckBox.Checked;
                m_maxFragmentsForHighlightLabeledIntegerEdit.Enabled = !m_highlightAllDifferencesCheckBox.Checked;
                m_amountOfFragmentsOnXLabeledIntegerEdit.Enabled = true;
                m_amountOfFragmentsOnYLabeledIntegerEdit.Enabled = true;
                m_normalizedSizeOfImageLabeledIntegerEdit.Enabled = true;
                m_penThicknessLabeledIntegerEdit.Enabled = true;
            }
            else 
            {
                m_difrentValue.Enabled = false;
                m_highlightAllDifferencesCheckBox.Enabled = false;
                m_notHighlightIfFragmentsMoreThemCheckBox.Enabled = false;
                m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Enabled = false;
                m_maxFragmentsForHighlightLabeledIntegerEdit.Enabled = false;
                m_amountOfFragmentsOnXLabeledIntegerEdit.Enabled = false;
                m_amountOfFragmentsOnYLabeledIntegerEdit.Enabled = false;
                m_normalizedSizeOfImageLabeledIntegerEdit.Enabled = false;
                m_penThicknessLabeledIntegerEdit.Enabled = false;
            }
        }

        /// <summary>
        /// Чтение опций из CoreOptions.
        /// </summary>
        private void GetOptions()
        {
            m_checkOnEqualityCheckBox.Checked = m_newCoreOptions.compareOptions.checkOnEquality;
            m_transformedImageCheckBox.Checked = m_newCoreOptions.compareOptions.transformedImage;
            m_shiftedImageCheckBox.Checked = m_newCoreOptions.compareOptions.shiftedImage;
            m_sizeControlCheckBox.Checked = m_newCoreOptions.compareOptions.sizeControl;
            m_typeControlCheckBox.Checked = m_newCoreOptions.compareOptions.typeControl;
            m_ratioControlCheckBox.Checked = m_newCoreOptions.compareOptions.ratioControl;
            m_algorithmComparingLabeledComboBox.SelectedValue = (int)m_newCoreOptions.compareOptions.algorithmComparing;
            SelectThreshold(m_thresholdDifferenceLabeledComboBox.comboBox, m_newCoreOptions.compareOptions.thresholdDifference);
            m_butteraugliSizeLabeledComboBox.SelectedValue = m_newCoreOptions.compareOptions.butteraugliSize;
            m_minimalImageSizeLabeledIntegerEdit.Value = m_newCoreOptions.compareOptions.minimalImageSize;
            m_maximalImageSizeLabeledIntegerEdit.Value = m_newCoreOptions.compareOptions.maximalImageSize;
            m_compareInsideOneFolderCheckBox.Checked = m_newCoreOptions.compareOptions.compareInsideOneFolder;
            m_compareInsideOneSearchPathCheckBox.Checked = m_newCoreOptions.compareOptions.compareInsideOneSearchPath;
            m_skipHardlinksCheckBox.Checked = m_newCoreOptions.compareOptions.skipHardlinks;
            m_rememberThresholdsCheckBox.Checked = m_options.rememberThresholds;
            m_transparentAsShownCheckBox.Checked = m_newCoreOptions.compareOptions.transparentAsShown;
            m_ignoreTransparentCheckBox.Checked = m_newCoreOptions.compareOptions.ignoreTransparent;
            m_alignedLevelLabeledComboBox.SelectedValue = m_newCoreOptions.compareOptions.alignedLevel;
            m_alignedTimeLimitLabeledIntegerEdit.Value = m_newCoreOptions.compareOptions.alignedTimeLimit;

            m_checkOnDefectCheckBox.Checked = m_newCoreOptions.defectOptions.checkOnDefect;
            m_checkOnBlockinessCheckBox.Checked = m_newCoreOptions.defectOptions.checkOnBlockiness;
            m_blockinessThresholdLabeledComboBox.SelectedValue = m_newCoreOptions.defectOptions.blockinessThreshold;
			m_checkOnBlockinessOnlyNotJpegCheckBox.Checked = m_newCoreOptions.defectOptions.checkOnBlockinessOnlyNotJpeg;
            m_checkOnBlurringCheckBox.Checked = m_newCoreOptions.defectOptions.checkOnBlurring;
            m_blurringThresholdLabeledComboBox.SelectedValue = m_newCoreOptions.defectOptions.blurringThreshold;

            m_bmpCheckBox.Checked = m_newCoreOptions.searchOptions.BMP;
            m_gifCheckBox.Checked = m_newCoreOptions.searchOptions.GIF;
            m_jpegCheckBox.Checked = m_newCoreOptions.searchOptions.JPEG;
            m_pngCheckBox.Checked = m_newCoreOptions.searchOptions.PNG;
            m_tiffCheckBox.Checked = m_newCoreOptions.searchOptions.TIFF;
            m_emfCheckBox.Checked = m_newCoreOptions.searchOptions.EMF;
            m_wmfCheckBox.Checked = m_newCoreOptions.searchOptions.WMF;
            m_exifCheckBox.Checked = m_newCoreOptions.searchOptions.EXIF;
            m_iconCheckBox.Checked = m_newCoreOptions.searchOptions.ICON;
            m_jp2CheckBox.Checked = m_newCoreOptions.searchOptions.JP2;
            m_psdCheckBox.Checked = m_newCoreOptions.searchOptions.PSD;
            m_ddsCheckBox.Checked = m_newCoreOptions.searchOptions.DDS;
            m_tgaCheckBox.Checked = m_newCoreOptions.searchOptions.TGA;
            m_webpCheckBox.Checked = m_newCoreOptions.searchOptions.WEBP;
            m_heifCheckBox.Checked = m_newCoreOptions.searchOptions.HEIF;
            m_avifCheckBox.Checked = m_newCoreOptions.searchOptions.AVIF;
            m_jxlCheckBox.Checked = m_newCoreOptions.searchOptions.JXL;
            m_searchSystemCheckBox.Checked = m_newCoreOptions.searchOptions.system;
            m_searchHiddenCheckBox.Checked = m_newCoreOptions.searchOptions.hidden;

            m_deleteToRecycleBinCheckBox.Checked = m_newCoreOptions.advancedOptions.deleteToRecycleBin;
            m_mistakeDataBaseCheckBox.Checked = m_newCoreOptions.advancedOptions.mistakeDataBase;
            m_ratioResolutionLabeledComboBox.SelectedValue = m_newCoreOptions.advancedOptions.ratioResolution;
            m_compareThreadCountLabeledComboBox.SelectedValue = m_newCoreOptions.advancedOptions.compareThreadCount;
            m_collectThreadCountLabeledComboBox.SelectedValue = m_newCoreOptions.advancedOptions.collectThreadCount;
            m_reducedImageSizeLabeledComboBox.SelectedValue = m_newCoreOptions.advancedOptions.reducedImageSize;
            m_undoQueueSizeLabeledIntegerEdit.Value = m_newCoreOptions.advancedOptions.undoQueueSize;
            m_resultCountMaxLabeledIntegerEdit.Value = m_newCoreOptions.advancedOptions.resultCountMax;
            m_butteraugliCacheSizeLabeledIntegerEdit.Value = m_newCoreOptions.advancedOptions.butteraugliCacheSize;
            m_butteraugliCachePercentLabeledIntegerEdit.Value = m_newCoreOptions.advancedOptions.butteraugliCachePercent;
            m_ignoreFrameWidthLabeledComboBox.SelectedValue = m_newCoreOptions.advancedOptions.ignoreFrameWidth;
            m_useLibJpegTurboCheckBox.Checked = m_newCoreOptions.advancedOptions.useLibJpegTurbo;

            m_imageDiffExecutablePathLabeledStringEdit.Value = m_options.imageDiffExecutablePath;
            m_imageDiffExecutableArgumentsLabeledStringEdit.Value = m_options.imageDiffExecutableArguments;
            m_imageDiff2ExecutablePathLabeledStringEdit.Value = m_options.imageDiff2ExecutablePath;
            m_imageDiff2ExecutableArgumentsLabeledStringEdit.Value = m_options.imageDiff2ExecutableArguments;
        }

        /// <summary>
        /// Установка опций в CoreOptions.
        /// </summary>
        private void SetOptions()
        {
            m_newCoreOptions.compareOptions.checkOnEquality = m_checkOnEqualityCheckBox.Checked;
            m_newCoreOptions.compareOptions.transformedImage = m_transformedImageCheckBox.Checked;
            m_newCoreOptions.compareOptions.shiftedImage = m_shiftedImageCheckBox.Checked;
            m_newCoreOptions.compareOptions.sizeControl = m_sizeControlCheckBox.Checked;
            m_newCoreOptions.compareOptions.typeControl = m_typeControlCheckBox.Checked;
            m_newCoreOptions.compareOptions.ratioControl = m_ratioControlCheckBox.Checked;
            m_newCoreOptions.compareOptions.algorithmComparing = (AlgorithmComparing)m_algorithmComparingLabeledComboBox.SelectedValue;
            m_newCoreOptions.compareOptions.thresholdDifference = SelectedThreshold(m_thresholdDifferenceLabeledComboBox.comboBox);
            m_newCoreOptions.compareOptions.butteraugliSize = m_butteraugliSizeLabeledComboBox.SelectedValue;
            m_newCoreOptions.compareOptions.minimalImageSize = m_minimalImageSizeLabeledIntegerEdit.Value;
            m_newCoreOptions.compareOptions.maximalImageSize = m_maximalImageSizeLabeledIntegerEdit.Value;
            m_newCoreOptions.compareOptions.compareInsideOneFolder = m_compareInsideOneFolderCheckBox.Checked;
            m_newCoreOptions.compareOptions.compareInsideOneSearchPath = m_compareInsideOneSearchPathCheckBox.Checked;
            m_newCoreOptions.compareOptions.skipHardlinks = m_skipHardlinksCheckBox.Checked;
            m_newCoreOptions.compareOptions.transparentAsShown = m_transparentAsShownCheckBox.Checked;
            m_newCoreOptions.compareOptions.ignoreTransparent = m_ignoreTransparentCheckBox.Checked;
            m_newCoreOptions.compareOptions.alignedLevel = m_alignedLevelLabeledComboBox.SelectedValue;
            m_newCoreOptions.compareOptions.alignedTimeLimit = m_alignedTimeLimitLabeledIntegerEdit.Value;

            m_newCoreOptions.defectOptions.checkOnDefect = m_checkOnDefectCheckBox.Checked;
            m_newCoreOptions.defectOptions.checkOnBlockiness = m_checkOnBlockinessCheckBox.Checked;
            m_newCoreOptions.defectOptions.blockinessThreshold = m_blockinessThresholdLabeledComboBox.SelectedValue;
			m_newCoreOptions.defectOptions.checkOnBlockinessOnlyNotJpeg = m_checkOnBlockinessOnlyNotJpegCheckBox.Checked;
            m_newCoreOptions.defectOptions.checkOnBlurring = m_checkOnBlurringCheckBox.Checked;
            m_newCoreOptions.defectOptions.blurringThreshold = m_blurringThresholdLabeledComboBox.SelectedValue;

            m_newCoreOptions.searchOptions.BMP = m_bmpCheckBox.Checked;
            m_newCoreOptions.searchOptions.GIF = m_gifCheckBox.Checked;
            m_newCoreOptions.searchOptions.JPEG = m_jpegCheckBox.Checked;
            m_newCoreOptions.searchOptions.PNG = m_pngCheckBox.Checked;
            m_newCoreOptions.searchOptions.TIFF = m_tiffCheckBox.Checked;
            m_newCoreOptions.searchOptions.EMF = m_emfCheckBox.Checked;
            m_newCoreOptions.searchOptions.WMF = m_wmfCheckBox.Checked;
            m_newCoreOptions.searchOptions.EXIF = m_exifCheckBox.Checked;
            m_newCoreOptions.searchOptions.ICON = m_iconCheckBox.Checked;
            m_newCoreOptions.searchOptions.JP2 = m_jp2CheckBox.Checked;
            m_newCoreOptions.searchOptions.PSD = m_psdCheckBox.Checked;
            m_newCoreOptions.searchOptions.DDS = m_ddsCheckBox.Checked;
            m_newCoreOptions.searchOptions.TGA = m_tgaCheckBox.Checked;
            m_newCoreOptions.searchOptions.WEBP = m_webpCheckBox.Checked;
            m_newCoreOptions.searchOptions.HEIF = m_heifCheckBox.Checked;
            m_newCoreOptions.searchOptions.AVIF = m_avifCheckBox.Checked;
            m_newCoreOptions.searchOptions.JXL = m_jxlCheckBox.Checked;
            m_newCoreOptions.searchOptions.system = m_searchSystemCheckBox.Checked;
            m_newCoreOptions.searchOptions.hidden = m_searchHiddenCheckBox.Checked;

            m_newCoreOptions.advancedOptions.deleteToRecycleBin = m_deleteToRecycleBinCheckBox.Checked;
            m_newCoreOptions.advancedOptions.mistakeDataBase = m_mistakeDataBaseCheckBox.Checked;
            m_newCoreOptions.advancedOptions.ratioResolution = m_ratioResolutionLabeledComboBox.SelectedValue;
            m_newCoreOptions.advancedOptions.compareThreadCount = m_compareThreadCountLabeledComboBox.SelectedValue;
            m_newCoreOptions.advancedOptions.collectThreadCount = m_collectThreadCountLabeledComboBox.SelectedValue;
            m_newCoreOptions.advancedOptions.reducedImageSize = m_reducedImageSizeLabeledComboBox.SelectedValue;
            m_newCoreOptions.advancedOptions.undoQueueSize = m_undoQueueSizeLabeledIntegerEdit.Value;
            m_newCoreOptions.advancedOptions.resultCountMax = m_resultCountMaxLabeledIntegerEdit.Value;
            m_newCoreOptions.advancedOptions.butteraugliCacheSize = m_butteraugliCacheSizeLabeledIntegerEdit.Value;
            m_newCoreOptions.advancedOptions.butteraugliCachePercent = m_butteraugliCachePercentLabeledIntegerEdit.Value;
            m_newCoreOptions.advancedOptions.ignoreFrameWidth = m_ignoreFrameWidthLabeledComboBox.SelectedValue;
            m_newCoreOptions.advancedOptions.useLibJpegTurbo = m_useLibJpegTurboCheckBox.Checked;
        }

        // The settings of the program rather than of the core that the dialog
        // shows: written only on OK, so that Cancel keeps the old ones.
        private void SetProgramOptions()
        {
            m_options.imageDiffExecutablePath = m_imageDiffExecutablePathLabeledStringEdit.Value;
            m_options.imageDiffExecutableArguments = m_imageDiffExecutableArgumentsLabeledStringEdit.Value;
            m_options.imageDiff2ExecutablePath = m_imageDiff2ExecutablePathLabeledStringEdit.Value;
            m_options.imageDiff2ExecutableArguments = m_imageDiff2ExecutableArgumentsLabeledStringEdit.Value;
            m_options.rememberThresholds = m_rememberThresholdsCheckBox.Checked;
        }

        private bool ProgramOptionsChanged()
        {
            return m_options.imageDiffExecutablePath != m_imageDiffExecutablePathLabeledStringEdit.Value ||
                m_options.imageDiffExecutableArguments != m_imageDiffExecutableArgumentsLabeledStringEdit.Value ||
                m_options.imageDiff2ExecutablePath != m_imageDiff2ExecutablePathLabeledStringEdit.Value ||
                m_options.imageDiff2ExecutableArguments != m_imageDiff2ExecutableArgumentsLabeledStringEdit.Value ||
                m_options.rememberThresholds != m_rememberThresholdsCheckBox.Checked;
        }

        // The highlight settings apply while the dialog is open, so they are
        // compared with those it opened with.
        private bool HighlightChanged()
        {
            ResultsOptions a = m_oldResultsOptions, b = m_options.resultsOptions;
            return a.HighlightDifference != b.HighlightDifference ||
                a.DifferenceThreshold != b.DifferenceThreshold ||
                a.NotHighlightIfFragmentsMoreThan != b.NotHighlightIfFragmentsMoreThan ||
                a.NotHighlightMaxFragments != b.NotHighlightMaxFragments ||
                a.HighlightAllDifferences != b.HighlightAllDifferences ||
                a.MaxFragmentsForHighlight != b.MaxFragmentsForHighlight ||
                a.AmountOfFragmentsOnX != b.AmountOfFragmentsOnX ||
                a.AmountOfFragmentsOnY != b.AmountOfFragmentsOnY ||
                a.NormalizedSizeOfImage != b.NormalizedSizeOfImage ||
                a.PenThickness != b.PenThickness;
        }

        private void UpdateOkButton()
        {
            m_okButton.Enabled = !m_oldCoreOptions.Equals(m_newCoreOptions) || ProgramOptionsChanged() || HighlightChanged();
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            Text = s.CoreOptionsForm_Text;
            m_okButton.Text = s.OkButton_Text;
            m_cancelButton.Text = s.CancelButton_Text;
            m_setDefaultButton.Text = s.SetDefaultButton_Text;

            m_compareTabPage.Text = s.CoreOptionsForm_CompareTabPage_Text;
            m_checkOnEqualityCheckBox.Text = s.CoreOptionsForm_CheckOnEqualityCheckBox_Text;
            m_transformedImageCheckBox.Text = s.CoreOptionsForm_TransformedImageCheckBox_Text;
            m_shiftedImageCheckBox.Text = s.CoreOptionsForm_ShiftedImageCheckBox_Text;
            m_sizeControlCheckBox.Text = s.CoreOptionsForm_SizeControlCheckBox_Text;
            m_typeControlCheckBox.Text = s.CoreOptionsForm_TypeControlCheckBox_Text;
            m_ratioControlCheckBox.Text = s.CoreOptionsForm_RatioControlCheckBox_Text;
            m_algorithmComparingLabeledComboBox.Text = s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_Text;
            FitAlgorithmList();
            m_thresholdDifferenceLabeledComboBox.Text = s.CoreOptionsForm_ThresholdDifferenceLabeledComboBox_Text;
            m_butteraugliSizeLabeledComboBox.Text = s.CoreOptionsForm_ButteraugliSizeLabeledComboBox_Text;
            m_minimalImageSizeLabeledIntegerEdit.Text = s.CoreOptionsForm_MinimalImageSizeLabeledIntegerEdit_Text;
            m_maximalImageSizeLabeledIntegerEdit.Text = s.CoreOptionsForm_MaximalImageSizeLabeledIntegerEdit_Text;
            m_compareInsideOneFolderCheckBox.Text = s.CoreOptionsForm_CompareInsideOneFolderCheckBox_Text;
            m_compareInsideOneSearchPathCheckBox.Text = s.CoreOptionsForm_CompareInsideOneSearchPathCheckBox_Text;
            m_skipHardlinksCheckBox.Text = s.CoreOptionsForm_SkipHardlinksCheckBox_Text;
            m_rememberThresholdsCheckBox.Text = s.CoreOptionsForm_RememberThresholdsCheckBox_Text;
            m_transparentAsShownCheckBox.Text = s.CoreOptionsForm_TransparentAsShownCheckBox_Text;
            m_ignoreTransparentCheckBox.Text = s.CoreOptionsForm_IgnoreTransparentCheckBox_Text;
            m_alignedLevelLabeledComboBox.Text = s.CoreOptionsForm_AlignedLevelLabeledComboBox_Text;
            FitList(m_alignedLevelLabeledComboBox, true);
            m_alignedTimeLimitLabeledIntegerEdit.Text = s.CoreOptionsForm_AlignedTimeLimitLabeledIntegerEdit_Text;
            m_alignedTimeLimitLabeledIntegerEdit.WrapLabel(FORM_WIDTH - 45 - m_alignedTimeLimitLabeledIntegerEdit.BoxWidth);

            m_defectTabPage.Text = s.CoreOptionsForm_DefectTabPage_Text;
            m_checkOnDefectCheckBox.Text = s.CoreOptionsForm_CheckOnDefectCheckBox_Text;
            m_checkOnBlockinessCheckBox.Text = s.CoreOptionsForm_CheckOnBlockinessCheckBox_Text;
            m_blockinessThresholdLabeledComboBox.Text = s.CoreOptionsForm_BlockinessThresholdLabeledComboBox_Text;
            m_checkOnBlockinessOnlyNotJpegCheckBox.Text = s.CoreOptionsForm_CheckOnBlockinessOnlyNotJpegCheckBox_Text;
            m_checkOnBlurringCheckBox.Text = s.CoreOptionsForm_CheckOnBlurringCheckBox_Text;
            m_blurringThresholdLabeledComboBox.Text = s.CoreOptionsForm_BlurringThresholdLabeledComboBox_Text;

            m_searchTabPage.Text = s.CoreOptionsForm_SearchTabPage_Text;
            m_searchFileTypeGroupBox.Text = s.CoreOptionsForm_SearchFileTypeGroupBox_Text;
            m_bmpCheckBox.Text = s.CoreOptionsForm_BmpCheckBox_Text;
            m_gifCheckBox.Text = s.CoreOptionsForm_GifCheckBox_Text;
            m_jpegCheckBox.Text = s.CoreOptionsForm_JpegCheckBox_Text;
            m_pngCheckBox.Text = s.CoreOptionsForm_PngCheckBox_Text;
            m_tiffCheckBox.Text = s.CoreOptionsForm_TiffCheckBox_Text;
            m_emfCheckBox.Text = s.CoreOptionsForm_EmfCheckBox_Text;
            m_wmfCheckBox.Text = s.CoreOptionsForm_WmfCheckBox_Text;
            m_exifCheckBox.Text = s.CoreOptionsForm_ExifCheckBox_Text;
            m_iconCheckBox.Text = s.CoreOptionsForm_IconCheckBox_Text;
            m_jp2CheckBox.Text = s.CoreOptionsForm_Jp2CheckBox_Text;
            m_psdCheckBox.Text = s.CoreOptionsForm_PsdCheckBox_Text;
            m_ddsCheckBox.Text = s.CoreOptionsForm_DdsCheckBox_Text;
            m_tgaCheckBox.Text = s.CoreOptionsForm_TgaCheckBox_Text;
            m_webpCheckBox.Text = s.CoreOptionsForm_WebpCheckBox_Text;
            m_heifCheckBox.Text = s.CoreOptionsForm_HeifCheckBox_Text;
            m_avifCheckBox.Text = s.CoreOptionsForm_AvifCheckBox_Text;
            m_jxlCheckBox.Text = s.CoreOptionsForm_JxlCheckBox_Text;
            m_searchSystemCheckBox.Text = s.CoreOptionsForm_SearchSystemCheckBox_Text;
            m_searchHiddenCheckBox.Text = s.CoreOptionsForm_SearchHiddenCheckBox_Text;

            m_advancedTabPage.Text = s.CoreOptionsForm_AdvancedTabPage_Text;
            m_deleteToRecycleBinCheckBox.Text = s.CoreOptionsForm_DeleteToRecycleBinCheckBox_Text;
            m_mistakeDataBaseCheckBox.Text = s.CoreOptionsForm_MistakeDataBaseCheckBox_Text;
            m_ratioResolutionLabeledComboBox.Text = s.CoreOptionsForm_RatioResolutionLabeledComboBox_Text;
            m_compareThreadCountLabeledComboBox.Text = s.CoreOptionsForm_CompareThreadCountLabeledComboBox_Text;
            m_compareThreadCountLabeledComboBox.SetDescription(0, s.CoreOptionsForm_CompareThreadCountLabeledComboBox_Description_0);
            m_collectThreadCountLabeledComboBox.Text = s.CoreOptionsForm_CollectThreadCountLabeledComboBox_Text;
            m_collectThreadCountLabeledComboBox.SetDescription(0, s.CoreOptionsForm_CollectThreadCountLabeledComboBox_Description_0);
            m_reducedImageSizeLabeledComboBox.Text = s.CoreOptionsForm_ReducedImageSizeLabeledComboBox_Text;
            m_undoQueueSizeLabeledIntegerEdit.Text = s.CoreOptionsForm_UndoQueueSizeLabeledIntegerEdit_Text;
            m_resultCountMaxLabeledIntegerEdit.Text = s.CoreOptionsForm_ResultCountMaxLabeledIntegerEdit_Text;
            m_ignoreFrameWidthLabeledComboBox.Text = s.CoreOptionsForm_IgnoreFrameWidthLabeledComboBox_Text;
            m_useLibJpegTurboCheckBox.Text = s.CoreOptionsForm_UseLibJpegTurboCheckBox_Text;
            m_butteraugliCacheSizeLabeledIntegerEdit.Text = s.CoreOptionsForm_ButteraugliCacheSizeLabeledIntegerEdit_Text;
            m_butteraugliCachePercentLabeledIntegerEdit.Text = s.CoreOptionsForm_ButteraugliCachePercentLabeledIntegerEdit_Text;

            m_highlightTabPage.Text = s.CoreOptionsForm_HighlightTabPage_Text;
            m_highlightDifferenceCheckBox.Text = s.CoreOptionsForm_HighlightDifferenceCheckBox_Text;
            m_difrentValue.Text = s.CoreOptionsForm_DifrentValue_Text;
            m_notHighlightIfFragmentsMoreThemCheckBox.Text = s.CoreOptionsForm_NotHighlightIfFragmentsMoreThemCheckBox_Text;
            m_maxFragmentsForDisableHighlightLabeledIntegerEdit.Text = s.CoreOptionsForm_MaxFragmentsForDisableHighlightLabeledIntegerEdit_Text;
            m_highlightAllDifferencesCheckBox.Text = s.CoreOptionsForm_HighlightAllDifferencesCheckBox_Text;
            m_maxFragmentsForHighlightLabeledIntegerEdit.Text = s.CoreOptionsForm_MaxFragmentsForHighlightLabeledIntegerEdit_Text;
            m_amountOfFragmentsOnXLabeledIntegerEdit.Text = s.CoreOptionsForm_AmountOfFragmentsOnXLabeledIntegerEdit_Text;
            m_amountOfFragmentsOnYLabeledIntegerEdit.Text = s.CoreOptionsForm_AmountOfFragmentsOnYLabeledIntegerEdit_Text;
            m_normalizedSizeOfImageLabeledIntegerEdit.Text = s.CoreOptionsForm_NormalizedSizeOfImageLabeledIntegerEdit_Text;
            m_penThicknessLabeledIntegerEdit.Text = s.CoreOptionsForm_PenThicknessLabeledIntegerEdit_Text;

            m_imageDiffTabPage.Text = s.CoreOptionsForm_ImageDiffTabPage_Text;
            m_imageDiffExecutablePathLabeledStringEdit.Text = s.CoreOptionsForm_ImageDiffExecutablePathLabeledStringEdit_Text;
            m_imageDiffExecutableArgumentsLabeledStringEdit.Text = s.CoreOptionsForm_ImageDiffExecutableArgumentsLabeledStringEdit_Text;
            m_imageDiff2ExecutablePathLabeledStringEdit.Text = s.CoreOptionsForm_ImageDiff2ExecutablePathLabeledStringEdit_Text;
            m_imageDiff2ExecutableArgumentsLabeledStringEdit.Text = s.CoreOptionsForm_ImageDiff2ExecutableArgumentsLabeledStringEdit_Text;
        }

        /// <summary>
        /// Проверка возмодных состояний настроек.
        /// </summary>
        private void UpdateItemsEnabling()
        {
            // Если не проставлены галочки поиска дубликатов и дефектов, то проставляем сами
            if (!(m_newCoreOptions.defectOptions.checkOnDefect || m_newCoreOptions.compareOptions.checkOnEquality ||
                m_newCoreOptions.defectOptions.checkOnBlockiness || m_newCoreOptions.defectOptions.checkOnBlurring))
            {
                m_inited = false;
                m_newCoreOptions.compareOptions.checkOnEquality = true;
                GetOptions();
                m_inited = true;
            }

            if (!(m_newCoreOptions.searchOptions.BMP ||
              m_newCoreOptions.searchOptions.GIF ||
              m_newCoreOptions.searchOptions.JPEG ||
              m_newCoreOptions.searchOptions.PNG ||
              m_newCoreOptions.searchOptions.TIFF ||
              m_newCoreOptions.searchOptions.EMF ||
              m_newCoreOptions.searchOptions.WMF ||
              m_newCoreOptions.searchOptions.EXIF ||
              m_newCoreOptions.searchOptions.ICON ||
              m_newCoreOptions.searchOptions.JP2 ||
              m_newCoreOptions.searchOptions.PSD ||
              m_newCoreOptions.searchOptions.DDS ||
              m_newCoreOptions.searchOptions.TGA ||
              m_newCoreOptions.searchOptions.WEBP ||
              m_newCoreOptions.searchOptions.HEIF ||
              m_newCoreOptions.searchOptions.AVIF ||
              m_newCoreOptions.searchOptions.JXL))
            {
                m_inited = false;
                m_newCoreOptions.searchOptions.JPEG = true;
                GetOptions();
                m_inited = true;
            }

            UpdateOkButton();
            m_setDefaultButton.Enabled = !m_defaultCoreOptions.Equals(m_newCoreOptions);

            m_transformedImageCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            // Only these two have it: the other algorithms' differences aren't
            // the mean square the shift is measured in.
            m_shiftedImageCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality &&
              (m_newCoreOptions.compareOptions.algorithmComparing == AlgorithmComparing.SquaredSum ||
               m_newCoreOptions.compareOptions.algorithmComparing == AlgorithmComparing.SSIM);
            m_sizeControlCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_typeControlCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_ratioControlCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality &&
              !m_newCoreOptions.compareOptions.sizeControl;
            m_thresholdDifferenceLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_butteraugliSizeLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality &&
              IsButteraugli(m_newCoreOptions.compareOptions.algorithmComparing);
            m_compareInsideOneFolderCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_compareInsideOneSearchPathCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_skipHardlinksCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_transparentAsShownCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            // It works on the thumbnails over white and black that only the
            // first option makes.
            m_ignoreTransparentCheckBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality &&
              m_newCoreOptions.compareOptions.transparentAsShown;
            // Their labels say they are the aligned search's: they can be
            // set before choosing it.
            m_alignedLevelLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_alignedTimeLimitLabeledIntegerEdit.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;

            m_ratioResolutionLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality &&
              !m_newCoreOptions.compareOptions.sizeControl && m_newCoreOptions.compareOptions.ratioControl;
            m_compareThreadCountLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_reducedImageSizeLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;
            m_ignoreFrameWidthLabeledComboBox.Enabled = m_newCoreOptions.compareOptions.checkOnEquality;

            m_blockinessThresholdLabeledComboBox.Enabled = m_newCoreOptions.defectOptions.checkOnBlockiness;
			m_checkOnBlockinessOnlyNotJpegCheckBox.Enabled = m_newCoreOptions.defectOptions.checkOnBlockiness;

            m_blurringThresholdLabeledComboBox.Enabled = m_newCoreOptions.defectOptions.checkOnBlurring;

            int step = Math.Max(1, 64 / m_newCoreOptions.advancedOptions.reducedImageSize) * IGNORE_FRAME_WIDTH_STEP;
            if (m_ignoreFrameWidthLabeledComboBox.comboBox.Items.Count != IGNORE_FRAME_WIDTH_MAX/step + 1)
            {
                m_ignoreFrameWidthLabeledComboBox.comboBox.Items.Clear();
                for (int i = 0; i <= IGNORE_FRAME_WIDTH_MAX; i += step)
                    m_ignoreFrameWidthLabeledComboBox.comboBox.Items.Add(new LabeledComboBox.Value(i, string.Format("{0} %", i)));
                m_ignoreFrameWidthLabeledComboBox.SelectedValue = (m_newCoreOptions.advancedOptions.ignoreFrameWidth + step - 1) / step * step;
            }

            // Another algorithm has its own range: the same percentage means
            // different things to each. So does another working size to
            // Butteraugli, on the same list. Each keeps the threshold last
            // used with it.
            AlgorithmComparing algorithm = (AlgorithmComparing)m_algorithmComparingLabeledComboBox.SelectedValue;
            int butteraugliSize = m_butteraugliSizeLabeledComboBox.SelectedValue;
            if (algorithm != m_thresholdAlgorithm ||
                (IsButteraugli(algorithm) && butteraugliSize != m_thresholdButteraugliSize))
            {
                double threshold = SwitchThreshold(m_options, m_rememberThresholdsCheckBox.Checked,
                    ThresholdScale(m_thresholdAlgorithm, m_thresholdButteraugliSize),
                    m_newCoreOptions.compareOptions.thresholdDifference, algorithm, butteraugliSize);
                ShowThresholds(algorithm, butteraugliSize, threshold);
            }

            m_thresholdHintLabel.Visible = IsButteraugli(algorithm);
            m_thresholdHintLabel.Text = string.Format(Resources.Strings.Current.CoreOptionsForm_ThresholdHintLabel_Text,
                ThresholdDefault(AlgorithmComparing.Butteraugli, butteraugliSize), THRESHOLD_DIFFERENCE_WIDE_BUTTERAUGLI[butteraugliSize]);
        }

        // The threshold list for an algorithm and working size, showing the threshold.
        private void ShowThresholds(AlgorithmComparing algorithm, int butteraugliSize, double threshold)
        {
            if (algorithm != m_thresholdAlgorithm)
                FillThresholds(m_thresholdDifferenceLabeledComboBox.comboBox, algorithm);
            m_thresholdAlgorithm = algorithm;
            m_thresholdButteraugliSize = butteraugliSize;
            SelectThreshold(m_thresholdDifferenceLabeledComboBox.comboBox, threshold);
        }

        // The narrowest that shows the longest name whole beside the arrow,
        // in both of the program's list styles: a pixel less cuts its end.
        public static int AlgorithmListWidth(ComboBox list)
        {
            int widest = 0;
            foreach (object item in list.Items)
                widest = Math.Max(widest, TextRenderer.MeasureText(item.ToString(), list.Font).Width);
            return widest + SystemInformation.VerticalScrollBarWidth - 1;
        }

        // As wide as the longest name, as far as the tab has room beside the
        // label; the part that drops down always is.
        private void FitAlgorithmList()
        {
            FitList(m_algorithmComparingLabeledComboBox);
        }

        // With labelWraps, the list is as wide as its longest item, with
        // LIST_TEXT_SLACK more so that the item's last letter isn't cut at
        // the arrow, and the label wraps in the room left beside it.
        public const int LIST_TEXT_SLACK = 3;

        private static void FitList(LabeledComboBox labeled, bool labelWraps = false)
        {
            ComboBox list = labeled.comboBox;
            int widest = AlgorithmListWidth(list);
            list.DropDownWidth = widest;
            if (labelWraps)
            {
                list.Width = Math.Max(COMBO_BOX_WIDTH + 115, widest + LIST_TEXT_SLACK);
                labeled.WrapLabel(FORM_WIDTH - 45 - list.Width);
                return;
            }
            int room = FORM_WIDTH - 45 - TextRenderer.MeasureText(labeled.Text, list.Font).Width;
            list.Width = Math.Max(COMBO_BOX_WIDTH + 115, Math.Min(widest, room));
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            if (m_inited)
            {
                SetOptions();
                UpdateItemsEnabling();
            }
        }

        private void OnOkButtonClick(object sender, EventArgs e)
        {
            SetOptions();
            SetProgramOptions();
            m_newCoreOptions.CopyTo(ref m_oldCoreOptions);
            m_oldCoreOptions.Validate(m_core, m_options.onePath);
            m_options.Change();
            m_accepted = true;
            Close();
        }

        private void OnCancelButtonClick(object sender, EventArgs e)
        {
            Close();
        }

        // Cancel and the window's close button both end here. The highlight
        // settings were applied live while the dialog was open, so the old
        // values go back into the same ResultsOptions object: the main
        // window listens to that object's events, and replacing it would
        // also drop the view mode and other settings the dialog never shows.
        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!m_accepted)
            {
                m_options.thresholdChoices = m_oldThresholdChoices;
                m_oldResultsOptions.CopyHighlightTo(m_options.resultsOptions);
                m_options.resultsOptions.RaiseEventOnHighlightDifferenceChange();
            }
        }

        private void OnSetDefaultButtonClick(object sender, EventArgs e)
        {
            m_defaultCoreOptions.CopyTo(ref m_newCoreOptions);
            m_inited = false;
            GetOptions();
            // The default threshold, not the one last used with the default algorithm.
            ShowThresholds(m_newCoreOptions.compareOptions.algorithmComparing,
                m_newCoreOptions.compareOptions.butteraugliSize, m_newCoreOptions.compareOptions.thresholdDifference);
            m_inited = true;
            UpdateItemsEnabling();
        }
    }
}
