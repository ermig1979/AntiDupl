/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar, 2013-2018 Borisov Dmitry.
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
#include <math.h>
#include <climits>
#include <cstdlib>

#include "adButteraugli.h"
#include "adEngine.h"
#include "adImageData.h"
#include "adOptions.h"
#include "adStatus.h"
#include "adResult.h"
#include "adResultStorage.h"
#include "adImageComparer.h"
#include "adImageDataStorage.h"

namespace ad
{
	const unsigned char FRAME_MASK_INDEX = 0xFF;

    //-------------------------------------------------------------------------

    TImageComparer::TImageComparer(TEngine *pEngine)
        :m_pOptions(pEngine->Options()),
        m_pResult(pEngine->Result()),
        m_pTransformedImageData(NULL),
        m_pBuffer(NULL),
        m_pMask(NULL),
        m_asShown(pEngine->Options()->compare.transparentAsShown == TRUE),
        m_pIncomingBlack(NULL),
        m_pFilled(NULL),
        m_pSecondShown(NULL)
    {
        m_background.kind = TBackground::AS_STORED;
        if(m_asShown)
        {
            m_pIncomingBlack = new TImageData(m_pOptions->advanced.reducedImageSize);
            m_pFilled = new TImageData(m_pOptions->advanced.reducedImageSize);
        }
        m_ignoreTransparent = m_asShown && m_pOptions->compare.ignoreTransparent == TRUE;
        // The threshold may be a fraction of a percent: kept as a double, and
        // the sums derived from it rounded up, so that they let through
        // every pair the exact difference is then checked on.
		double thresholdPerPixel = Simd::Square(m_pOptions->compare.thresholdDifference*PIXEL_MAX_DIFFERENCE)/
			Simd::Square(double(DENOMINATOR));
        m_fastThreshold = int(ceil(FAST_DATA_SIZE*thresholdPerPixel));
        m_mainSize = Simd::Square(m_pOptions->advanced.reducedImageSize);
        
        if(m_pOptions->advanced.ignoreFrameWidth > 0)
        {
            int ignoreFrameWidth = m_pOptions->GetIgnoreWidthFrame();
            size_t effectiveMainSize = Simd::Square(m_pOptions->advanced.reducedImageSize - 2*ignoreFrameWidth);
            m_mainThreshold = int(ceil(effectiveMainSize*thresholdPerPixel));
            m_maxDifference = int(Simd::Square(PIXEL_MAX_DIFFERENCE)*effectiveMainSize);
            m_pMask = (TUInt8*)SimdAllocate(m_mainSize, SimdAlignment());
            memset(m_pMask, 0, m_mainSize);
            for(int row = ignoreFrameWidth; row < m_pOptions->advanced.reducedImageSize - ignoreFrameWidth; ++row)
            {
                for(int col = ignoreFrameWidth; col < m_pOptions->advanced.reducedImageSize - ignoreFrameWidth; ++col)
                {
                    m_pMask[row*m_pOptions->advanced.reducedImageSize + col] = FRAME_MASK_INDEX;
                }
            }
        }
        else
        {
            m_mainThreshold = int(ceil(m_mainSize*thresholdPerPixel));
            m_maxDifference = int(Simd::Square(PIXEL_MAX_DIFFERENCE)*m_mainSize);
        }

        if(m_pOptions->compare.transformedImage == TRUE)
        {
            m_pTransformedImageData = new TImageData(m_pOptions->advanced.reducedImageSize);
            m_pBuffer = (TUInt8*)SimdAllocate(m_mainSize + FAST_DATA_SIZE, SimdAlignment());
        }
    }

    TImageComparer::~TImageComparer()
    {
        if(m_pOptions->advanced.ignoreFrameWidth > 0)
        {
            SimdFree(m_pMask);
        }

        if(m_pOptions->compare.transformedImage == TRUE)
        {
            delete m_pTransformedImageData;
            SimdFree(m_pBuffer);
        }

        delete m_pIncomingBlack;
        delete m_pFilled;
        for(std::map<TImageDataPtr, TImageData*>::iterator i = m_blackTwins.begin(); i != m_blackTwins.end(); ++i)
            delete i->second;
        for(std::map<TImageDataPtr, TOpaquePart*>::iterator i = m_opaqueParts.begin(); i != m_opaqueParts.end(); ++i)
            delete i->second;
    }

    void TImageComparer::Accept(TImageDataPtr pImageData, bool add)
    {
        const bool alpha = m_asShown && pImageData->data->alpha;
        if(alpha)
        {
            MakeBlack(m_pIncomingBlack, pImageData);
            if(m_ignoreTransparent)
                MakeOpaquePart(m_incomingPart, pImageData, m_pIncomingBlack);
        }
        Compare(pImageData, pImageData, AD_TRANSFORM_TURN_0);
        if(m_pOptions->compare.transformedImage == TRUE)
        {
            *m_pTransformedImageData = *pImageData;
            for(int i_transform = AD_TRANSFORM_TURN_90; i_transform < AD_TRANSFORM_SIZE; i_transform++)
            {
                m_pTransformedImageData->Turn(m_pBuffer);
                if(i_transform == AD_TRANSFORM_MIRROR_TURN_0)
                    m_pTransformedImageData->Mirror(m_pBuffer);
                if(alpha)
                {
                    MakeBlack(m_pIncomingBlack, m_pTransformedImageData);
                    if(m_ignoreTransparent)
                        MakeOpaquePart(m_incomingPart, m_pTransformedImageData, m_pIncomingBlack);
                }
                Compare(pImageData, m_pTransformedImageData, (adTransformType)i_transform);
            }
        }
        if(add)
            Add(pImageData);
    }

	// Переданное изображение свравнивается с набором проверенных и остальных.
	// pOriginal - оригинальное изображение.
	// pTransformed - трансформированное, если применяется трансформация или то же что и оригинальное.
    void TImageComparer::CompareWithSet(const Set &set, TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        double difference;
		// Если картинка не в проверенных
        if(!pTransformed->valid)
        {
			// Сравниваем с набором проверенных
            for(TImageDataPtrList::const_iterator i = set.valid.begin(); i != set.valid.end(); ++i)
            {
                if(IsDuplPairShown(pTransformed, m_pIncomingBlack, *i, &difference))
                    m_pResult->AddDuplImagePair(pOriginal, *i, difference, transform);
            }
        }
		// Сравниваем с набором остальных
		for(TImageDataPtrList::const_iterator i = set.other.begin(); i != set.other.end(); ++i)
		{
			if(IsDuplPairShown(pTransformed, m_pIncomingBlack, *i, &difference))
				m_pResult->AddDuplImagePair(pOriginal, *i, difference, transform);
		}
	}

	void TImageComparer::AddToSet(Set &set, TImageDataPtr pImageData)
	{
		if(pImageData->valid)
			set.valid.push_back(pImageData);
		else
			set.other.push_back(pImageData);
		if(m_asShown && pImageData->data->alpha)
		{
			TImageData *pBlack = new TImageData(m_pOptions->advanced.reducedImageSize);
			MakeBlack(pBlack, pImageData);
			m_blackTwins[pImageData] = pBlack;
			if(m_ignoreTransparent)
			{
				TOpaquePart *pPart = new TOpaquePart;
				MakeOpaquePart(*pPart, pImageData, pBlack);
				m_opaqueParts[pImageData] = pPart;
			}
		}
    }

    // pFirst is the image being compared, pFirstBlack its twin over black
    // when it has transparency; pSecond an image of the sets.
    bool TImageComparer::IsDuplPairShown(TImageDataPtr pFirst, TImageDataPtr pFirstBlack, TImageDataPtr pSecond, double *pDifference)
    {
        const bool firstAlpha = m_asShown && pFirst->data->alpha;
        const bool secondAlpha = m_asShown && pSecond->data->alpha;
        m_pSecondShown = pSecond;
        m_background.kind = TBackground::AS_STORED;
        if(!firstAlpha && !secondAlpha)
            return IsDuplPairAny(pFirst, pSecond, pDifference);
        TImageDataPtr pSecondBlack = secondAlpha ? m_blackTwins[pSecond] : pSecond;
        bool shown = IsDuplPairOver(pFirst, pFirstBlack, firstAlpha, pSecond, pSecondBlack, secondAlpha, pDifference);
        double masked;
        if(m_ignoreTransparent && PassControls(pFirst, pSecond) &&
            MaskedDifference(pFirst, firstAlpha ? &m_incomingPart : NULL,
                pSecond, secondAlpha ? m_opaqueParts[pSecond] : NULL, &masked) &&
            (!shown || masked < *pDifference))
        {
            *pDifference = masked;
            shown = true;
        }
        return shown;
    }

    bool TImageComparer::IsDuplPairOver(TImageDataPtr pFirst, TImageDataPtr pFirstBlack, bool firstAlpha,
        TImageDataPtr pSecond, TImageDataPtr pSecondBlack, bool secondAlpha, double *pDifference)
    {
        if(firstAlpha && secondAlpha)
            return OverBoth(pFirst, pFirstBlack, pSecond, pSecondBlack, pDifference);
        TUInt8 bgr[3];
        if(firstAlpha)
        {
            if(UniformFill(pFirst, pFirstBlack, pSecond, bgr))
            {
                MakeFilled(m_pFilled, pFirst, pFirstBlack, bgr);
                SetFill(bgr);
                return IsDuplPairAny(m_pFilled, pSecond, pDifference);
            }
            return OverBoth(pFirst, pFirstBlack, pSecond, pSecond, pDifference);
        }
        if(UniformFill(pSecond, pSecondBlack, pFirst, bgr))
        {
            MakeFilled(m_pFilled, pSecond, pSecondBlack, bgr);
            SetFill(bgr);
            return IsDuplPairAny(pFirst, m_pFilled, pDifference);
        }
        return OverBoth(pFirst, pFirst, pSecond, pSecondBlack, pDifference);
    }

    void TImageComparer::SetFill(const TUInt8 *bgr)
    {
        m_background.kind = TBackground::FILL;
        for(int c = 0; c < 3; ++c)
            m_background.bgr[c] = bgr[c];
    }

    // A pair over white and over black: a duplicate only if it is one over
    // both, with the larger difference. Content in the colour of one
    // background vanishes into it, but not into the other.
    bool TImageComparer::OverBoth(TImageDataPtr pFirst, TImageDataPtr pFirstBlack, TImageDataPtr pSecond, TImageDataPtr pSecondBlack, double *pDifference)
    {
        double white, black;
        m_background.kind = TBackground::WHITE;
        if(!IsDuplPairAny(pFirst, pSecond, &white))
            return false;
        m_background.kind = TBackground::BLACK;
        if(!IsDuplPairAny(pFirstBlack, pSecondBlack, &black))
            return false;
        *pDifference = std::max(white, black);
        return true;
    }

    // Whether pOpaque could be pAlpha with its transparency filled in with
    // one colour, and which (B, G, R): where pAlpha is transparent, pOpaque
    // is nearly one colour, and where pAlpha shows its content neither image
    // shows that colour: a picture whose visible part has the colour of the
    // fill (white lines filled with white) would pair with an empty page, and
    // an opaque image that is that one colour there too (a plain square) shows
    // nothing of pAlpha's content, so nothing says it is a copy of it. The
    // colour thumbnails over white and black give each pixel's coverage:
    // over white minus over black is 255 times the uncovered share.
    bool TImageComparer::UniformFill(TImageDataPtr pAlpha, TImageDataPtr pAlphaBlack, TImageDataPtr pOpaque, TUInt8 *bgr)
    {
        // A loose first look on the 4x4 data: pOpaque against pAlpha over
        // one grey level k, fitted, leaves no cell far off.
        const TUInt8 *fw = pAlpha->data->fast, *fb = pAlphaBlack->data->fast, *fo = pOpaque->data->fast;
        double dd = 0, dr = 0;
        for(int i = 0; i < FAST_DATA_SIZE; ++i)
        {
            const double d = double(fw[i]) - fb[i];
            dd += d*d;
            dr += d*(double(fo[i]) - fb[i]);
        }
        const double k = dd > 0 ? std::max(0.0, std::min(1.0, dr/dd)) : 0;
        for(int i = 0; i < FAST_DATA_SIZE; ++i)
        {
            if(fabs(fb[i] + k*(double(fw[i]) - fb[i]) - fo[i]) > UNIFORM_FILL_FAST_DIFFERENCE_MAX)
                return false;
        }

        const TUInt8 *w = pAlpha->data->color, *b = pAlphaBlack->data->color, *o = pOpaque->data->color;
        const size_t pixels = COLOR_IMAGE_SIZE*COLOR_IMAGE_SIZE;
        double sum[3] = {0, 0, 0}, square[3] = {0, 0, 0};
        const int clearFrom = 3*0xFF*(100 - UNIFORM_FILL_COVERAGE_PERCENT)/100;
        const int solidTo = 3*0xFF*UNIFORM_FILL_COVERAGE_PERCENT/100;
        size_t clear = 0, solid = 0;
        for(size_t p = 0; p < pixels; ++p)
        {
            const int uncovered = int(w[3*p]) + w[3*p + 1] + w[3*p + 2] - b[3*p] - b[3*p + 1] - b[3*p + 2];
            if(uncovered >= clearFrom)
            {
                ++clear;
                for(int c = 0; c < 3; ++c)
                {
                    sum[c] += o[3*p + c];
                    square[c] += double(o[3*p + c])*o[3*p + c];
                }
            }
            else if(uncovered <= solidTo)
                ++solid;
        }
        // The pixels that show pAlpha's content: the opaque ones, or, in a
        // picture with too few of them (thin lines, a picture transparent
        // all over), every pixel that is not transparent.
        const int shownTo = solid*100 >= pixels*UNIFORM_FILL_AREA_PERCENT ? solidTo : clearFrom - 1;
        const size_t shown = shownTo == solidTo ? solid : pixels - clear;
        if(clear*100 < pixels*UNIFORM_FILL_AREA_PERCENT || shown*100 < pixels*UNIFORM_FILL_AREA_PERCENT)
            return false;
        for(int c = 0; c < 3; ++c)
        {
            const double mean = sum[c]/clear;
            if(square[c]/clear - mean*mean > Simd::Square(UNIFORM_FILL_DEVIATION_MAX))
                return false;
            bgr[c] = TUInt8(mean + 0.5);
        }
        double contrast = 0, opaqueContrast = 0;
        for(size_t p = 0; p < pixels; ++p)
        {
            const int uncovered = int(w[3*p]) + w[3*p + 1] + w[3*p + 2] - b[3*p] - b[3*p + 1] - b[3*p + 2];
            if(uncovered <= shownTo)
            {
                int most = 0, opaqueMost = 0;
                for(int c = 0; c < 3; ++c)
                {
                    // pAlpha laid over the fill, as MakeFilled: a pixel
                    // half covered shows half its contrast.
                    const int filled = b[3*p + c] + ((int(w[3*p + c]) - b[3*p + c])*bgr[c] + 127)/255;
                    most = std::max(most, abs(filled - bgr[c]));
                    opaqueMost = std::max(opaqueMost, abs(int(o[3*p + c]) - bgr[c]));
                }
                contrast += most;
                opaqueContrast += opaqueMost;
            }
        }
        return contrast/shown >= UNIFORM_FILL_CONTRAST_MIN && opaqueContrast/shown >= UNIFORM_FILL_CONTRAST_MIN;
    }

    // The info a comparer reads of an image (type, size, ratio, path, CRC).
    void TImageComparer::CopyInfo(TImageData *pTo, TImageDataPtr pFrom)
    {
        *static_cast<TImageInfo*>(pTo) = *pFrom;
        pTo->ratio = pFrom->ratio;
        pTo->valid = pFrom->valid;
        pTo->index = pFrom->index;
        pTo->defect = pFrom->defect;
        pTo->crc32c = pFrom->crc32c;
    }

    // An image's twin made of its over-black thumbnails. The hash stays the
    // image's, so two images showing the same pixels stay equal over black.
    void TImageComparer::MakeBlack(TImageData *pBlack, TImageDataPtr pImageData)
    {
        CopyInfo(pBlack, pImageData);
        TPixelData & to = *pBlack->data;
        const TPixelData & from = *pImageData->data;
        memcpy(to.main, from.mainBlack, to.size);
        memcpy(to.color, from.colorBlack, COLOR_DATA_SIZE);
        to.pixelHash = from.pixelHash;
        to.FillFast(m_pOptions->GetIgnoreWidthFrame());
        to.FillMoments();
        to.filled = true;
    }

    // An image with transparency laid over one colour, from its thumbnails
    // over white and black: over colour c a pixel is black + (white - black)
    // * c / 255, and the grey thumbnail takes c's grey.
    void TImageComparer::MakeFilled(TImageData *pFilled, TImageDataPtr pImageData, TImageDataPtr pBlack, const TUInt8 *bgr)
    {
        CopyInfo(pFilled, pImageData);
        TPixelData & to = *pFilled->data;
        const TPixelData & white = *pImageData->data;
        const TPixelData & black = *pBlack->data;
        const int gray = (29*bgr[0] + 150*bgr[1] + 77*bgr[2] + 128) >> 8;
        for(size_t i = 0; i < to.size; ++i)
            to.main[i] = TUInt8(black.main[i] + ((int(white.main[i]) - black.main[i])*gray + 127)/255);
        for(size_t i = 0; i < COLOR_DATA_SIZE; ++i)
            to.color[i] = TUInt8(black.color[i] + ((int(white.color[i]) - black.color[i])*bgr[i%3] + 127)/255);
        to.pixelHash = 0;
        to.FillFast(m_pOptions->GetIgnoreWidthFrame());
        to.FillMoments();
        to.filled = true;
    }

    // A plane's opaque pixels, from its values over white (w) and black (b)
    // in pixels of `channels` bytes: opaque where the uncovered share is at
    // most UNIFORM_FILL_COVERAGE_PERCENT, and there the colour over black
    // divided by the coverage, which takes out what little of the
    // background shows. Returns the grey variance of the opaque pixels.
    static double OpaquePlane(const TUInt8 *w, const TUInt8 *b, size_t pixels, size_t channels,
        std::vector<TUInt8> &value, std::vector<TUInt8> &opaque, size_t &count)
    {
        value.assign(pixels*channels, 0);
        opaque.assign(pixels, 0);
        count = 0;
        double sum = 0, square = 0;
        for(size_t p = 0; p < pixels; ++p)
        {
            int uncovered = 0;
            for(size_t c = 0; c < channels; ++c)
                uncovered += int(w[p*channels + c]) - b[p*channels + c];
            if(uncovered*100 > int(channels*0xFF*UNIFORM_FILL_COVERAGE_PERCENT))
                continue;
            const int coverage = int(channels*0xFF) - std::max(0, uncovered);
            double gray = 0;
            for(size_t c = 0; c < channels; ++c)
            {
                const int v = std::min(0xFF, (int(b[p*channels + c])*int(channels*0xFF) + coverage/2)/coverage);
                value[p*channels + c] = TUInt8(v);
                static const double GRAY[3] = { 29/256.0, 150/256.0, 77/256.0 };
                gray += channels == 3 ? GRAY[c]*v : v;
            }
            opaque[p] = 1;
            ++count;
            sum += gray;
            square += gray*gray;
        }
        if(count == 0)
            return 0;
        const double mean = sum/count;
        return square/count - mean*mean;
    }

    void TImageComparer::MakeOpaquePart(TOpaquePart &part, TImageDataPtr pImageData, TImageDataPtr pBlack)
    {
        const double deviation = Simd::Square(MASKED_DEVIATION_MIN);
        part.mainVaried = OpaquePlane(pImageData->data->main, pBlack->data->main, m_mainSize, 1,
            part.main, part.mainOpaque, part.mainCount) >= deviation;
        part.colorVaried = OpaquePlane(pImageData->data->color, pBlack->data->color,
            COLOR_IMAGE_SIZE*COLOR_IMAGE_SIZE, 3, part.color, part.colorOpaque, part.colorCount) >= deviation;
    }

    bool TImageComparer::MaskedArea(size_t compared, size_t pixels, size_t first, size_t second)
    {
        if(compared == 0 || compared*100 < pixels*MASKED_AREA_PERCENT)
            return false;
        if(first > 0 && second > 0 && compared*100 < std::min(first, second)*MASKED_OVERLAP_PERCENT)
            return false;
        return true;
    }

    bool TImageComparer::MaskedDifference(TImageDataPtr pFirst, const TOpaquePart *pFirstPart,
        TImageDataPtr pSecond, const TOpaquePart *pSecondPart, double *pDifference)
    {
        if((pFirstPart && !pFirstPart->mainVaried) || (pSecondPart && !pSecondPart->mainVaried))
            return false;
        const TUInt8 *a = pFirstPart ? pFirstPart->main.data() : pFirst->data->main;
        const TUInt8 *b = pSecondPart ? pSecondPart->main.data() : pSecond->data->main;
        const TUInt8 *aOpaque = pFirstPart ? pFirstPart->mainOpaque.data() : NULL;
        const TUInt8 *bOpaque = pSecondPart ? pSecondPart->mainOpaque.data() : NULL;
        const size_t firstCount = pFirstPart ? pFirstPart->mainCount : 0;
        const size_t secondCount = pSecondPart ? pSecondPart->mainCount : 0;
        // At most as many pixels as the smaller opaque part are compared:
        // a sum over the threshold for that many fails the pair at once.
        const double threshold = m_pOptions->compare.thresholdDifference*PIXEL_MAX_DIFFERENCE/DENOMINATOR;
        const size_t most = firstCount && secondCount ? std::min(firstCount, secondCount) : std::max(firstCount, secondCount);
        const double limit = threshold*threshold*most;
        uint64_t sum = 0;
        size_t compared = 0;
        for(size_t p = 0; p < m_mainSize; ++p)
        {
            if((aOpaque && !aOpaque[p]) || (bOpaque && !bOpaque[p]) || (m_pMask && m_pMask[p] != FRAME_MASK_INDEX))
                continue;
            const int d = int(a[p]) - int(b[p]);
            sum += d*d;
            ++compared;
            if(double(sum) > limit)
                return false;
        }
        if(!MaskedArea(compared, m_mainSize, firstCount, secondCount))
            return false;
        double difference = PixelDifference(pFirst, pSecond,
            sqrt(double(sum)/(Simd::Square(PIXEL_MAX_DIFFERENCE)*double(compared)))*100);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

	// Сравнение двух картинок
	bool TImageComparer::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
	{
		if(m_pOptions->compare.typeControl == TRUE && 
			pFirst->type != pSecond->type)
			return false;

		if(m_pOptions->compare.sizeControl == TRUE &&
			(pFirst->height != pSecond->height || 
			pFirst->width != pSecond->width))
			return false;

		if(m_pOptions->compare.ratioControl == TRUE)
		{
			if(Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
				return false;
		}

		if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
			return false;

		if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
			return false;

		uint64_t fastDifference = 0;
		SimdSquaredDifferenceSum(pFirst->data->fast, FAST_DATA_SIZE, pSecond->data->fast, FAST_DATA_SIZE, 
			FAST_DATA_SIZE, 1, &fastDifference);
		if(fastDifference > m_fastThreshold)
			return false;

        uint64_t mainDifference = 0;
        if(m_pOptions->advanced.ignoreFrameWidth > 0)
        {
            SimdSquaredDifferenceSumMasked(pFirst->data->main, m_mainSize, pSecond->data->main, m_mainSize, 
				m_pMask, m_mainSize, FRAME_MASK_INDEX, m_mainSize, 1, &mainDifference);
        }
        else
        {
			SimdSquaredDifferenceSum(pFirst->data->main, m_mainSize, pSecond->data->main, m_mainSize, 
				m_mainSize, 1, &mainDifference);
        }
        if(mainDifference > m_mainThreshold)
            return false;

        double difference = PixelDifference(pFirst, pSecond, sqrt(double(mainDifference)/m_maxDifference)*100);
        if (difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    //Common checks of an image pair before the difference calculation (type, size, ratio, paths).
    bool TImageComparer::PassControls(TImageDataPtr pFirst, TImageDataPtr pSecond)
    {
        if(m_pOptions->compare.typeControl == TRUE && 
            pFirst->type != pSecond->type)
            return false;

        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height || 
            pFirst->width != pSecond->width))
            return false;

        if(m_pOptions->compare.ratioControl == TRUE)
        {
            if(Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
                return false;
        }

        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;

        if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;

        return true;
    }

    //Absolute value of an int.
    static int AbsInt(int value)
    {
        return value < 0 ? -value : value;
    }

    //Squared difference of two images on the overlap area at shift (dx, dy): pFirst[y][x] ~ pSecond[y + dy][x + dx].
    static uint64_t ShiftedSquaredDifference(const TUInt8 *pFirst, const TUInt8 *pSecond, size_t side, 
        int dx, int dy, int x0, int y0, int width, int height)
    {
        uint64_t sum = 0, row = 0;
        for(int y = y0; y < y0 + height; ++y)
        {
            SimdSquaredDifferenceSum(pFirst + y*side + x0, side, pSecond + (y + dy)*side + x0 + dx, side, width, 1, &row);
            sum += row;
        }
        return sum;
    }

    //Search of a nonzero shift of the second reduced image relative to the first one.
    //Two-stage search on the reduced images: a strided global scan over the whole admissible range locates a rough minimum, then a dense window of one stride around it refines the shift to pixel precision. Both stages keep only candidates whose area-normalized squared difference passes the relaxed threshold and whose overlap covers at least a half of the image.
    //Returns false if no suitable nonzero shift is found.
    bool TImageComparer::FindShift(TImageDataPtr pFirst, TImageDataPtr pSecond, int &dx, int &dy)
    {
        const size_t side = m_pOptions->advanced.reducedImageSize;
        const int maxShift = int(side)/2;
        const int stride = std::max(2, int(side)/8);
        const uint64_t mainThreshold = uint64_t(SHIFT_COARSE_FACTOR)*m_mainThreshold;
        const size_t minArea = Simd::Square(side)/2;

        int bestDx = 0, bestDy = 0;
        uint64_t bestMain = uint64_t(-1);
        for(int pass = 0; pass < 2; ++pass)
        {
            const int centerDx = pass == 0 ? 0 : bestDx;
            const int centerDy = pass == 0 ? 0 : bestDy;
            const int border = pass == 0 ? maxShift : stride;
            const int step = pass == 0 ? stride : 1;
            uint64_t passBest = bestMain; //keep the previous stage result as the fallback
            int passDx = bestDx, passDy = bestDy;
            for(int sy = centerDy - border; sy <= centerDy + border; sy += step)
            {
                for(int sx = centerDx - border; sx <= centerDx + border; sx += step)
                {
                    if(sx == 0 && sy == 0)
                        continue;
                    if(AbsInt(sx) > maxShift || AbsInt(sy) > maxShift)
                        continue;
                    int x0 = std::max(0, -sx);
                    int y0 = std::max(0, -sy);
                    int width = int(side) - AbsInt(sx);
                    int height = int(side) - AbsInt(sy);
                    if(size_t(width)*size_t(height) < minArea)
                        continue;
                    uint64_t difference = ShiftedSquaredDifference(pFirst->data->main, pSecond->data->main, side, sx, sy, x0, y0, width, height);
                    if(difference*size_t(side)*size_t(side) > mainThreshold*size_t(width)*size_t(height))
                        continue;
                    if(difference < passBest)
                    {
                        passBest = difference;
                        passDx = sx;
                        passDy = sy;
                    }
                }
            }
            if(passBest == uint64_t(-1))
                return false;
            bestMain = passBest;
            bestDx = passDx;
            bestDy = passDy;
        }

        dx = bestDx;
        dy = bestDy;
        return true;
    }

    //Comparison of images with shift compensation: the shift minimizing the difference is found, and the difference is computed on the overlap area normalized by its area.
    bool TImageComparer::ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        int dx, dy;
        if(!FindShift(pFirst, pSecond, dx, dy))
            return false;

        const size_t side = m_pOptions->advanced.reducedImageSize;
        int frame = m_pOptions->GetIgnoreWidthFrame();

        //Overlap area in coordinates of the first image, taking the ignored frame into account.
        int x0 = std::max(frame, frame - dx);
        int y0 = std::max(frame, frame - dy);
        int x1 = std::min(int(side) - frame, int(side) - frame - dx);
        int y1 = std::min(int(side) - frame, int(side) - frame - dy);
        int width = x1 - x0, height = y1 - y0;
        if(width <= 0 || height <= 0)
            return false;

        uint64_t sum = 0, row = 0;
        for(int y = y0; y < y1; ++y)
        {
            SimdSquaredDifferenceSum(pFirst->data->main + y*side + x0, side,
                pSecond->data->main + (y + dy)*side + x0 + dx, side, width, 1, &row);
            sum += row;
        }

        double difference = PixelDifference(pFirst, pSecond,
            sqrt(double(sum)/(Simd::Square(PIXEL_MAX_DIFFERENCE)*double(width)*double(height)))*100);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        return true;
    }

    //Comparison of an image pair without shift and (if the option is enabled) with shift compensation.
    //When the option is enabled, the smaller of the two differences is chosen, so that the compensation improves the estimate even when the images match without any shift.
    bool TImageComparer::IsDuplPairAny(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        bool matched = IsDuplPair(pFirst, pSecond, pDifference);
        if(m_pOptions->compare.shiftedImage == TRUE &&
            m_pOptions->compare.checkOnEquality == TRUE &&
            PassControls(pFirst, pSecond))
        {
            double shiftedDifference;
            if(ShiftedDifference(pFirst, pSecond, &shiftedDifference))
            {
                if(pFirst->crc32c != pSecond->crc32c)
                    shiftedDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
                if(!matched || shiftedDifference < *pDifference)
                {
                    *pDifference = shiftedDifference;
                    matched = true;
                }
            }
        }
        return matched;
    }

    double TImageComparer::PixelDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double metric)
    {
        if (pFirst->data->pixelHash != 0 && pFirst->data->pixelHash == pSecond->data->pixelHash &&
            pFirst->width == pSecond->width && pFirst->height == pSecond->height)
            return 0;
        return std::max(metric, MIN_DIFFERENCE_OF_DIFFERENT_PIXELS);
    }
    //-------------------------------------------------------------------------
    TImageComparer_0D::TImageComparer_0D(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        m_sets.resize(1);
    }

    void TImageComparer_0D::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[0], pImageData);
    }

    void TImageComparer_0D::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithSet(m_sets[0], pOriginal, pTransformed, transform);
    }
    //-------------------------------------------------------------------------
    TImageComparer_1D::TImageComparer_1D(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        m_sets.resize(RANGE);
        m_halfCompareRange = (int)ceil(0.5 + double(RANGE)*m_pOptions->compare.thresholdDifference/DENOMINATOR);
    }

    void TImageComparer_1D::Add(TImageDataPtr pImageData)
    {
        if(m_asShown && pImageData->data->alpha)
            AddToSet(m_alphaSet, pImageData);
        else
            AddToSet(m_sets[GetIndex(pImageData)], pImageData);
    }

    void TImageComparer_1D::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        int index = GetIndex(pTransformed);
        int begin = std::max(0, index - m_halfCompareRange), end = std::min(index + m_halfCompareRange, RANGE);
        if(m_asShown && pTransformed->data->alpha)
            begin = 0, end = RANGE;
        for(int i = begin; i < end; ++i)
            CompareWithSet(m_sets[i], pOriginal, pTransformed, transform);
        CompareWithSet(m_alphaSet, pOriginal, pTransformed, transform);
    }

    int TImageComparer_1D::GetIndex(TImageDataPtr pImageData)
    {
        int sum = 8;
        for(int i = 0; i < FAST_DATA_SIZE; ++i)
            sum += pImageData->data->fast[i];
        return sum >> 4;
    }
    //-------------------------------------------------------------------------
    TImageComparer_3D::TImageComparer_3D(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        const int MAX_RANGES[] = {48, 48, 48, 48, 48, 48, 40, 32, 28, 24, 24};
        m_maxRange = MAX_RANGES[TUInt32(m_pOptions->compare.thresholdDifference)/D3_MAX_RANGES_STEP];

        m_shift.s = 0;
        m_shift.x = m_maxRange >> 2;
        m_shift.y = m_maxRange >> 2;

        m_range.s = m_maxRange;
        m_range.x = m_maxRange >> 1;
        m_range.y = m_maxRange >> 1;

        m_stride.s = m_range.x*m_range.y;
        m_stride.x = m_range.y;
        m_stride.y = 1;

        m_sets.resize(m_range.s*m_range.x*m_range.y);
        m_halfCompareRange = (int)ceil(0.5 + double(m_maxRange)*m_pOptions->compare.thresholdDifference/DENOMINATOR);
    }

    void TImageComparer_3D::Add(TImageDataPtr pImageData)
    {
        if(m_asShown && pImageData->data->alpha)
        {
            AddToSet(m_alphaSet, pImageData);
            return;
        }
        TIndex i;
        GetIndex(pImageData, i);
        AddToSet(m_sets[i.s*m_stride.s + i.x*m_stride.x + i.y*m_stride.y], pImageData);
    }

    void TImageComparer_3D::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithSet(m_alphaSet, pOriginal, pTransformed, transform);
        if(m_asShown && pTransformed->data->alpha)
        {
            for(size_t i = 0; i < m_sets.size(); ++i)
                CompareWithSet(m_sets[i], pOriginal, pTransformed, transform);
            return;
        }
        TIndex i, lo, hi;
        GetIndex(pTransformed, i);

        lo.s = std::max(0, i.s - m_halfCompareRange)*m_stride.s;
        lo.x = std::max(0, i.x - m_halfCompareRange)*m_stride.x;
        lo.y = std::max(0, i.y - m_halfCompareRange)*m_stride.y;

        hi.s = std::min(m_range.s, i.s + m_halfCompareRange)*m_stride.s;
        hi.x = std::min(m_range.x, i.x + m_halfCompareRange)*m_stride.x;
        hi.y = std::min(m_range.y, i.y + m_halfCompareRange)*m_stride.y;

        for(int s = lo.s; s < hi.s; s += m_stride.s)
        {
            for(int x = lo.x; x < hi.x; x += m_stride.x)
            {
                for(int y = lo.y; y < hi.y; y += m_stride.y)
                {
                    CompareWithSet(m_sets[s + x + y], pOriginal, pTransformed, transform);
                }
            }
        }
    }

    void TImageComparer_3D::GetIndex(TImageDataPtr pImageData, TIndex& index)
    {
        unsigned char *p = pImageData->data->fast;
        int s[2][2];
        s[0][0] = p[0x0] + p[0x1] + p[0x4] + p[0x5];
        s[0][1] = p[0x2] + p[0x3] + p[0x6] + p[0x7];
        s[1][0] = p[0x8] + p[0x9] + p[0xC] + p[0xD];
        s[1][1] = p[0xA] + p[0xB] + p[0xE] + p[0xF];

        index.s = (s[0][0] + s[0][1] + s[1][0] + s[1][1])*m_maxRange >> 12;
        index.x = (s[0][0] - s[0][1] + s[1][0] - s[1][1] + 0x7FF)*m_maxRange >> 12;
        index.y = (s[0][0] + s[0][1] - s[1][0] - s[1][1] + 0x7FF)*m_maxRange >> 12;

        index.s = std::max(0, std::min(m_range.s - 1, index.s - m_shift.s));
        index.x = std::max(0, std::min(m_range.x - 1, index.x - m_shift.x));
        index.y = std::max(0, std::min(m_range.y - 1, index.y - m_shift.y));
    }
	//-------------------------------------------------------------------------
    TImageComparer_SSIM::TImageComparer_SSIM(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
		//константы
		C1 = pow(0.01 * PIXEL_MAX_DIFFERENCE, 2);
        C2 = pow(0.03 * PIXEL_MAX_DIFFERENCE, 2);
        m_sets.resize(1);
    }

    void TImageComparer_SSIM::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[0], pImageData);
    }

    void TImageComparer_SSIM::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithSet(m_sets[0], pOriginal, pTransformed, transform);
    }

	// Сравнение двух картинок SSIM методом
    bool TImageComparer_SSIM::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        if(m_pOptions->compare.typeControl == TRUE && 
            pFirst->type != pSecond->type)
            return false;

        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height || 
            pFirst->width != pSecond->width))
            return false;

        if(m_pOptions->compare.ratioControl == TRUE)
        {
            if(Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
                return false;
        }

        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;

		if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;

        const size_t side = pFirst->data->side;
        uint64_t correlationSum = 0;
        SimdCorrelationSum(pFirst->data->main, side, pSecond->data->main, side, side, side, &correlationSum);

        double difference;
        // Sum(a*b) == Sum(a*a) == Sum(b*b) only for equal planes, since then
        // Sum((a-b)^2) is 0. The integer test makes equal planes exactly 0,
        // which floating point rounding (and /fp:fast) cannot promise.
        if (correlationSum == pFirst->data->sumSquare && correlationSum == pSecond->data->sumSquare)
            difference = 0;
        else
        {
            const double n = double(pFirst->data->size);
            const double average1 = double(pFirst->data->sum) / n;
            const double average2 = double(pSecond->data->sum) / n;
            const double variance1 = double(pFirst->data->sumSquare) / n - average1 * average1;
            const double variance2 = double(pSecond->data->sumSquare) / n - average2 * average2;
            const double covariance = double(correlationSum) / n - average1 * average2;
            const double ssim = (2 * average1 * average2 + C1) * (2 * covariance + C2) /
                ((average1 * average1 + average2 * average2 + C1) * (variance1 + variance2 + C2));
            difference = 100 * (1 - ssim);
            if (difference < 0)
                difference = 0;
        }
        difference = PixelDifference(pFirst, pSecond, difference);
		// если различие больше заданного, то не дубликаты
		if (difference > m_pOptions->compare.thresholdDifference)
			return false;

		*pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    // SSIM's global form, as IsDuplPair, over the pixels compared.
    bool TImageComparer_SSIM::MaskedDifference(TImageDataPtr pFirst, const TOpaquePart *pFirstPart,
        TImageDataPtr pSecond, const TOpaquePart *pSecondPart, double *pDifference)
    {
        if((pFirstPart && !pFirstPart->mainVaried) || (pSecondPart && !pSecondPart->mainVaried))
            return false;
        const TUInt8 *a = pFirstPart ? pFirstPart->main.data() : pFirst->data->main;
        const TUInt8 *b = pSecondPart ? pSecondPart->main.data() : pSecond->data->main;
        const TUInt8 *aOpaque = pFirstPart ? pFirstPart->mainOpaque.data() : NULL;
        const TUInt8 *bOpaque = pSecondPart ? pSecondPart->mainOpaque.data() : NULL;
        const size_t size = pFirst->data->size;
        uint64_t sum1 = 0, sum2 = 0, square1 = 0, square2 = 0, correlation = 0;
        size_t compared = 0;
        for(size_t p = 0; p < size; ++p)
        {
            if((aOpaque && !aOpaque[p]) || (bOpaque && !bOpaque[p]))
                continue;
            sum1 += a[p];
            sum2 += b[p];
            square1 += a[p]*a[p];
            square2 += b[p]*b[p];
            correlation += a[p]*b[p];
            ++compared;
        }
        if(!MaskedArea(compared, size, pFirstPart ? pFirstPart->mainCount : 0, pSecondPart ? pSecondPart->mainCount : 0))
            return false;
        double difference;
        // As in IsDuplPair: equal pixels give exactly 0.
        if(correlation == square1 && correlation == square2)
            difference = 0;
        else
        {
            const double n = double(compared);
            const double average1 = double(sum1)/n, average2 = double(sum2)/n;
            const double variance1 = double(square1)/n - average1*average1;
            const double variance2 = double(square2)/n - average2*average2;
            const double covariance = double(correlation)/n - average1*average2;
            const double ssim = (2*average1*average2 + C1)*(2*covariance + C2)/
                ((average1*average1 + average2*average2 + C1)*(variance1 + variance2 + C2));
            difference = std::max(0.0, 100*(1 - ssim));
        }
        difference = PixelDifference(pFirst, pSecond, difference);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

	// Comparison of two images by the SSIM method with shift compensation on the overlap area.
    bool TImageComparer_SSIM::ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        int dx, dy;
        if(!FindShift(pFirst, pSecond, dx, dy))
            return false;

        const size_t side = m_pOptions->advanced.reducedImageSize;
        int frame = m_pOptions->GetIgnoreWidthFrame();

        int x0 = std::max(frame, frame - dx);
        int y0 = std::max(frame, frame - dy);
        int x1 = std::min(int(side) - frame, int(side) - frame - dx);
        int y1 = std::min(int(side) - frame, int(side) - frame - dy);
        int width = x1 - x0, height = y1 - y0;
        if(width <= 0 || height <= 0)
            return false;
        float area = float(width*height);

        uint64_t sum1 = 0, sum2 = 0, squareSum1 = 0, squareSum2 = 0, correlationSum = 0, row = 0;
        for(int y = y0; y < y1; ++y)
        {
            const TUInt8 *pRow1 = pFirst->data->main + y*side + x0;
            const TUInt8 *pRow2 = pSecond->data->main + (y + dy)*side + x0 + dx;
            SimdValueSum(pRow1, side, width, 1, &row);       sum1 += row;
            SimdValueSum(pRow2, side, width, 1, &row);       sum2 += row;
            SimdSquareSum(pRow1, side, width, 1, &row);      squareSum1 += row;
            SimdSquareSum(pRow2, side, width, 1, &row);      squareSum2 += row;
            SimdCorrelationSum(pRow1, side, pRow2, side, width, 1, &row); correlationSum += row;
        }

        float average1 = float(sum1)/area;
        float average2 = float(sum2)/area;
        float varianceSquare1 = fabs(float(squareSum1)/area - average1*average1);
        float varianceSquare2 = fabs(float(squareSum2)/area - average2*average2);
        float sigmaOfBoth = float(correlationSum)/area - average1*average2;

        float res = (2*average1*average2 + C1)*(2*sigmaOfBoth + C2)/
            ((average1*average1 + average2*average2 + C1)*(varianceSquare1 + varianceSquare2 + C2));
        if(res > 2 || res < -2)
            return false;

        double difference = 100 - double(res)*100;
        if(difference < 0)
            difference = 0;
        difference = PixelDifference(pFirst, pSecond, difference);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;

        *pDifference = difference;
        return true;
    }
    //-------------------------------------------------------------------------
    TImageComparer_LocalColor::TImageComparer_LocalColor(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        Init(m_pOptions->compare.thresholdDifference);
    }

    TImageComparer_LocalColor::TImageComparer_LocalColor(TEngine *pEngine, double threshold)
        :TImageComparer(pEngine)
    {
        Init(threshold);
    }

    void TImageComparer_LocalColor::Init(double thresholdPercent)
    {
        m_sets.resize(1);
        m_threshold = thresholdPercent;
        const double threshold = thresholdPercent*double(PIXEL_MAX_DIFFERENCE)/DENOMINATOR;
        m_blockThreshold = uint64_t(floor(COLOR_BLOCK_SIZE*COLOR_BLOCK_SIZE*3*threshold*threshold));
        // A fast-data cell is the mean grey of a sixteenth of the image, a
        // whole number of blocks. Grey weighs B, G and R with weights whose
        // squares sum to 0.447, so a cell's grey difference is at most
        // sqrt(3*0.447) = 1.158 times the RMS colour difference of its worst
        // block; 3 levels cover the rounding in both thumbnails. Not used with
        // a frame, whose edge need not fall on a block edge.
        m_fastCellThreshold = m_pOptions->advanced.ignoreFrameWidth > 0 ? INT_MAX : int(ceil(1.158*threshold)) + 3;
        const size_t framePixels = (size_t)ceil(COLOR_IMAGE_SIZE*m_pOptions->advanced.ignoreFrameWidth/double(DENOMINATOR));
        m_frameBlocks = (framePixels + COLOR_BLOCK_SIZE - 1)/COLOR_BLOCK_SIZE;
    }

    void TImageComparer_LocalColor::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[0], pImageData);
    }

    void TImageComparer_LocalColor::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithSet(m_sets[0], pOriginal, pTransformed, transform);
    }

    bool TImageComparer_LocalColor::ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        return false;
    }

    bool TImageComparer_LocalColor::MaskedDifference(TImageDataPtr pFirst, const TOpaquePart *pFirstPart,
        TImageDataPtr pSecond, const TOpaquePart *pSecondPart, double *pDifference)
    {
        if((pFirstPart && !pFirstPart->colorVaried) || (pSecondPart && !pSecondPart->colorVaried))
            return false;
        const TUInt8 *a = pFirstPart ? pFirstPart->color.data() : pFirst->data->color;
        const TUInt8 *b = pSecondPart ? pSecondPart->color.data() : pSecond->data->color;
        const TUInt8 *aOpaque = pFirstPart ? pFirstPart->colorOpaque.data() : NULL;
        const TUInt8 *bOpaque = pSecondPart ? pSecondPart->colorOpaque.data() : NULL;
        const size_t blocks = COLOR_IMAGE_SIZE/COLOR_BLOCK_SIZE;
        const size_t blockPixels = COLOR_BLOCK_SIZE*COLOR_BLOCK_SIZE;
        uint64_t worst = 0;
        size_t compared = 0, measured = 0;
        for(size_t by = m_frameBlocks; by < blocks - m_frameBlocks; ++by)
        {
            for(size_t bx = m_frameBlocks; bx < blocks - m_frameBlocks; ++bx)
            {
                uint64_t sum = 0;
                size_t opaque = 0;
                for(size_t y = by*COLOR_BLOCK_SIZE; y < (by + 1)*COLOR_BLOCK_SIZE; ++y)
                {
                    for(size_t x = bx*COLOR_BLOCK_SIZE; x < (bx + 1)*COLOR_BLOCK_SIZE; ++x)
                    {
                        const size_t p = y*COLOR_IMAGE_SIZE + x;
                        if((aOpaque && !aOpaque[p]) || (bOpaque && !bOpaque[p]))
                            continue;
                        ++opaque;
                        for(size_t c = 0; c < 3; ++c)
                        {
                            const int d = int(a[3*p + c]) - int(b[3*p + c]);
                            sum += uint64_t(d*d);
                        }
                    }
                }
                compared += opaque;
                if(opaque*2 < blockPixels)
                    continue;
                // Scaled to a whole block, for the block threshold.
                const uint64_t scaled = sum*blockPixels/opaque;
                if(scaled > m_blockThreshold)
                    return false;
                worst = std::max(worst, scaled);
                ++measured;
            }
        }
        // A drawing of thin lines leaves every block mostly transparent:
        // nothing measured, nothing to judge it on.
        if(measured == 0 || !MaskedArea(compared, COLOR_IMAGE_SIZE*COLOR_IMAGE_SIZE,
            pFirstPart ? pFirstPart->colorCount : 0, pSecondPart ? pSecondPart->colorCount : 0))
            return false;
        const double rms = sqrt(double(worst)/(blockPixels*3));
        double difference = PixelDifference(pFirst, pSecond, rms*DENOMINATOR/PIXEL_MAX_DIFFERENCE);
        if(difference > m_threshold)
            return false;
        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    bool TImageComparer_LocalColor::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        const double localColor = LocalColorDifference(pFirst, pSecond);
        if(localColor < 0)
            return false;
        double difference = PixelDifference(pFirst, pSecond, localColor);
        if(difference > m_threshold)
            return false;

        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    bool TImageComparer_LocalColor::Comparable(TImageDataPtr pFirst, TImageDataPtr pSecond, bool ratio) const
    {
        if(m_pOptions->compare.typeControl == TRUE &&
            pFirst->type != pSecond->type)
            return false;

        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height ||
            pFirst->width != pSecond->width))
            return false;

        if(ratio && m_pOptions->compare.ratioControl == TRUE)
        {
            if(Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
                return false;
        }

        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;

        if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;

        return true;
    }

    double TImageComparer_LocalColor::LocalColorDifference(TImageDataPtr pFirst, TImageDataPtr pSecond) const
    {
        if(!Comparable(pFirst, pSecond))
            return -1;

        for(size_t i = 0; i < FAST_DATA_SIZE; ++i)
        {
            if(abs(int(pFirst->data->fast[i]) - int(pSecond->data->fast[i])) > m_fastCellThreshold)
                return -1;
        }

        const size_t blocks = COLOR_IMAGE_SIZE/COLOR_BLOCK_SIZE;
        const size_t stride = COLOR_IMAGE_SIZE*3;
        const size_t blockWidth = COLOR_BLOCK_SIZE*3;
        uint64_t worst = 0;
        for(size_t by = m_frameBlocks; by < blocks - m_frameBlocks; ++by)
        {
            for(size_t bx = m_frameBlocks; bx < blocks - m_frameBlocks; ++bx)
            {
                uint64_t sum = 0;
                for(size_t y = by*COLOR_BLOCK_SIZE; y < (by + 1)*COLOR_BLOCK_SIZE; ++y)
                {
                    const TUInt8 *a = pFirst->data->color + y*stride + bx*blockWidth;
                    const TUInt8 *b = pSecond->data->color + y*stride + bx*blockWidth;
                    for(size_t i = 0; i < blockWidth; ++i)
                    {
                        const int d = int(a[i]) - int(b[i]);
                        sum += uint64_t(d*d);
                    }
                }
                if(sum > m_blockThreshold)
                    return -1;
                worst = std::max(worst, sum);
            }
        }

        const double rms = sqrt(double(worst)/(COLOR_BLOCK_SIZE*COLOR_BLOCK_SIZE*3));
        return rms*DENOMINATOR/PIXEL_MAX_DIFFERENCE;
    }
    //-------------------------------------------------------------------------
    TImageComparer_Butteraugli::TImageComparer_Butteraugli(TEngine *pEngine)
        :TImageComparer_LocalColor(pEngine, BUTTERAUGLI_CANDIDATE_THRESHOLD),
        m_pStore(pEngine->ButteraugliStore()),
        m_pOriginal(NULL),
        m_transform(AD_TRANSFORM_TURN_0)
    {
    }

    void TImageComparer_Butteraugli::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        m_pOriginal = pOriginal;
        m_transform = transform;
        TImageComparer_LocalColor::Compare(pOriginal, pTransformed, transform);
    }

    double TImageComparer_Butteraugli::Score(TImageDataPtr pSecond)
    {
        return m_pStore->Score(m_pOriginal, pSecond, m_transform, m_background);
    }

    bool TImageComparer_Butteraugli::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        if(LocalColorDifference(pFirst, pSecond) < 0)
            return false;
        // Pixel-identical images need no score; PixelDifference gives them 0.
        double score = PixelDifference(pFirst, pSecond, 1);
        if(score > 0)
        {
            // pSecond may be a stand-in of thumbnails; the store scores the
            // image itself, over the background of this comparison.
            score = Score(m_pSecondShown);
            if(score < 0)
                return false;
        }
        double difference = PixelDifference(pFirst, pSecond, score);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;

        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    bool TImageComparer_Butteraugli::MaskedDifference(TImageDataPtr pFirst, const TOpaquePart *pFirstPart,
        TImageDataPtr pSecond, const TOpaquePart *pSecondPart, double *pDifference)
    {
        double candidate;
        if(!TImageComparer_LocalColor::MaskedDifference(pFirst, pFirstPart, pSecond, pSecondPart, &candidate))
            return false;
        // pSecond is the image of the sets itself here; the image being
        // compared is m_pOriginal, in its turn.
        double score = PixelDifference(pFirst, pSecond, 1);
        if(score > 0)
        {
            score = m_pStore->MaskedScore(m_pOriginal, pSecond, m_transform);
            if(score < 0)
                return false;
        }
        double difference = PixelDifference(pFirst, pSecond, score);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }
    //-------------------------------------------------------------------------
    TImageComparer_ButteraugliAligned::TImageComparer_ButteraugliAligned(TEngine *pEngine)
        :TImageComparer_Butteraugli(pEngine)
    {
        m_pStore->Join();
    }

    void TImageComparer_ButteraugliAligned::Add(TImageDataPtr pImageData)
    {
        TImageComparer_Butteraugli::Add(pImageData);
        m_pStore->Queue(pImageData);
        m_own.push_back(pImageData);
    }

    void TImageComparer_ButteraugliAligned::Finish()
    {
        if(!m_pStore->Gather())
            return;
        for(TImageDataPtr pImageData : m_own)
        {
            m_pStore->Candidates(pImageData, m_candidates);
            for(TImageDataPtr pOther : m_candidates)
            {
                double difference;
                if(pImageData->valid && pOther->valid)
                    continue;
                if(!m_pStore->Claim(pImageData, pOther))
                    continue;
                if(IsAlignedPair(pImageData, pOther, &difference))
                    m_pResult->AddDuplImagePair(pImageData, pOther, difference, AD_TRANSFORM_TURN_0);
            }
            m_pStore->Aligned();
        }
    }

    double TImageComparer_ButteraugliAligned::Score(TImageDataPtr pSecond)
    {
        const double score = TImageComparer_Butteraugli::Score(pSecond);
        if(score < ALIGN_PLAIN_SCORE_MIN || m_transform != AD_TRANSFORM_TURN_0)
            return score;
        const double aligned = m_pStore->AlignedScore(m_pOriginal, pSecond, m_background);
        return aligned >= 0 ? std::min(score, aligned) : score;
    }

    bool TImageComparer_ButteraugliAligned::IsAlignedPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        // Compare, on whichever thread owns the other image, judges the
        // pairs local colour lets through.
        if(!Comparable(pFirst, pSecond, false) || LocalColorDifference(pFirst, pSecond) >= 0)
            return false;

        // With transparency involved, over white and over black, the larger
        // score counting, as TImageComparer::OverBoth: a copy filled with
        // one colour can't be told from a crop's thumbnails here.
        TBackground background;
        background.kind = TBackground::AS_STORED;
        double score;
        if(m_asShown && (pFirst->data->alpha || pSecond->data->alpha))
        {
            background.kind = TBackground::WHITE;
            const double white = m_pStore->AlignedScore(pFirst, pSecond, background);
            background.kind = TBackground::BLACK;
            const double black = white < 0 ? -1 : m_pStore->AlignedScore(pFirst, pSecond, background);
            score = black < 0 ? -1 : std::max(white, black);
        }
        else
            score = m_pStore->AlignedScore(pFirst, pSecond, background);
        if(score < 0)
            return false;
        const double difference = PixelDifference(pFirst, pSecond, score);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;

        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }
    //-------------------------------------------------------------------------
	// Фабрика возврашает движок
    TImageComparer* CreateImageComparer(TEngine *pEngine)
    {
		if (pEngine->Options()->compare.algorithmComparing == AD_COMPARING_SQUARED_SUM)
		{
			adStatistic statistic;
			pEngine->Status()->Export(&statistic);
			if(statistic.searchedImageNumber < D0_SEARCHED_FILE_NUMBER_MAX)
			{
				return new TImageComparer_0D(pEngine);
			}
			else if(statistic.searchedImageNumber < D1_SEARCHED_FILE_NUMBER_MAX || 
				pEngine->Options()->compare.thresholdDifference > D3_THRESHOLD_DIFFERENCE_MAX)
			{
				return new TImageComparer_1D(pEngine);
			} 
			else
			{
				return new TImageComparer_3D(pEngine);
			}
		}
		else if (pEngine->Options()->compare.algorithmComparing == AD_COMPARING_LOCAL_COLOR)
			return new TImageComparer_LocalColor(pEngine);
		else if (pEngine->Options()->compare.algorithmComparing == AD_COMPARING_BUTTERAUGLI)
			return new TImageComparer_Butteraugli(pEngine);
		else if (pEngine->Options()->compare.algorithmComparing == AD_COMPARING_BUTTERAUGLI_ALIGNED)
			return new TImageComparer_ButteraugliAligned(pEngine);
		else
			return new TImageComparer_SSIM(pEngine);
    }
    //-------------------------------------------------------------------------
}
