/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2023 Yermalayeu Ihar.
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
using System.Text.RegularExpressions;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Which file of a duplicate pair a removal category selected for deletion.
    /// </summary>
    public enum RemovalCategoryPosition
    {
        None,
        First,
        Second
    }

    /// <summary>
    /// A "removal category" is a code defined rule used to remove redundant files
    /// from the duplicate pairs which AntiDupl has already found.
    ///
    /// A category matches a file by its file name only (not the full path) using a
    /// regular expression and then deletes that file only if it is strictly smaller
    /// than its pair partner in BOTH the file size (bytes) and the total pixel area
    /// (width * height). "Strictly smaller" means strictly less than: an equal file
    /// size or an equal pixel area does not satisfy the condition.
    ///
    /// Defect image results (single flagged images without a pair) are never handled
    /// by removal categories.
    ///
    /// Categories are defined in source code (see <see cref="RemovalCategories"/>),
    /// they are not editable at run time.
    /// </summary>
    public class RemovalCategory
    {
        private readonly Regex m_fileNameRegex;

        /// <summary>
        /// Creates a category with a case sensitive file name pattern.
        /// Use the overload with <see cref="RegexOptions"/> to change matching options
        /// (for example <see cref="RegexOptions.IgnoreCase"/>).
        /// </summary>
        public RemovalCategory(string name, string fileNamePattern)
            : this(name, fileNamePattern, RegexOptions.CultureInvariant)
        {
        }

        public RemovalCategory(string name, string fileNamePattern, RegexOptions options)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Category name must not be empty!", "name");
            if (fileNamePattern == null)
                throw new ArgumentNullException("fileNamePattern");

            Name = name;
            FileNamePattern = fileNamePattern;
            m_fileNameRegex = new Regex(fileNamePattern, options);
        }

        /// <summary>
        /// Short human readable name of the category (used in the context menu).
        /// </summary>
        public string Name { get; private set; }

        /// <summary>
        /// Regular expression the file name is matched against.
        /// </summary>
        public string FileNamePattern { get; private set; }

        /// <summary>
        /// Tests the given file name (without directory) against the category pattern.
        /// </summary>
        public bool IsFileNameMatch(string fileName)
        {
            return !string.IsNullOrEmpty(fileName) && m_fileNameRegex.IsMatch(fileName);
        }

        /// <summary>
        /// Applies the category rule to a single duplicate pair.
        /// Returns the position of the file (if any) that must be deleted.
        ///
        /// The file is deleted only when its name matches the category pattern AND it
        /// is strictly smaller than the other file of the pair in both the file size
        /// and the pixel area. If both names match, whichever file is strictly smaller
        /// in both measures is selected; if neither qualifies, no action is taken.
        /// </summary>
        public RemovalCategoryPosition Evaluate(
            string firstName, ulong firstSize, ulong firstArea,
            string secondName, ulong secondSize, ulong secondArea)
        {
            bool firstMatch = IsFileNameMatch(firstName);
            bool secondMatch = IsFileNameMatch(secondName);
            if (!firstMatch && !secondMatch)
                return RemovalCategoryPosition.None;

            // The file to delete must be strictly smaller in BOTH measures.
            bool firstSmaller = firstSize < secondSize && firstArea < secondArea;
            bool secondSmaller = secondSize < firstSize && secondArea < firstArea;

            if(firstMatch && !secondMatch)
                return RemovalCategoryPosition.First;

            if(secondMatch && !firstMatch)
                return RemovalCategoryPosition.Second;

            // If both match, keep the existing smaller-in-both-measures rule.
            if(firstMatch && secondMatch)
            {
                if(firstSize < secondSize && firstArea < secondArea)
                    return RemovalCategoryPosition.First;
                if(secondSize < firstSize && secondArea < firstArea)
                    return RemovalCategoryPosition.Second;
            }

            return RemovalCategoryPosition.None;
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
