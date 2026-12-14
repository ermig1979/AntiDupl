/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2023 Yermalayeu Ihar,
*               2013-2023 Borisov Dmitry.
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

#include "adAvif.h"
#include "adPerformance.h"
#include "adLogger.h"

#include <avif/avif.h>

namespace ad
{
	bool TAvif::Supported(HGLOBAL hGlobal)
	{
		if (hGlobal)
		{
			uint8_t* data = (uint8_t*)::GlobalLock(hGlobal);
			size_t data_size = ::GlobalSize(hGlobal);

			const auto avif_data = avifROData{ data, data_size };
			bool filetype_supported = avifPeekCompatibleFileType(&avif_data);

			::GlobalUnlock(hGlobal);

			return filetype_supported;
		}
		return false;
	}

	// The frames of an image sequence after the first, which the decoder
	// has just given, with every frame's duration and the repetition count.
	// bgra: the buffer the first frame was converted into.
	static uint64_t HashOtherFrames(avifDecoder* decoder, avifRGBImage & bgra)
	{
		TFramesHash hash;
		hash.AddValue(decoder->timescale);
		hash.AddValue(uint64_t(int64_t(decoder->repetitionCount)));
		hash.AddValue(decoder->imageTiming.durationInTimescales);
		for (int i = 1; i < decoder->imageCount; ++i)
		{
			if (avifDecoderNextImage(decoder) == AVIF_RESULT_OK &&
				decoder->image->width == bgra.width && decoder->image->height == bgra.height &&
				avifImageYUVToRGB(decoder->image, &bgra) == AVIF_RESULT_OK)
			{
				hash.AddFrame(TView(bgra.width, bgra.height, bgra.rowBytes, TView::Bgra32, bgra.pixels));
				hash.AddValue(decoder->imageTiming.durationInTimescales);
			}
			else
			{
				// A frame that cannot be read counts too: the file is still
				// not a picture of one frame.
				hash.AddValue(uint64_t(i));
			}
		}
		return hash.Get();
	}

	TAvif* TAvif::Load(HGLOBAL hGlobal)
	{
		AD_FUNCTION_PERFORMANCE_TEST

		TAvif* pAvif = NULL;
		if (hGlobal)
		{
			uint8_t* data = (uint8_t*)::GlobalLock(hGlobal);
			size_t data_size = ::GlobalSize(hGlobal);

			avifDecoder* decoder = avifDecoderCreate();

			avifResult result = avifDecoderSetIOMemory(decoder, data, data_size);
			if (result != AVIF_RESULT_OK)
			{
				avifDecoderDestroy(decoder);
#ifdef AD_LOGGER_ENABLE
				AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
				return NULL;
			}

			result = avifDecoderParse(decoder);
			if (result != AVIF_RESULT_OK)
			{
				avifDecoderDestroy(decoder);
#ifdef AD_LOGGER_ENABLE
				AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
				return NULL;
			}

			result = avifDecoderNextImage(decoder);
			if (result != AVIF_RESULT_OK)
			{
				avifDecoderDestroy(decoder);
#ifdef AD_LOGGER_ENABLE
				AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
				return NULL;
			}


			avifRGBImage bgra_image;
			memset(&bgra_image, 0, sizeof(bgra_image));

			avifRGBImageSetDefaults(&bgra_image, decoder->image);
			bgra_image.format = AVIF_RGB_FORMAT_BGRA;
			bgra_image.depth = 8;

			avifRGBImageAllocatePixels(&bgra_image);

			result = avifImageYUVToRGB(decoder->image, &bgra_image);
			if (result != AVIF_RESULT_OK)
			{
				avifRGBImageFreePixels(&bgra_image);
				avifDecoderDestroy(decoder);
#ifdef AD_LOGGER_ENABLE
				AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
				return NULL;

			}

			TView* pView_BGRA = new TView(bgra_image.width, bgra_image.height, bgra_image.rowBytes, TView::Bgra32, NULL);

			AD_PERFORMANCE_TEST_SET_SIZE(bgra_image.width * bgra_image.height)

			if (pView_BGRA)
			{
				memcpy(pView_BGRA->data, bgra_image.pixels, bgra_image.height * bgra_image.rowBytes);
				pAvif = new TAvif();
				pAvif->m_pView = pView_BGRA;
				pAvif->m_format = TImage::Avif;
				if (decoder->imageCount > 1)
					pAvif->m_otherFramesHash = HashOtherFrames(decoder, bgra_image);
			}
			else
			{
				delete pView_BGRA;
			}

			avifRGBImageFreePixels(&bgra_image);
			avifDecoderDestroy(decoder);
			// The decoder reads the file's memory for every frame.
			::GlobalUnlock(hGlobal);
			return pAvif;
		}
		return NULL;
	}
}