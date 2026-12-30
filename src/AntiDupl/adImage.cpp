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
#include <vector>

#define XXH_INLINE_ALL
#include <xxhash.h>

#include "adOptions.h"
#include "adFileUtils.h"
#include "adImage.h"
#include "adGdiplus.h"
#include "adOpenJpeg.h"
#include "adPsd.h"
#include "adDds.h"
#include "adTga.h"
#include "adWebp.h"
#include "adTurboJpeg.h"
#include "adHeif.h"
#include "adAvif.h"
#include "adJxl.h"

namespace ad
{
    const size_t EXTENSION_MAX_COUNT = 9;
    const TChar *s_FormatExtensions[TImage::FormatSize][EXTENSION_MAX_COUNT + 1] = 
    {
        {0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// None = 0
        {TEXT("BMP") , TEXT("DIB") , TEXT("RLE") , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Bmp = 1
        {TEXT("GIF") , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Gif = 2
        {TEXT("JPEG"), TEXT("JFIF"), TEXT("JPG") , TEXT("JPE") , TEXT("JIFF"), TEXT("JIF") , TEXT("J")   , TEXT("JNG") , TEXT("JFF") , 0},// Jpeg = 3
        {TEXT("PNG") , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Png = 4
        {TEXT("TIF") , TEXT("TIFF"), 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Tiff = 5
        {TEXT("EMF") , TEXT("EMZ") , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Emf = 6
        {TEXT("WMF") , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Wmf = 7
        {TEXT("EXIF"), 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Exif = 8
        {TEXT("ICON"), TEXT("ICO") , TEXT("ICN") , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Icon = 9
        {TEXT("JP2") , TEXT("J2K") , TEXT("J2C") , TEXT("JPC") , TEXT("JPF") , TEXT("JPX") , 0           , 0           , 0           , 0},// Jp2 = 10
        {TEXT("PSD") , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Psd = 11
		{TEXT("DDS") , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Dds = 12
		{TEXT("TGA") , TEXT("TPIC"), 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Tga = 13
		{TEXT("WEBP"), 0,			 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Webp = 14
        {TEXT("HEIF"), TEXT("HEIC"), 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Heif = 15
        {TEXT("AVIF"), 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Avif = 16
        {TEXT("JXL"),  0           , 0           , 0           , 0           , 0           , 0           , 0           , 0           , 0},// Jxl = 17
    };
    //-------------------------------------------------------------------------

    TFramesHash::TFramesHash()
        :m_state(XXH3_createState()),
        m_empty(true)
    {
        if(m_state)
            XXH3_64bits_reset((XXH3_state_t*)m_state);
    }

    TFramesHash::~TFramesHash()
    {
        if(m_state)
            XXH3_freeState((XXH3_state_t*)m_state);
    }

    bool TFramesHash::AddPixels(const TView & view, bool hideUnseen)
    {
        if(m_state == NULL || (view.format != TView::Bgra32 && view.format != TView::Rgba32 && view.format != TView::Rgb24))
            return false;
        XXH3_state_t * state = (XXH3_state_t*)m_state;
        const size_t rowSize = view.width * 4;
        std::vector<TUInt8> row(rowSize);
        for(size_t y = 0; y < view.height; ++y)
        {
            const TUInt8 * src = view.data + y * view.stride;
            if(view.format == TView::Bgra32 && !hideUnseen)
            {
                XXH3_64bits_update(state, src, rowSize);
                continue;
            }
            if(view.format == TView::Bgra32)
                memcpy(row.data(), src, rowSize);
            else if(view.format == TView::Rgba32)
                SimdBgraToRgba(src, view.width, 1, view.stride, row.data(), rowSize); // swaps red and blue
            else
                SimdRgbToBgra(src, view.width, 1, view.stride, row.data(), rowSize, 0xFF);
            if(hideUnseen)
            {
                for(size_t x = 0; x < rowSize; x += 4)
                {
                    if(row[x + 3] == 0)
                        row[x] = row[x + 1] = row[x + 2] = 0;
                }
            }
            XXH3_64bits_update(state, row.data(), rowSize);
        }
        m_empty = false;
        return true;
    }

    void TFramesHash::AddFrame(const TView & view)
    {
        AddValue(view.width);
        AddValue(view.height);
        AddPixels(view, true);
    }

    void TFramesHash::AddBytes(const void * data, size_t size)
    {
        if(m_state)
        {
            XXH3_64bits_update((XXH3_state_t*)m_state, data, size);
            m_empty = false;
        }
    }

    void TFramesHash::AddValue(uint64_t value)
    {
        AddBytes(&value, sizeof(value));
    }

    uint64_t TFramesHash::Get() const
    {
        if(m_state == NULL || m_empty)
            return 0;
        const uint64_t hash = XXH3_64bits_digest((const XXH3_state_t*)m_state);
        return hash == 0 ? 1 : hash;
    }

    //-------------------------------------------------------------------------

    TImage::TImage()
        :m_pView(NULL),
        m_format(None),
        m_otherFramesHash(0)
    {
    }

    TImage::~TImage()
    {
        FreeView();
    }

    void TImage::FreeView()
    {
        if(m_pView)
            delete m_pView;
        m_pView = NULL;
    }

    TStrings TImage::Extensions(TImage::TFormat format)
    {
        TStrings extensions;
        if(format > None && format < FormatSize)
        {
            extensions.reserve(EXTENSION_MAX_COUNT);
            for(size_t i = 0; s_FormatExtensions[format][i]; ++i)
                extensions.push_back(s_FormatExtensions[format][i]);
        }
        return extensions;
    }

	// Вызывается из adDataCollector.cpp
    TImage* TImage::Load(HGLOBAL hGlobal, const TOptions * pOptions)
    {
        if(TOpenJpeg::Supported(hGlobal))
            return TOpenJpeg::Load(hGlobal);
        else if(TPsd::Supported(hGlobal))
            return TPsd::Load(hGlobal);
		else if(TDds::Supported(hGlobal))
			return TDds::Load(hGlobal);
		else if(TTga::Supported(hGlobal))
			return TTga::Load(hGlobal);
		else if (TWebp::Supported(hGlobal))
			return TWebp::Load(hGlobal);
        else if (TAvif::Supported(hGlobal))
            return TAvif::Load(hGlobal);
        else if (TJxl::Supported(hGlobal))
            return TJxl::Load(hGlobal);
        else if (THeif::Supported(hGlobal))
            return THeif::Load(hGlobal);
#ifdef AD_TURBO_JPEG_ENABLE
        // One decoder for every JPEG, so files with the same pixels get the
        // same planes whatever their metadata segments. GDI+ takes what
        // libjpeg-turbo can't decode (CMYK into BGRA, for one).
        if (pOptions->advanced.useLibJpegTurbo && TTurboJpeg::Supported(hGlobal))
        {
            if (TImage* pImage = TTurboJpeg::Load(hGlobal))
                return pImage;
        }
#endif//AD_TURBO_JPEG_ENABLE
        return TGdiplus::Load(hGlobal);
    }
    
    TImage* TImage::Load(const TChar * fileName, const TOptions* pOptions)
    {
        TImage *pImage = NULL;
        HGLOBAL hGlobal = LoadFileToMemory(fileName);
        if(hGlobal)
        {
            pImage = Load(hGlobal, pOptions);
            ::GlobalFree(hGlobal);
        }
        return pImage;
    }
}