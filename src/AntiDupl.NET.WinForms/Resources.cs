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
using System.Collections; 
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Xml;
using System.Xml.Serialization;
using System.IO;
using System.Diagnostics;
using System.ComponentModel;

namespace AntiDupl.NET.WinForms
{
    static public class Resources
    {
        static private string GetPath(string path, string name, string extension)
        {
            return string.Format("{0}\\{1}{2}", path, name, extension);
        }

        static private string CreateIfNotExists(string path)
        {
            DirectoryInfo directoryInfo = new DirectoryInfo(path);
            if (!directoryInfo.Exists)
                directoryInfo.Create();
            return path;
        }

        static public string GetDefaultUserPath()
        {
#if PUBLISH
            return CreateIfNotExists(System.IO.Path.Combine(Application.StartupPath, "user"));
#else
            try
            {
                return CreateIfNotExists(System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AntiDupl.NET", "user"));
            }
            catch
            {
                return CreateIfNotExists(System.IO.Path.Combine(Application.StartupPath, "user"));
            }
#endif
        }

        static private string m_userPath = null;
        static public string UserPath { get { return m_userPath; } set { m_userPath = value; } }

        static public string ProductName
        {
            get
            {
#if PUBLISH
                return Application.ProductName + " (Portable)";
#else
                return Application.ProductName;
#endif
            }
        }

        static public string ProfilesPath { get { return CreateIfNotExists(string.Format("{0}\\profiles", UserPath)); } }

        static public string DataPath { get { return string.Format("{0}\\data", Application.StartupPath); } }

        static public string Path { get { return string.Format("{0}\\resources", DataPath); } }

        static public class Images
        {
            static public Image GetNullImage()
            {
                Bitmap bitmap = new Bitmap(1, 1);
                bitmap.SetPixel(0, 0, Color.FromArgb(0, 0, 0, 0));
                return bitmap;
            }

            /// <summary>The dot of a selected menu choice, in the menu text colour.</summary>
            static public Image GetImageWithCircle(int width, int height, double radius)
            {
                Bitmap bitmap = new Bitmap(width, height);
                Color color = SystemColors.MenuText;
                for (int x = 0; x < width; x++)
                {
                    int xx = x - width / 2;
                    for (int y = 0; y < height; y++)
                    {
                        int yy = y - height / 2;
                        if (xx * xx + yy * yy < radius * radius)
                            bitmap.SetPixel(x, y, Color.FromArgb(0xFF, color.R, color.G, color.B));
                        else
                            bitmap.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
                    }
                }
                return bitmap;
            }

            static public Image Get(string name)
            {
                Image image;
                try
                {
                    string extension = System.IO.Path.GetExtension(name);
                    if (string.IsNullOrEmpty(extension))
                        extension = Extension;
                    image = Image.FromFile(GetPath(Path, System.IO.Path.GetFileNameWithoutExtension(name), extension));
                }
                catch
                {
                    image = GetNullImage();
                }
                return image;
            }

            static private string Path { get {return string.Format("{0}\\images", Resources.Path);}}

            static private string Extension { get { return ".img"; } }
        }

        static public class Icons
        {
            static public Icon Get(Size size)
            {
                Icon icon = Get();
                return new Icon(icon, size);
            }

            static public Icon Get()
            {
                Icon icon = null;
                try
                {
                    icon = new Icon(GetPath(Path, "Icon", Extension));
                }
                catch
                {
                    try
                    {
                        icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    }
                    catch
                    {
                    } 
                }
                return icon;
            }

            static private string Path { get { return string.Format("{0}\\icons", Resources.Path); } }

            static private string Extension { get { return ".ico"; } }
        }
        
        static public class Strings
        {
            public delegate void CurrentChangeHandler();
            /// <summary>
            /// Событие вызываемое при смене языка
            /// </summary>
            public static event CurrentChangeHandler OnCurrentChange;

            static public void Initialize()
            {
                m_strings.Clear();

                m_strings.Add(StringsDefaultEnglish.Get());
                m_strings.Add(StringsDefaultRussian.Get());

                DirectoryInfo directoryInfo = new DirectoryInfo(Path);
                if (directoryInfo.Exists)
                {
                    FileInfo[] fileInfos = directoryInfo.GetFiles(Filter, SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < fileInfos.Length; i++)
                    {
                        AntiDupl.NET.WinForms.Strings strings = Load(fileInfos[i].FullName);
                        if(strings != null)
                        {
                            string name = System.IO.Path.GetFileNameWithoutExtension(fileInfos[i].FullName);
                            if (name.CompareTo(StringsDefaultRussian.Get().Name) != 0 &&
                                name.CompareTo(StringsDefaultEnglish.Get().Name) != 0)
                            {
                                strings.Name = name;
                                m_strings.Add(strings);
                            }
                        }
                    }
                }

                try
                {
                    CreateIfNotExists(Path);
                    Save(StringsDefaultEnglish.Get());
                    Save(StringsDefaultRussian.Get());
                }
                catch(Exception)
                {
                }
            }
            
            static private AntiDupl.NET.WinForms.Strings Load(string path)
            {
                FileInfo fileInfo = new FileInfo(path);
                if (fileInfo.Exists)
                {
                    try
                    {
                        XmlSerializer xmlSerializer = new XmlSerializer(typeof(AntiDupl.NET.WinForms.Strings));
                        FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read);
                        AntiDupl.NET.WinForms.Strings strings = (AntiDupl.NET.WinForms.Strings)xmlSerializer.Deserialize(fileStream);
                        fileStream.Close();
                        return strings;
                    }
                    catch
                    {
                        return null;
                    }
                }
                else
                    return null;
            }

            static private void Save(AntiDupl.NET.WinForms.Strings strings)
            {
                try
                {

                    TextWriter writer = new StreamWriter(GetPath(Path, strings.Name, Extension));
                    XmlSerializer xmlSerializer = new XmlSerializer(typeof(AntiDupl.NET.WinForms.Strings));
                    xmlSerializer.Serialize(writer, strings);
                    writer.Close();
                }
                catch
                {
                }
            }

            static private string Path { get { return string.Format("{0}\\strings", Resources.Path); } }

            static private string Extension { get { return ".xml"; } }

            static private string Filter { get { return "*.xml"; } }

            public static int Count 
            { 
                get 
                {
                    return m_strings.Count;
                }
            }
            
            public static int CurrentIndex
            {
                get
                {
                    return m_currentIndex;
                }
            }
            
            public static AntiDupl.NET.WinForms.Strings Current
            {
                get 
                {
                    if (m_currentIndex < Count && m_currentIndex >= 0)
                        return (AntiDupl.NET.WinForms.Strings)m_strings[m_currentIndex];
                    else
                        return null; 
                }
            }
            
            public static AntiDupl.NET.WinForms.Strings Get(int index)
            {
                if (index < Count && index >= 0)
                    return (AntiDupl.NET.WinForms.Strings)m_strings[index];
                else
                    return null;
            }

            public static bool SetCurrent(int index)
            {
                if (index != m_currentIndex && index < Count && index >= 0)
                {
                    m_currentIndex = index;
                    if (OnCurrentChange != null)
                        OnCurrentChange();
                    return true;
                }
                else
                    return false;
            }
            
            public static bool SetCurrent(string name)
            {
                for(int i = 0; i < Count; i++)
                {
                    if(Get(i).Name.CompareTo(name) == 0)
                    {
                        return SetCurrent(i);
                    }
                }
                for(int i = 0; i < Count; i++)
                {
                    if(Get(i).Name.CompareTo(StringsDefaultEnglish.Get().Name) == 0)
                    {
                        return SetCurrent(i);
                    }
                }
                return false;
            }

            public static bool IsCurrentRussian()
            {
                return Current.Name.CompareTo(StringsDefaultRussian.Get().Name) == 0;
            }

            public static bool IsCurrentEnglish()
            {
                return Current.Name.CompareTo(StringsDefaultEnglish.Get().Name) == 0;
            }

            public static bool IsCurrentRussianFamily()
            {
                return IsCurrentRussian() ||
                    Current.Name.CompareTo("Belarusian") == 0 ||
                    Current.Name.CompareTo("Ukrainian") == 0;
            }
            
            private static ArrayList m_strings = new ArrayList();
            private static int m_currentIndex = 0;

            public static void Update()
            {
                if (OnCurrentChange != null)
                    OnCurrentChange();
            }
        }

        static public class WebLinks
        {
            public const string GithubComAntidupl = "http://ermig1979.github.io/AntiDupl";
            public const string GithubComAntiduplEnglish = "http://ermig1979.github.io/AntiDupl/english/index.html";
            public const string GithubComAntiduplRussian = "http://ermig1979.github.io/AntiDupl/russian/index.html";
            public const string Version = "http://ermig1979.github.io/AntiDupl/version.xml";

            public const string Simd = "http://ermig1979.github.io/Simd";
            public const string OpenJpeg = "http://www.openjpeg.org";
            public const string LibWebp = "https://github.com/webmproject/libwebp";
            public const string LibJpegTurbo = "http://www.libjpeg-turbo.org";
            public const string LibHeif = "http://www.libheif.org";
            public const string LibAvif = "https://github.com/AOMediaCodec/libavif";
            public const string LibJxl = "https://github.com/libjxl/libjxl";


            public static string GithubComAntiduplCurrent
            {
                get
                {
                    if (Strings.IsCurrentRussianFamily())
                        return GithubComAntiduplRussian;
                    else
                        return GithubComAntiduplEnglish;
                }
            }
        }

        static public class Help
        {        
            static private string GetUrl(string page)
            {
                StringBuilder builder = new StringBuilder(WebLinks.GithubComAntidupl);
                builder.Append("/data/help");
                if (Strings.IsCurrentRussianFamily())
                    builder.Append("/russian");
                else
                    builder.Append("/english");
                builder.Append("/index.html");
                if(page != null)
                {
                    builder.Append("?page=");
                    builder.Append(page);
                }
                return builder.ToString();
            }

            private class Starter
            {
                private string m_url;

                public Starter(Form form, string url)
                {
                    m_url = url;
                    form.HelpButton = true;
                    form.HelpButtonClicked += new CancelEventHandler(OnHelpButtonClicked);
                }

                private void OnHelpButtonClicked(Object sender, CancelEventArgs e)
                {
                    Help.Show(m_url);
                }
            }

            static public void Show(string url)
            {
                try
                {
                    if (url.Substring(0, 4).ToUpper() != "HTTP")
                    {
                        string keyName = @"HTTP\shell\open\command";
                        Microsoft.Win32.RegistryKey registryKey = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(keyName, false);
                        if (registryKey != null)
                        {
                            string defaultBrouserPath = ((string)registryKey.GetValue(null, null)).Split('"')[1];
                            Process.Start(defaultBrouserPath, url);
                        }
                    }
                    else
                    {
                        ProcessStartInfo info = new ProcessStartInfo();
                        info.FileName = url;
                        info.UseShellExecute = true;
                        Process.Start(info);
                    }
                }
                catch
                {
                }
            }

            static public void Bind(Form form, string path)
            {
                form.Tag = new Starter(form, path);
            }

            static public string Index { get { return GetUrl(null); } }
            static public string Options { get { return GetUrl("options.html"); } }
            static public string Paths { get { return GetUrl("paths.html"); } }
            static public string HotKeys { get { return GetUrl("hotkeys.html"); } }
        }

        static public class Logs
        {
            static public string RemovalCategory { get { return string.Format("{0}{1}removal-category.log", Resources.UserPath, System.IO.Path.DirectorySeparatorChar); } }
            static public string Performance { get { return string.Format("{0}\\performance.txt", Resources.UserPath); } }
        }
    }
}

