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
using System.Xml;
using System.Xml.Serialization;
using System.IO;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    public class Options
    {
        public delegate void VisibleChangeHandler(bool visible);

        public delegate void ChangeHandler();
        public event ChangeHandler OnChange;
        public void Change()
        {
            if (OnChange != null)
                OnChange();
        }

        private string m_language = StringsDefaultEnglish.Get().Name;
        public string Language
        {
            get
            {
                return m_language;
            }
            set
            {
                if (m_language != value)
                {
                    m_language = value;
                    Resources.Strings.SetCurrent(m_language);
                }
            }
        }

        public bool onePath = false;
        public bool checkingForUpdates = true;
        public bool useImageDataBase = true;
        public bool checkResultsAtLoading = true;
        public bool checkMistakesAtLoading = true;
        public bool loadProfileOnLoading = true;
        public bool saveProfileOnClosing = true;
        public string imageDiffExecutablePath = "";
        public string imageDiffExecutableArguments = "";
        public string imageDiff2ExecutablePath = "";
        public string imageDiff2ExecutableArguments = "";
        public string dinov2ModelPath = "";
        public string lightGlueModelPath = "";
        private decimal m_deepDistancePercent = 45;
        public decimal deepDistancePercent
        {
            get => m_deepDistancePercent;
            set => m_deepDistancePercent = Math.Round(Math.Clamp(value, 0m, 100m), MidpointRounding.AwayFromZero);
        }
        public bool useDeepSearch = false;
        public bool deepVerifyWithLightGlue = true;
        /// <summary>Light (Classic), Dark or as Windows is set (System); applied at start-up.</summary>
        public SystemColorMode colorMode = SystemColorMode.Classic;

        public MainFormOptions mainFormOptions = new MainFormOptions();
        public ResultsOptions resultsOptions = new ResultsOptions();
        public HotKeyOptions hotKeyOptions= new HotKeyOptions();

        public string coreOptionsFileName = GetDefaultCoreOptionsFileName();

        /// <summary>
        /// The threshold last used with each algorithm (Butteraugli: with
        /// each working size), so that switching back to it restores it.
        /// </summary>
        public List<ThresholdChoice> thresholdChoices = new List<ThresholdChoice>();

        /// <summary>Whether switching the algorithm restores its threshold
        /// (thresholdChoices) rather than setting its default.</summary>
        public bool rememberThresholds = true;

        public double RememberedThreshold(string scale, double fallback)
        {
            ThresholdChoice choice = thresholdChoices.Find(c => c.scale == scale);
            return choice != null ? choice.threshold : fallback;
        }

        public void RememberThreshold(string scale, double threshold)
        {
            ThresholdChoice choice = thresholdChoices.Find(c => c.scale == scale);
            if (choice == null)
                thresholdChoices.Add(new ThresholdChoice { scale = scale, threshold = threshold });
            else
                choice.threshold = threshold;
        }

        /// <summary>Set when Load fell back to the defaults.</summary>
        [XmlIgnore]
        public UnreadableSettingsFile LoadProblem;

        public string GetResultsFileName()
        {
            return Path.ChangeExtension(coreOptionsFileName, ".adr");
        }

        static public Options Load()
        {
            FileInfo fileInfo = new FileInfo(Options.GetOptionsFileName());
            if (fileInfo.Exists)
            {
                FileStream fileStream = null;
                try
                {
                    XmlSerializer xmlSerializer = new XmlSerializer(typeof(Options));
                    fileStream = new FileStream(Options.GetOptionsFileName(), FileMode.Open, FileAccess.Read);
                    Options options = (Options)xmlSerializer.Deserialize(fileStream);
                    if (options.resultsOptions == null)
                        options.resultsOptions = new ResultsOptions();
                    else
                        options.resultsOptions.Check();
                    if (options.hotKeyOptions == null)
                        options.hotKeyOptions = new HotKeyOptions();
                    else
                        options.hotKeyOptions.Check();
                    fileStream.Close();
                    return options;
                }
                catch (Exception exception)
                {
                    if (fileStream != null)
                        fileStream.Close();
                    Options options = new Options();
                    options.LoadProblem = new UnreadableSettingsFile(Options.GetOptionsFileName(), exception);
                    return options;
                }
            }
            else
                return new Options();
        }

        public Options()
        {
        }

        public Options(Options options)
        {
            resultsOptions = new ResultsOptions(options.resultsOptions);
            mainFormOptions = new MainFormOptions(options.mainFormOptions);
            hotKeyOptions = new HotKeyOptions(options.hotKeyOptions);
            coreOptionsFileName = (string)options.coreOptionsFileName.Clone();
            
            Language = options.Language;
            onePath = options.onePath;
            checkingForUpdates = options.checkingForUpdates;
            useImageDataBase = options.useImageDataBase;
            checkResultsAtLoading = options.checkResultsAtLoading;
            checkMistakesAtLoading = options.checkMistakesAtLoading;
            loadProfileOnLoading = options.loadProfileOnLoading;
            saveProfileOnClosing = options.saveProfileOnClosing;
            imageDiffExecutablePath = options.imageDiffExecutablePath;
            imageDiffExecutableArguments = options.imageDiffExecutableArguments;
            imageDiff2ExecutablePath = options.imageDiff2ExecutablePath;
            imageDiff2ExecutableArguments = options.imageDiff2ExecutableArguments;
            colorMode = options.colorMode;
            thresholdChoices = ThresholdChoice.Clone(options.thresholdChoices);
            rememberThresholds = options.rememberThresholds;
        }

        public void Save()
        {
            TextWriter writer = null;
            try
            {
                writer = new StreamWriter(Options.GetOptionsFileName());
                XmlSerializer xmlSerializer = new XmlSerializer(typeof(Options));
                xmlSerializer.Serialize(writer, this);
            }
            catch
            {
            }
            if (writer != null)
                writer.Close();
        }
 
        public Options Clone()
        {
            return new Options(this);
        }

        public void CopyTo(ref Options options)
        {
            resultsOptions.CopyTo(ref options.resultsOptions);
            mainFormOptions.CopyTo(ref options.mainFormOptions);
            hotKeyOptions.CopyTo(ref options.hotKeyOptions);
            options.coreOptionsFileName = (string)coreOptionsFileName.Clone();

            options.Language = Language;
            options.onePath = onePath;
            options.checkingForUpdates = checkingForUpdates;
            options.useImageDataBase = useImageDataBase;
            options.checkResultsAtLoading = checkResultsAtLoading;
            options.checkMistakesAtLoading = checkMistakesAtLoading;
            options.loadProfileOnLoading = loadProfileOnLoading;
            options.saveProfileOnClosing = saveProfileOnClosing;
            options.imageDiffExecutablePath = imageDiffExecutablePath;
            options.imageDiffExecutableArguments = imageDiffExecutableArguments;
            options.imageDiff2ExecutablePath = imageDiff2ExecutablePath;
            options.imageDiff2ExecutableArguments = imageDiff2ExecutableArguments;
            options.colorMode = colorMode;
            options.thresholdChoices = ThresholdChoice.Clone(thresholdChoices);
            options.rememberThresholds = rememberThresholds;
        }

        public static void PathCopy(string[] source, ref string[] destination)
        {
            destination = new string[source.GetLength(0)];
            for (int i = 0; i < source.GetLength(0); ++i)
                destination[i] = (string)source[i].Clone();
        }

        public static string[] PathClone(string[] path)
        {
            string[] clone = new string[0];
            PathCopy(path, ref clone);
            return clone;
        }

        public static bool Equals(string[] path1, string[] path2)
        {
            if (path1.Length != path2.Length)
                return false;
            for (int i = 0; i < path1.Length; ++i)
                if (path1[i].CompareTo(path2[i]) != 0)
                    return false;
            return true;
        }

        static public string GetOptionsFileName()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Resources.UserPath);
            builder.Append("\\options.xml");
            return builder.ToString();
        }

        static public string GetMistakeDataBaseFileName()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Resources.UserPath);
            builder.Append("\\mistakes.adm");
            return builder.ToString();
        }

        static public string GetDefaultCoreOptionsFileName()
        {
            return string.Format("{0}\\default.xml", Resources.ProfilesPath);
        }

        public bool Equals(Options options)
        {
            if (checkingForUpdates != options.checkingForUpdates)
                return false;
            if (onePath != options.onePath)
                return false;
            if (rememberThresholds != options.rememberThresholds)
                return false;
            if (useImageDataBase != options.useImageDataBase)
                return false;
            if (checkResultsAtLoading != options.checkResultsAtLoading)
                return false;
            if (checkMistakesAtLoading != options.checkMistakesAtLoading)
                return false;
            if (loadProfileOnLoading != options.loadProfileOnLoading)
                return false;
            if (saveProfileOnClosing != options.saveProfileOnClosing)
                return false;
            if (imageDiffExecutablePath != options.imageDiffExecutablePath)
                return false;
            if (imageDiffExecutableArguments != options.imageDiffExecutableArguments)
                return false;
            if (imageDiff2ExecutablePath != options.imageDiff2ExecutablePath)
                return false;
            if (imageDiff2ExecutableArguments != options.imageDiff2ExecutableArguments)
                return false;
            if (m_language != options.m_language)
                return false;
            if (!resultsOptions.Equals(options.resultsOptions))
                return false;
            if (!mainFormOptions.Equals(options.mainFormOptions))
                return false;
            if (!hotKeyOptions.Equals(options.hotKeyOptions))
                return false;
            if (!coreOptionsFileName.Equals(options.coreOptionsFileName))
                return false;
            return true;
        }
    }

    /// <summary>A threshold and the scale it was chosen on (CoreOptionsForm.ThresholdScale).</summary>
    public class ThresholdChoice
    {
        public string scale;
        public double threshold;

        public static List<ThresholdChoice> Clone(List<ThresholdChoice> choices)
        {
            return choices.ConvertAll(c => new ThresholdChoice { scale = c.scale, threshold = c.threshold });
        }
    }
}
