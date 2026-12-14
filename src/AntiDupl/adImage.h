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
#ifndef __adImage_h__
#define __adImage_h__

#include "adStrings.h"
#include "adImageExif.h"

namespace ad
{
    struct TOptions;

    //-------------------------------------------------------------------------

    // One XXH3-64 over the pixels of one or more frames and over values
    // such as their delays. Pixels go in as BGRA rows, the layout most
    // decoders give; the others are converted row by row, so the same
    // pixels hash the same whatever the file format.
    class TFramesHash
    {
    public:
        TFramesHash();
        ~TFramesHash();

        // With hideUnseen, the colour under fully transparent pixels counts
        // as black: two images that differ only there show the same picture.
        // False for a pixel format that is not hashed.
        bool AddPixels(const TView & view, bool hideUnseen);
        // A frame of a file of several: its size and its pixels as seen.
        void AddFrame(const TView & view);
        void AddBytes(const void * data, size_t size);
        void AddValue(uint64_t value);
        // 0 when nothing was added, and never 0 otherwise.
        uint64_t Get() const;

    private:
        TFramesHash(const TFramesHash &);
        TFramesHash & operator = (const TFramesHash &);

        void * m_state;
        bool m_empty;
    };

    //-------------------------------------------------------------------------

    class TImage
    {
    public:
        enum TFormat
        {
            None = 0,
            Bmp = 1,
            Gif = 2,
            Jpeg = 3,
            Png = 4,
            Tiff = 5,
            Emf = 6,
            Wmf = 7,
            Exif = 8,
            Icon = 9,
            Jp2 = 10,
            Psd = 11,
			Dds = 12,
			Tga = 13,
			Webp = 14,
            Heif = 15,
            Avif = 16,
            Jxl = 17,
            FormatSize
        };

        virtual ~TImage();

		TImageExif ImageExif() 
		{
			return m_exifInfo; 
		}

        TFormat Format() const {return m_format;}
        TView* View() const {return m_pView;}
        // What a file of several frames holds besides the image in View():
        // a hash of the other frames (an animation's, a TIFF's pages) and of
        // the timing. 0 for a file of one image.
        uint64_t OtherFramesHash() const {return m_otherFramesHash;}

        static TStrings Extensions(TFormat format);
        static TImage* Load(HGLOBAL hGlobal, const TOptions * opOptions);
        static TImage* Load(const TChar * fileName, const TOptions* pOptions);

    protected:
        TImage();

        void FreeView();

        TView *m_pView;
        TFormat m_format;
		TImageExif m_exifInfo;
        uint64_t m_otherFramesHash;
    };
}

#endif//__adImage_h__