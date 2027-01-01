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
using System.Collections.Generic;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Code defined list of the removal categories offered in the results context
    /// menu of the WinForms UI.
    ///
    /// A developer can add or edit categories by changing this file and rebuilding;
    /// there is no run time UI for creating or editing categories. Each category is
    /// defined by a file name regular expression. The deletion rule itself (delete
    /// the matching file only if it is strictly smaller than its pair partner in both
    /// the file size and the pixel area) is fixed in <see cref="RemovalCategory.Evaluate"/>.
    /// </summary>
    public static class RemovalCategories
    {
        private static readonly RemovalCategory[] s_all = new RemovalCategory[]
        {
            // Initial required category: file names containing "img-".
            // For example "photo_img-001.jpg" is matched, "IMG-001.jpg" is not
            // (the pattern is used case sensitively; pass RegexOptions.IgnoreCase
            // to the RemovalCategory constructor to change this).
            new RemovalCategory("img", ".*img-.*"),
            new RemovalCategory("by", ".* by .*"),
        };

        /// <summary>
        /// All removal categories available in the UI.
        /// </summary>
        public static IList<RemovalCategory> All
        {
            get { return s_all; }
        }
    }
}
