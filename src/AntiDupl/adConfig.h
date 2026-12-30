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
#ifndef __adConfig_h__
#define __adConfig_h__

#include "AntiDupl.h"

#include <windows.h>
#include <tchar.h>
#include <math.h>
#include <memory.h>

#include <vector>
#include <map>
#include <set>
#include <list>
#include <queue>
#include <string>
#include <sstream>
#include <iostream>
#include <exception>
#include <algorithm>
#include <limits>

//#define AD_PERFORMANCE_TEST_ENABLE
//#define AD_LOGGER_ENABLE
//#define AD_DUMP_ENABLE
#define AD_TURBO_JPEG_ENABLE

#include "adSimd.h"

namespace ad
{
    //-------------------------------------------------------------------------

    typedef adInt8 TInt8;
    typedef adInt16 TInt16;
    typedef adInt32 TInt32;
    typedef adInt64 TInt64;

    typedef adUInt8 TUInt8;
    typedef adUInt16 TUInt16;
    typedef adUInt32 TUInt32;
    typedef adUInt64 TUInt64;

    typedef adChar TChar;
    typedef adSize TSize;

    typedef adStateType TStateType;
    typedef adImageType TImageType;
    typedef adResultType TResultType;
    typedef adDefectType TDefectType;
    typedef adTransformType TTransformType;
    typedef adHintType THintType; 
    typedef adSortType TSortType;
    typedef adThreadType TThreadType;

	typedef std::basic_stringstream<adChar, std::char_traits<adChar>, std::allocator<adChar> > TStringStream;

    typedef Simd::View<Simd::Allocator> TView;
	typedef Simd::Point<ptrdiff_t> TPoint;

    //-------------------------------------------------------------------------

    const TUInt32 DENOMINATOR = 100;
    const TUInt32 PIXEL_MAX_DIFFERENCE = 0xFF;
    const TUInt32 FAST_IMAGE_SIZE = 4;
    const size_t FAST_DATA_SIZE = FAST_IMAGE_SIZE*FAST_IMAGE_SIZE;
    const int SHIFT_COARSE_FACTOR = 6;               //admissible threshold excess at the coarse stage of the shift compensation search
    const TUInt8 JPEG_FILE_MARKER = 0xFF;
    const TUInt8 JPEG_FILE_MARKER_END = 0xD9;
    const TInt32 RATIO_THRESHOLD_DIFFERENCE = 1;
    const TUInt32 AUTO_DELETE_DIFFERENCE_FACTOR = 2;
    const TUInt32 AUTO_DELETE_DIFFERENCE_MAX = TUInt32(DENOMINATOR*0.050);
    const double ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32 = 0.000001;
    // The least difference of images whose decoded pixels differ: their
    // reduced images can be equal, which would give 0.
    const double MIN_DIFFERENCE_OF_DIFFERENT_PIXELS = 0.0001;
    // Two names of one file: below every real difference, so the pair sorts
    // first. The program shows it as HL (DifferenceFormat).
    const double HARD_LINK_DIFFERENCE = -1;
    const TUInt32 D0_SEARCHED_FILE_NUMBER_MAX = 1000;
    const TUInt32 D1_SEARCHED_FILE_NUMBER_MAX = 10000;
    const TUInt32 D3_THRESHOLD_DIFFERENCE_MAX = TUInt32(DENOMINATOR*0.100);
    const TUInt32 D3_MAX_RANGES_STEP = TUInt32(DENOMINATOR*0.010);
    const TUInt32 INITIAL_REDUCED_IMAGE_SIZE = 256;
    const TUInt32 REDUCED_IMAGE_SIZE_MIN = 16;
    // The colour thumbnail the local colour comparer reads: COLOR_IMAGE_SIZE
    // square, B, G, R bytes, compared in COLOR_BLOCK_SIZE square blocks.
    const size_t COLOR_IMAGE_SIZE = 64;
    const size_t COLOR_BLOCK_SIZE = 4;
    const size_t COLOR_DATA_SIZE = COLOR_IMAGE_SIZE*COLOR_IMAGE_SIZE*3;
    // Butteraugli scores only the pairs whose local colour difference is
    // within this many percent: the settings study's pairs up to a score of
    // 15 at 512 px all were within 5.21 %.
    const double BUTTERAUGLI_CANDIDATE_THRESHOLD = 10.0;
    const TInt32 BUTTERAUGLI_SIZE_DEFAULT = 768;
    const TInt32 BUTTERAUGLI_SIZE_MIN = 128;
    const TInt32 BUTTERAUGLI_SIZE_MAX = 2048;
    // The brightness of white, in nits, Butteraugli judges a pair as seen at.
    // At libjxl's default, 80 (sRGB's reference), the eye it models hardly
    // tells near-black shades apart, so two different dark pictures score
    // like copies of one. At 400, a bright monitor, copies and other pictures
    // separate well on pairs judged by hand, dark ones included.
    const float BUTTERAUGLI_INTENSITY_TARGET = 400.0f;
    // Images decoded at the working size are kept during a search, up to
    // ButteraugliCachePercent of the memory free when it starts and, when
    // ButteraugliCacheSize isn't 0, at most that many MB: an image compared
    // with many others is decoded once while they fit.
    const TInt32 BUTTERAUGLI_CACHE_SIZE_DEFAULT = 0; // no limit in MB
    // The share of the free physical memory at the search's start the
    // images may take, in percent (the advanced option
    // ButteraugliCachePercent).
    const TInt32 BUTTERAUGLI_CACHE_PERCENT_DEFAULT = 50;
    const TInt32 BUTTERAUGLI_CACHE_PERCENT_MIN = 1;
    const TInt32 BUTTERAUGLI_CACHE_PERCENT_MAX = 90;
    // When Windows doesn't say how much memory is free.
    const TInt32 BUTTERAUGLI_CACHE_SIZE_DEFAULT_FALLBACK = 512;
    // Whatever the limits, the images give way while the free physical
    // memory is under the smaller of these: others need it more.
    const TUInt64 BUTTERAUGLI_FREE_MEMORY_MIN = TUInt64(1) << 30;
    const TUInt64 BUTTERAUGLI_FREE_MEMORY_SHARE = 10; // percent of all
    const TInt32 BUTTERAUGLI_CACHE_SIZE_MIN = 0;
    const TInt32 BUTTERAUGLI_CACHE_SIZE_MAX = 99999;
    // Part of the stored scores' key: a change to how a score is computed
    // (the working images, the metric) makes the stored ones stale.
    const TUInt32 BUTTERAUGLI_SCORE_VERSION = 3;
    // The aligned search (adAlign.h), at one of these levels: keypoints are
    // found on a grey copy of about area pixels, whatever the shape (a long
    // strip keeps a width to find corners in, which a limit on the longest
    // side wouldn't leave), up to keypointsMax of them on a pyramid of
    // pyramidLevels scales. A higher level finds smaller crops: a crop
    // covers more pixels of a larger copy, and so more keypoints. Every
    // image's keypoints stay in memory for the whole search, so each level
    // takes more of it per image; matching a pair takes time with the
    // square of the keypoints; the setting's Auto picks the highest that
    // fits both (TButteraugliStore::ChooseLevel). A larger copy of the
    // original is further in scale from a small crop file, which more
    // scales cover. imageSeconds is one image's own work besides matching
    // (decoding, keypoints, comparing what its plain score lets through),
    // in seconds of one thread, for the estimate.
    struct TAlignLevel
    {
        size_t area, keypointsMax, pyramidLevels;
        double imageSeconds;
    };
    // Each level's matching takes four times the one before. On 3 million
    // pixels with fewer than 4000 keypoints, a small file's crop of a
    // large one was missed; at the 1.5 million below, nothing was.
    // imageSeconds as measured on a 24-thread machine (an i9-12900KF),
    // the whole search's time less the aligning's, times the threads, per
    // image of an artist's folder of web pictures.
    const TAlignLevel ALIGN_LEVELS[] = {
        { 1536*1024, 1000, 13, 0.45 },
        { 1536*1024, 2000, 13, 0.5 },
        { 2048*1536, 4000, 16, 0.55 },
        { 2048*1536, 8000, 16, 0.6 },
    };
    const size_t ALIGN_LEVEL_COUNT = sizeof(ALIGN_LEVELS) / sizeof(ALIGN_LEVELS[0]);
    // The aligned search's time limit by default, in minutes.
    const TInt32 ALIGN_TIME_LIMIT_MINUTES = 15;
    // Aligned scores are kept by their level's place in ALIGN_LEVELS: a
    // change to a level's values takes a new ALIGNED_SCORE_VERSION.
    // What else the search holds per image beside its keypoints: the
    // keypoints' own structure and the maps that find them.
    const size_t ALIGN_IMAGE_OVERHEAD_BYTES = 320;
    // Auto leaves this much of the memory free at the search's start to
    // everything else, whichever is more: some programs fail rather than
    // wait once Windows starts moving memory to the page file.
    const size_t ALIGN_MEMORY_RESERVE_BYTES = size_t(1) << 30;
    const double ALIGN_MEMORY_RESERVE_SHARE = 0.1; // of all the memory
    // The decoded images' cache takes a share of the memory free, but gives
    // it back when memory runs low (TButteraugliStore's MemoryLow): Auto
    // leaves it no more than this, and the keypoints the rest. Counted
    // whole, its default half of the memory free would leave the keypoints
    // too little.
    const size_t ALIGN_CACHE_FLOOR_BYTES = size_t(512) << 20;
    // Hits an image needs in the keypoint index, and the images a key may
    // hold before it says too little. A key that fills up stops counting, so
    // more entries find the crops of a picture a folder has many copies of,
    // and pass more unrelated pairs on to be aligned: fewer than 255 lost a
    // crop beside many sketches of one series.
    const size_t ALIGN_INDEX_HITS_MIN = 16;
    const size_t ALIGN_INDEX_KEY_ENTRIES_MAX = 255;
    // A pair local colour lets through scores under this without needing
    // alignment: what alignment gains is worth a second score only above it.
    const double ALIGN_PLAIN_SCORE_MIN = 7.5;
    // Pairs share at least this share of the smaller image...
    const double ALIGN_OVERLAP_MIN = 0.5;
    // ...and a box at least this wide and high at the working size.
    const size_t ALIGN_BOX_SIDE_MIN = 32;
    // Above this scale the larger image is area-reduced before it is warped:
    // bicubic sampling alone aliases as it shrinks.
    const double ALIGN_REDUCE_SCALE = 1.02;
    // Part of an aligned score's key, as BUTTERAUGLI_SCORE_VERSION is of all.
    const TInt32 ALIGNED_SCORE_VERSION = 3;
    // The pairs the aligned search finds no alignment for at a level are
    // kept, 8 bytes each, so that a search of the same files skips them:
    // nearly every pair is one, and matching them is most of the search.
    // New ones go to disk in chunks of this many as the search runs, so
    // that they don't hold memory the keypoints need...
    const size_t ALIGN_FAILED_CHUNK = size_t(8) << 20;
    // ...and past this many in all, only those the last search looked up
    // or added stay, which drops the pairs of files changed, gone or not
    // searched since.
    const size_t ALIGN_FAILED_MAX = size_t(128) << 20;
    // Transparency shown: when could an opaque image be a copy of one with
    // transparency, its transparent area filled with one colour
    // (TImageComparer::UniformFill). Pixels of the colour thumbnail count as
    // transparent below UNIFORM_FILL_COVERAGE_PERCENT coverage and as opaque
    // above 100 minus it. The transparent ones must make
    // UNIFORM_FILL_AREA_PERCENT of the thumbnail at least, and so must the
    // visible ones: the opaque pixels, or, where those are too few (thin
    // lines, a picture transparent all over), all that are not transparent.
    // The opaque image under the transparent pixels may deviate from its mean
    // colour by UNIFORM_FILL_DEVIATION_MAX levels (RMS, each of B, G, R), and
    // the visible pixels, of the transparent image laid over that colour and
    // of the opaque one at the same places, must differ from it by
    // UNIFORM_FILL_CONTRAST_MIN levels on average. A 4x4 cell of the opaque
    // image may differ by UNIFORM_FILL_FAST_DIFFERENCE_MAX levels from the
    // other laid over the best grey, a loose look before the colour thumbnail.
    const size_t UNIFORM_FILL_COVERAGE_PERCENT = 5;
    const size_t UNIFORM_FILL_AREA_PERCENT = 2;
    const double UNIFORM_FILL_DEVIATION_MAX = 12;
    const double UNIFORM_FILL_CONTRAST_MIN = 16;
    const double UNIFORM_FILL_FAST_DIFFERENCE_MAX = 48;
    // Transparent areas ignored (TImageComparer::MaskedDifference): a pair
    // is compared only where each image with transparency is opaque (above
    // 100 minus UNIFORM_FILL_COVERAGE_PERCENT coverage). Those pixels must
    // make MASKED_AREA_PERCENT of the thumbnail and, when both images have
    // transparency, MASKED_OVERLAP_PERCENT of the smaller opaque part, or two
    // drawings in different places would compare on a few pixels. The
    // opaque part of each image with transparency must vary by
    // MASKED_DEVIATION_MIN grey levels (RMS), or a drawing in one colour
    // would match any picture showing that colour where the drawing is.
    const size_t MASKED_AREA_PERCENT = 2;
    const size_t MASKED_OVERLAP_PERCENT = 50;
    const double MASKED_DEVIATION_MIN = 16;
    const TUInt32 COLLECT_THREAD_QUEUE_SIZE_MAX = 16;
    const TUInt32 DEAFAULT_THREAD_SLEEP_INTERVAL = 10;
    const TUInt32 LARGE_IMAGE_COLLECTION_SIZE_MIN = 100000;

	const size_t IMAGE_DATA_FILE_SIZE_MAX = 0x10000;
	// Version 5: images decoded by TurboJPEG had red and blue swapped before,
	// so their cached pixel data, blockiness and blurring are recomputed.
	// Version 6: the image database stores a hash of the decoded pixels;
	// images from an older database are decoded again for it.
	// Version 7: the reduced image is area-averaged instead of bilinear, and
	// the database stores a colour thumbnail; older records are decoded again.
	// Version 8: each record says whether its thumbnails show transparency
	// (TPixelData::asShown) and, for an image with transparent pixels, holds
	// a second set over black; older records of formats that can hold
	// transparency are decoded again.
	// Version 9: the pixel hash of a file of several frames (an animation, a
	// TIFF of several pages) covers every frame and the timing; older
	// records of the formats that can hold several are decoded again.
	const TUInt32 FILE_VERSION = 9;
	const size_t SIZE_CHECK_LIMIT = 2147483646; //string.max_size()

	const size_t BLOCKINESS_SIZE = 8;
	const static size_t HISTOGRAM_SIZE = 256;

    //-------------------------------------------------------------------------
}

#endif/*__adConfig_h__*/
