/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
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
#ifndef __adButteraugli_h__
#define __adButteraugli_h__

#include <atomic>
#include <chrono>
#include <list>
#include <memory>
#include <condition_variable>
#include <mutex>
#include <unordered_set>
#include <unordered_map>

#include "adAlign.h"
#include "adConfig.h"
#include "adPixelData.h"
#include "adStrings.h"

namespace ad
{
    struct TImageData;
    struct TOptions;
    class TEngine;
    typedef TImageData* TImageDataPtr;
    //-------------------------------------------------------------------------
    // What the Butteraugli comparers of one search share: the images decoded
    // at the working size, and the scores of pairs, kept in the user folder
    // from one search to the next. The compare threads call Score at once.
    // The aligned search adds each image's keypoints and their index.
    class TButteraugliStore
    {
    public:
        TButteraugliStore(TEngine *pEngine, size_t imageCount);
        ~TButteraugliStore(); // saves the scores

        // Butteraugli's score for the pair, the first image turned as
        // TImageComparer::Accept turns its reduced images; negative when
        // either file can't be decoded. The same for (a, b, t) and
        // (b, a, inverse of t).
        double Score(TImageDataPtr pFirst, TImageDataPtr pSecond, adTransformType transform, const TBackground & background);

        // The same with transparent areas ignored (adCompareOptions::
        // ignoreTransparent): the two at the size of the one with fewer
        // pixels, each laid over the other, so that where one is
        // transparent both show the same, and where both are, white. Not
        // kept in the scores' file.
        double MaskedScore(TImageDataPtr pFirst, TImageDataPtr pSecond, adTransformType transform);

        // Whether this search wants every image's keypoints, which takes
        // decoding the images the image database would otherwise spare.
        bool NeedsKeypoints() const { return m_pIndex != NULL; }

        // The aligned search's level, chosen when the store is made, and
        // the memory and time behind the choice; all 0 in other searches.
        const adAlignedSearch & AlignedSearch() const { return m_alignedSearch; }
        // The aligning's progress so far, into the report's fields for it.
        void AlignedProgress(adAlignedSearch & report) const;

        // An image's keypoints, from its grey pixels at full size.
        void SetKeypoints(TImageDataPtr pImageData, const TView & gray);

        // The aligned search's candidates, in three steps, so that they don't
        // depend on the order images arrive in: each compare thread joins
        // (its comparer, when made) and queues its images for the keypoint
        // index as they come; when its queue is done, it waits in Gather
        // until every thread has come, and the last one builds the index in
        // path order; then each looks its own images up in the whole index
        // (Candidates) and scores a pair only if it claims it first, as
        // both images of a pair may find each other.
        void Join();
        void Queue(TImageDataPtr pImageData);
        // False when the search was stopped while waiting.
        bool Gather();
        void Candidates(TImageDataPtr pImageData, std::vector<TImageDataPtr> & candidates);
        bool Claim(TImageDataPtr pFirst, TImageDataPtr pSecond);
        // An image aligned with all its candidates, for the progress.
        void Aligned() { ++m_alignedImages; }

        // Butteraugli's score for what the two images show in common, each
        // laid over the other; negative when they don't align, share too
        // little, or differ too much there for a score to be worth its time.
        double AlignedScore(TImageDataPtr pFirst, TImageDataPtr pSecond, const TBackground & background);

    private:
        // B, G, R bytes, the longest side at most the working size. An image
        // with transparency, when it is shown, is kept laid over white in bgr
        // and over black in bgrBlack; any other background is a blend of the
        // two (Shown).
        struct TWorkImage
        {
            std::once_flag decoded;
            std::unique_ptr<TView> bgr; // NULL when the file didn't decode
            std::unique_ptr<TView> bgrBlack; // NULL without transparency
            bool counted = false; // its bytes are in m_imageBytes
            size_t Bytes() const;
        };
        typedef std::shared_ptr<TWorkImage> TWorkImagePtr;
        struct TCached
        {
            TWorkImagePtr image;
            std::list<TImageDataPtr>::iterator use;
        };

        // A pair's identity on disk: both files' content and size, and what
        // else the score depends on. No padding: written to the file as it is.
        struct TKey
        {
            TUInt64 firstSize, secondSize;
            TUInt32 firstCrc, secondCrc;
            TInt32 transform, workingSize, frame, reserved;
            bool operator==(const TKey & key) const;
        };
        struct TKeyHash
        {
            size_t operator()(const TKey & key) const;
        };

        TWorkImagePtr Image(TImageDataPtr pImageData);
        static const TView & Shown(const TWorkImage & image, const TBackground & background, TView & blend);
        TKey Key(TImageDataPtr pFirst, TImageDataPtr pSecond, adTransformType transform, TInt32 version, const TBackground & background) const;
        static size_t CacheBytes(const TOptions * pOptions);
        void Decode(TImageDataPtr pImageData, TWorkImage & image) const;
        std::unique_ptr<TView> ToWorkImage(const TView & view) const;
        double Compute(const TView & first, const TView & second, adTransformType transform) const;
        double ComputeAligned(const TView & first, const TView & second, const TAffine & transform) const;
        std::shared_ptr<const TKeypoints> Keypoints(TImageDataPtr pImageData);
        // The setting's level, or for Auto the highest whose keypoints for
        // so many images fit in the memory free now, less a reserve and
        // the decoded images' cache, and whose search fits in the time
        // limit; the lowest when none does.
        void ChooseLevel(size_t imageCount);
        // The whole search's estimated time at a level: every pair's
        // keypoints matched, at the pace measured on this machine as the
        // search starts, and each image's own work.
        double LevelSeconds(const TAlignLevel & level, size_t imageCount, size_t threads, double pairSeconds) const;
        void Load();
        void Save() const;
        // A pair's key for the pairs without an alignment: its score's key
        // and the level's keypoint settings, hashed.
        uint64_t FailedKey(const TKey & key) const;
        bool Failed(uint64_t key);
        void AddFailed(uint64_t key);
        size_t FailedBytes() const; // what the kept pairs take during a search
        void LoadFailed();
        void SaveFailed();

        const TOptions *m_pOptions;
        TString m_path;
        std::mutex m_mutex;
        std::unordered_map<TImageDataPtr, TCached> m_images;
        std::list<TImageDataPtr> m_uses; // the most recently used first
        size_t m_imageBytes;
        const size_t m_cacheBytes;
        std::unordered_map<TKey, double, TKeyHash> m_scores;
        bool m_changed;
        // The pairs without an alignment as loaded, sorted, and read only
        // during the search; a bit per entry for those looked up; the new
        // ones not yet written to the chunk file beside m_failedPath.
        TString m_failedPath;
        std::vector<uint64_t> m_failed;
        std::vector<uint64_t> m_failedUsed;
        std::vector<uint64_t> m_failedNew;
        size_t m_failedSpilled;

        std::mutex m_keypointMutex;
        std::unordered_map<TImageDataPtr, std::shared_ptr<const TKeypoints>> m_keypoints;
        TEngine *m_pEngine;
        adAlignedSearch m_alignedSearch;
        const TAlignLevel *m_pLevel; // NULL but in the aligned search
        std::mutex m_indexMutex;
        std::condition_variable m_gathered;
        size_t m_participants, m_arrived;
        bool m_indexBuilt;
        std::unique_ptr<TKeypointIndex> m_pIndex; // NULL but in the aligned search
        std::vector<TImageDataPtr> m_indexed; // by the index's image numbers, in path order once built
        std::unordered_map<TImageDataPtr, uint32_t> m_number; // the index's number of each image
        std::unordered_set<uint64_t> m_claimed; // pairs of index numbers, the smaller first
        std::atomic<uint64_t> m_alignedImages; // aligned with all their candidates
        std::atomic<long long> m_alignStart; // steady_clock ticks when the index was built; 0 before
    };
    //-------------------------------------------------------------------------
}
#endif//__adButteraugli_h__
