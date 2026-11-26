// Portable contour matcher: public API is CContourMatchVM.h.
// Keep native arithmetic, context offsets and call order unchanged.
// Source provenance and validation are recorded in AlgorithmSource.json.
// This file intentionally contains the recovered C++ support implementation and
// the public OpenCV adapter in one translation unit for easy project copying.
// Numerical core: MVD_Algorithm.dll SHA-256
// 49c413f1a40ce5d929811d5dad63933afa7ff387369dc1acb307788bac979095.
// Restored signed-index tables: VA 0x181f406a0..0x181f508a0 and
// 0x181fa10a0..0x181fc90e0; numerical instructions remain unchanged.
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include "CContourMatchVM.h"
#include <windows.h>
#include <intrin.h>
#include <opencv2/imgproc.hpp>
#include <algorithm>
#include <array>
#include <cmath>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <ctime>
#include <mutex>
#include <stdexcept>
#include <vector>

// ============================================================================
// Internal native ABI (private to this implementation)
// ============================================================================

// Actual normal-public caller views observed at the original numerical entry.
// These are numerical descriptors, not vendor handles or authorization state.
namespace RecoveredContourPatMatch
{
struct ImageDescriptor
{
    std::uint32_t format, width, height, stride[4], reserved;
    void *planes[4];
};
static_assert(sizeof(ImageDescriptor) == 64 && offsetof(ImageDescriptor, planes) == 32);
struct TrainInput
{
    const ImageDescriptor *image;
    const ImageDescriptor *mask;
    float fixedX, fixedY;
    std::int32_t roiX, roiY, roiWidth, roiHeight;
};
static_assert(sizeof(TrainInput) == 40);
struct TrainOutput
{
    void *model;
    std::uint64_t modelBytes;
    void *auxiliary;
};
static_assert(sizeof(TrainOutput) == 24);
struct MatchInput
{
    const ImageDescriptor *image;
    std::int32_t roiX, roiY, roiWidth, roiHeight;
    const void *model;
    std::uint32_t useMask, reserved0;
    const ImageDescriptor *mask;
    std::uint32_t modelCount, reserved1;
};
static_assert(sizeof(MatchInput) == 56);
struct MatchOutput
{
    void *records92;
    void *outlines;
    std::int32_t count, reserved;
};
static_assert(sizeof(MatchOutput) == 24);
// Independently compiled numerical entry ABI used by owned Pattern/Tool code.
using TrainEntry = unsigned(__fastcall *)(const TrainInput *, std::uint64_t, TrainOutput *, std::uint64_t,
                                          void *numericContext);
using MatchEntry = unsigned(__fastcall *)(const MatchInput *, std::uint64_t, MatchOutput *, std::uint64_t,
                                          void *numericContext);
} // namespace RecoveredContourPatMatch

namespace RecoveredContourPatMatch
{
// Only the numeric sizing fields used by 180b54940. No authorization object or
// opaque original worker context is represented by this structure.
struct MemoryPlanInput
{
    std::int32_t width, height, regionWidth, regionHeight;
    std::uint32_t capabilities;
    std::int32_t secondaryWidth, secondaryHeight, secondaryMode, threadCount;
    bool sharedWorker;
};
struct MemoryDescriptor
{
    std::uint64_t bytes;
    std::uint32_t alignment, reserved0;
    std::uint32_t role, reserved1;
    void *allocation;
    void *aligned;
    std::uint32_t ownership;
    unsigned char reserved[76];
};
static_assert(sizeof(MemoryDescriptor) == 120);
std::uint32_t QueryContourMemory(const MemoryPlanInput &, MemoryDescriptor (&)[8]);
} // namespace RecoveredContourPatMatch

namespace RecoveredContourPatMatch
{
struct TrainNumericOptions
{
    int maskModel = 0, pyramidInput = 0, scaleFlag = 1, scaleLevel = 5, returnLevel = 1;
    int thresholdFlag = 1, threshold = 15, includeImage = 1, weightMask = 0, chain = 1, minChain = 4;
};
struct MatchNumericOptions
{
    int minScore = 50, maxMatches = 1, polarity = 1, angleStart = -180, angleEnd = 180;
    int scaleStart = 100, scaleEnd = 100, spotter = 0, overlap = 40;
    int xStart = 100, xEnd = 100, yStart = 100, yEnd = 100, extent = 0;
    int roughFlag = 0, roughScore = 50, sort = 2, timeout = 0;
    int thresholdFlag = 0, threshold = 40, importantScore = 50, skewStart = 0, skewEnd = 0;
    int modelOverlap = 40;
};
// The caller owns queried Common allocations. This initializes numerical fields
// only, leaving the original opaque Core/authorization prefix out of the design.
void InitializeContourNumericContext(void *, const MemoryPlanInput &, void *working);
void ApplyContourTrainOptions(void *, const TrainNumericOptions &);
void ApplyContourMatchOptions(void *, const MatchNumericOptions &);
} // namespace RecoveredContourPatMatch
namespace RecoveredContourPatMatch
{
// Only source-owned numerical buffers are accepted. The previous pointer is
// retained by the caller until relocation completes; no vendor context or
// authorization prefix is imported. Worker ownership remains with the caller.
void ReinitializeContourNumericContext(void *destination, const MemoryPlanInput &, void *working,
                                       const void *previous, void *sharedWorker);
} // namespace RecoveredContourPatMatch
namespace RecoveredContourPatMatch
{
unsigned ReadContourSIMDFeature();
unsigned ReadContourAVXFeature();
unsigned ConfigureContourCpu(void *);
} // namespace RecoveredContourPatMatch

namespace RecoveredContourPatMatch
{
struct BackendEntries
{
    unsigned (*allocate)(void *, int) = nullptr;
    unsigned (*release)(void *, int) = nullptr;
    unsigned (*bind)(void *) = nullptr;
    unsigned (*initializeWorkers)(unsigned, void *, int, int, void **) = nullptr;
    unsigned (*destroyWorkers)(void *) = nullptr;
    TrainEntry train = nullptr;
    MatchEntry match = nullptr;
};
// The caller serializes borrowing, exactly as the ordinary public controls do.
// This is source-owned worker storage, not a vendor handle or copied pool.
class SharedWorkers
{
  public:
    explicit SharedWorkers(const BackendEntries &entries) : entries_(entries) {}
    ~SharedWorkers();
    SharedWorkers(const SharedWorkers &) = delete;
    SharedWorkers &operator=(const SharedWorkers &) = delete;
    unsigned Ensure(unsigned requested);
    void *Pool() const
    {
        return pool_;
    }
    unsigned Count() const
    {
        return count_;
    }

  private:
    BackendEntries entries_;
    void *storage_ = nullptr;
    void *pool_ = nullptr;
    unsigned count_ = 0;
};
class NumericBackend
{
  public:
    NumericBackend(const BackendEntries &, SharedWorkers &, unsigned capabilities);
    ~NumericBackend();
    NumericBackend(const NumericBackend &) = delete;
    NumericBackend &operator=(const NumericBackend &) = delete;
    unsigned InitializeDefault();
    unsigned Begin(MemoryPlanInput);
    unsigned Finish();
    void *Context() const
    {
        return memory_[0].aligned;
    }
    const MemoryDescriptor *Memory() const
    {
        return memory_.data();
    }
    void Apply(const TrainNumericOptions &);
    void Apply(const MatchNumericOptions &);
    // A native result may reference the retained model descriptor. The public
    // Pattern copies it before another Train or ReleaseAlgorithmCache.
    unsigned Train(const TrainInput &, TrainOutput &);
    unsigned Match(const MatchInput &, MatchOutput &);

  private:
    unsigned ReleaseByRole(std::array<MemoryDescriptor, 8> &, unsigned mask);
    BackendEntries entries_;
    SharedWorkers &workers_;
    unsigned capabilities_;
    std::array<MemoryDescriptor, 8> memory_{};
    bool initialized_ = false;
};
} // namespace RecoveredContourPatMatch

namespace RecoveredContourPatMatch
{
const BackendEntries &OwnedBackendEntries();
unsigned OwnedModelMetadata(const void *, std::uint64_t, void *, std::uint64_t);
unsigned OwnedModelOutlines(const void *, std::uint64_t, void *, std::uint64_t);
unsigned OwnedMatchOutlines(const void *, std::uint64_t, void *, std::uint64_t, void *);
} // namespace RecoveredContourPatMatch

// ============================================================================
// 1. Scratch-memory sizing (native integer arithmetic preserved)
// ============================================================================

namespace RecoveredContourPatMatch
{
namespace
{
using ByteCount = std::uint64_t;
ByteCount Align128(ByteCount x)
{
    return (x + 127) & ~ByteCount(127);
}
// Native IMUL writes a DWORD before MOVSXD. Preserve that order explicitly.
std::int64_t MultiplyInt32(std::int32_t x, std::int32_t y)
{
    return std::int32_t(std::uint32_t(x) * std::uint32_t(y));
}
ByteCount ImageArea(std::int32_t w, std::int32_t h)
{
    return ByteCount(MultiplyInt32(w, h));
}
ByteCount AxisScratchBytes(std::int32_t w, std::int32_t h)
{
    return Align128(std::int64_t(std::int32_t(std::uint32_t(w) * 2)) * 4) +
           Align128(std::int64_t(std::int32_t(std::uint32_t(h) * 2)) * 4);
}
// 180cba3b0: numeric-only edge scratch query. The second argument is unused.
ByteCount EdgeScratchBytes(std::int32_t w, std::int32_t h)
{
    const auto aw = std::uint32_t(w + 15u) & ~15u;
    return Align128(std::int64_t(h) * 4 + 0xa0) + Align128((std::int64_t(w) + 40) * (std::int64_t(h) + 40)) +
           Align128(std::int64_t(std::int32_t(std::uint32_t(w) * 2)) * 4) * 8 +
           Align128(std::int64_t(std::int32_t(std::uint32_t(h) * 2)) * 4) * 5 +
           (Align128(std::int32_t(aw * 55)) + Align128(std::int64_t(w) + 110) +
            Align128(std::int64_t(std::int32_t(aw)) * 4) * 3) *
               2;
}
// 180b7fe80. Dead local-table copies do not enter its numeric result.
ByteCount PyramidScratchBytes(std::int32_t w, std::int32_t h)
{
    const ByteCount n = Align128(ImageArea(w, h));
    return std::max(n * 3 + 0x80, n * 2 + 0x1880 + Align128(std::int64_t(w) * 4) * 2);
}
// 180bc4520, with the actual sequential local writes recovered from PE
// instructions. Canonical pseudocode loses several intermediate maxima.
ByteCount TrainingScratchBytes(std::int32_t w, std::int32_t h)
{
    const ByteCount area = ImageArea(w, h), n = Align128(area), four = Align128(area * 4),
                    two = Align128(area * 2);
    const ByteCount fixed = n * 4 + 0x4000;
    ByteCount result = Align128(std::max(EdgeScratchBytes(w, h), AxisScratchBytes(w, h) * 6)) + n + fixed;
    const ByteCount initial = Align128(0x80);
    ByteCount scratch = Align128(four * 2 + 0x1200 + two * 2) + initial;
    const ByteCount second = Align128(0x80) + initial;
    ByteCount work =
        std::max(Align128((ByteCount(w) + area) * 4) + Align128(std::int64_t(w + h) * 16) + n, four + 0x1200);
    work = std::max(Align128(work) + second, Align128(n + 0x4000) + second);
    scratch = std::max(scratch, work);
    scratch = Align128(std::max(ByteCount(0x400), scratch));
    result = std::max(result, scratch + fixed);
    ByteCount d008 =
        std::max(Align128((ByteCount(w) + area) * 4) + Align128(std::int64_t(w + h) * 16) + n, four + 0x1200);
    d008 = std::max(four * 2 + two * 2 + 0x1280, d008 + 0x100) + n * 4;
    return std::max(result, Align128(d008) + 0x4000);
}
// 180c8b880, 180ca7f50, 180bad810/180badb90.
ByteCount MatchingScratchBytes(std::int32_t w, std::int32_t h, std::int32_t threads)
{
    const ByteCount area = ImageArea(w, h), n = Align128(area), two = Align128(area * 2),
                    four = Align128(area * 4);
    const ByteCount multiplier = ByteCount(double(n) * 3.5);
    const ByteCount base = std::max({multiplier, multiplier + two + four * 2 + n, two + n * 3 + multiplier,
                                     Align128(EdgeScratchBytes(w, h)) + multiplier});
    const std::int64_t sw = std::max(42, w / 3 + 32), sh = std::max(42, h / 3 + 32);
    const ByteCount c8 = ByteCount(std::max(1, threads)) * Align128(sw * 2) + Align128(sw * sh * 4) * 2 +
                         0x100 + four + 0x2880 + std::int64_t(threads) * 0x400 + Align128(sw * sh * 2) * 9;
    const std::int64_t t = threads;
    const ByteCount ca = t * 0x14400 + Align128(t * 16) * 2 + Align128(t * 24) + 0x80 + Align128(t * 0x2244);
    ByteCount result = std::max({c8, ca, PyramidScratchBytes(w, h)});
    result = Align128(result) + 0x180 + base;
    result = std::max({result, base + 0x180, n + 0x180 + base + Align128(AxisScratchBytes(w, h))});
    const ByteCount doubleBase = std::max({multiplier * 2, n + two + multiplier * 2 + four * 2,
                                           Align128(EdgeScratchBytes(w, h)) + multiplier * 2});
    return std::max(result, std::max(doubleBase, n + doubleBase + Align128(AxisScratchBytes(w, h))));
}
} // namespace

std::uint32_t QueryContourMemory(const MemoryPlanInput &c, MemoryDescriptor (&out)[8])
{
    std::memset(out, 0, sizeof out);
    if (c.width < 16 || c.height < 16)
        return 0x101000a8;
    if (c.regionWidth < 16 || c.regionHeight < 16 || c.regionWidth > c.width || c.regionHeight > c.height)
        return 0x101000a9;
    if (c.capabilities - 1u > 0xffffeu)
        return 0x101000a7;
    if (std::uint32_t(c.threadCount) > 64)
        return 0x101000ab;
    if (c.secondaryMode != 0 && c.secondaryMode != 1)
        return 0x101000aa;
    if (c.secondaryMode == 1)
    {
        if (c.secondaryWidth > c.width || c.secondaryHeight > c.height || c.secondaryWidth < 1 ||
            c.secondaryHeight < 1)
            return 0x101000a8;
        if (c.secondaryWidth < c.regionWidth || c.secondaryHeight < c.regionHeight)
            return 0x101000a9;
    }
    // This scoped query restores precisely the publicly observed train/match
    // capability family, rather than pretending other pattern families exist.
    if (c.capabilities & ~0xc000u)
        return 0x10000001;
    int contextThreads = c.threadCount;
    if (!contextThreads)
    {
        SYSTEM_INFO s{};
        GetSystemInfo(&s);
        contextThreads = int(s.dwNumberOfProcessors);
    }
    if (contextThreads < 0 || contextThreads > 64)
        return 0x10000019;
    const int scratchThreads = c.sharedWorker ? c.threadCount : 1;
    ByteCount scratch = 0;
    if (c.capabilities & 0x4000u)
        scratch = TrainingScratchBytes(c.regionWidth, c.regionHeight);
    if (c.capabilities & 0x8000u)
        scratch = std::max(scratch, MatchingScratchBytes(c.secondaryMode ? c.secondaryWidth : c.width,
                                                         c.secondaryMode ? c.secondaryHeight : c.height,
                                                         scratchThreads));
    const ByteCount header = Align128(Align128(std::int64_t(contextThreads) * 0x40 + 0x80) + 0x800);
    scratch = Align128(scratch);
    if (header + scratch + 0x80 >= 0x8000000000000000ull)
        return 0x10000015;
    out[0].bytes = header;
    out[0].alignment = 0x80;
    out[0].role = 1;
    out[0].ownership = 1;
    out[1].bytes = scratch;
    out[1].alignment = 0x80;
    out[1].role = 0;
    out[1].ownership = 1;
    out[2].bytes = 0x80;
    out[2].alignment = 0x80;
    out[2].role = 2;
    out[2].ownership = 1;
    return 0;
}
} // namespace RecoveredContourPatMatch

// ============================================================================
// 2. Parameter stores and initial context layout
// ============================================================================

namespace RecoveredContourPatMatch
{
namespace
{
template <class T> void Put(void *c, unsigned offset, T v)
{
    std::memcpy(static_cast<unsigned char *>(c) + offset, &v, sizeof v);
}
} // namespace
void ApplyContourTrainOptions(void *c, const TrainNumericOptions &o)
{
    // 180b594d0 parameter stores, backed by the 10E01..10E0B selector table.
    Put(c, 0x30c, o.maskModel);
    Put(c, 0x310, o.pyramidInput);
    Put(c, 0x314, o.scaleFlag);
    Put(c, 0x318, o.scaleLevel);
    Put(c, 0x31c, o.returnLevel);
    Put(c, 0x320, o.thresholdFlag);
    Put(c, 0x324, o.threshold);
    Put(c, 0x328, o.includeImage);
    Put(c, 0x32c, o.weightMask);
    Put(c, 0x330, o.chain);
    Put(c, 0x334, o.minChain);
}
void ApplyContourMatchOptions(void *c, const MatchNumericOptions &o)
{
    // 180b594d0 parameter stores. Float public options are converted to the
    // engine's integer hundredths by the public configuration layer.
    Put(c, 0x338, o.minScore);
    Put(c, 0x364, o.maxMatches);
    Put(c, 0x368, o.polarity);
    Put(c, 0x370, o.angleStart);
    Put(c, 0x374, o.angleEnd);
    Put(c, 0x340, o.scaleStart);
    Put(c, 0x344, o.scaleEnd);
    Put(c, 0x36c, o.spotter);
    Put(c, 0x33c, o.overlap);
    Put(c, 0x348, o.xStart);
    Put(c, 0x34c, o.xEnd);
    Put(c, 0x350, o.yStart);
    Put(c, 0x354, o.yEnd);
    Put(c, 0x358, o.extent);
    Put(c, 0x35c, o.roughFlag);
    Put(c, 0x360, o.roughScore);
    Put(c, 0x388, o.sort);
    Put(c, 0x38c, o.timeout);
    Put(c, 0x390, o.thresholdFlag);
    Put(c, 0x394, o.threshold);
    Put(c, 0x398, o.importantScore);
    Put(c, 0x378, o.skewStart);
    Put(c, 0x37c, o.skewEnd);
    Put(c, 0x39c, o.modelOverlap);
}
void InitializeContourNumericContext(void *context, const MemoryPlanInput &c, void *working)
{
    // 180b55710 clears exactly the numeric context's 0x7c8 bytes. Header/pool
    // slack and working memory are not filled with synthetic guard bytes.
    std::memset(context, 0, 0x7c8);
    Put(context, 0x80, c.width);
    Put(context, 0x84, c.height);
    Put(context, 0x88, c.regionWidth);
    Put(context, 0x8c, c.regionHeight);
    Put(context, 0x90, c.capabilities);
    Put(context, 0x94, c.secondaryWidth);
    Put(context, 0x98, c.secondaryHeight);
    Put(context, 0x9c, c.secondaryMode);
    SYSTEM_INFO system{};
    GetSystemInfo(&system);
    const int threads = c.threadCount ? c.threadCount : int(system.dwNumberOfProcessors);
    Put(context, 0xa0, threads);
    // b5c290 constructs this mask with a 32-bit SHL, then sign extends it.
    std::uint64_t affinity = 0;
    for (unsigned i = 0; i != system.dwNumberOfProcessors; ++i)
        affinity |= std::uint64_t(std::int64_t(std::int32_t(1u << (i & 31))));
    Put(context, 0x6c0, affinity);
    Put(context, 0x6d8, working);
    Put(context, 0x6e0, working);
    Put(context, 0x6e8, static_cast<unsigned char *>(context) + 0x800);
    Put(context, 0x6b0, 2000);
    Put(context, 0x6a0, 40);
    Put(context, 0x6a4, 1);
    Put(context, 0x6a8, 1);
    ApplyContourTrainOptions(context, TrainNumericOptions{});
    // b5bda0 internal defaults differ from public matching XML in these two
    // fields. The actual public Match option application sets them separately.
    MatchNumericOptions nativeDefaults;
    nativeDefaults.sort = 1;
    nativeDefaults.threshold = 15;
    ApplyContourMatchOptions(context, nativeDefaults);
}
} // namespace RecoveredContourPatMatch

// ============================================================================
// 3. Context relocation and cached model ownership
// ============================================================================

namespace RecoveredContourPatMatch
{
namespace
{
template <class T> void RelocateField(void *p, unsigned offset, T value)
{
    std::memcpy(static_cast<unsigned char *>(p) + offset, &value, sizeof value);
}
void Copy(void *destination, const void *source, unsigned offset, unsigned bytes)
{
    std::memcpy(static_cast<unsigned char *>(destination) + offset,
                static_cast<const unsigned char *>(source) + offset, bytes);
}
} // namespace
void ReinitializeContourNumericContext(void *destination, const MemoryPlanInput &input, void *working,
                                       const void *previous, void *sharedWorker)
{
    // b55710's numeric part: a first initialization clears exactly0x7c8;
    // relocation intentionally does not clear the new allocation. Its explicit
    // preservation stores omit maskModel/skews/some hidden options. Filling
    // those gaps from defaults would change the original allocation history.
    if (!previous)
        InitializeContourNumericContext(destination, input, working);
    else
    {
        // b5c290 writes dimensions/threads before the old-field transfer.
        RelocateField(destination, 0x80, input.width);
        RelocateField(destination, 0x84, input.height);
        RelocateField(destination, 0x88, input.regionWidth);
        RelocateField(destination, 0x8c, input.regionHeight);
        RelocateField(destination, 0x90, input.capabilities);
        RelocateField(destination, 0x94, input.secondaryWidth);
        RelocateField(destination, 0x98, input.secondaryHeight);
        RelocateField(destination, 0x9c, input.secondaryMode);
        RelocateField(destination, 0xa0, input.threadCount);
        RelocateField(destination, 0x7c0, 0u);
        RelocateField(destination, 0x6d8, working);
        RelocateField(destination, 0x6e0, working);
        RelocateField(destination, 0x6e8, static_cast<unsigned char *>(destination) + 0x800);
        if (destination != previous)
        {
            // These adjacent groups are the individual PE stores at
            // b56164..b564xx and b564xx..b565xx. Allocations are disjoint.
            Copy(destination, previous, 0xa4, 0x20);
            Copy(destination, previous, 0xc4, 0x1e8);
            Copy(destination, previous, 0x2ac, 0x60);
            // The120-byte cached-model descriptor is transferred verbatim
            // between our own contexts, including owned allocation pointers.
            Copy(destination, previous, 0x6f0, 0x78);
            static constexpr unsigned offsets[] = {0x374, 0x388, 0x394, 0x390, 0x38c, 0x364, 0x33c, 0x334,
                                                   0x338, 0x39c, 0x328, 0x318, 0x31c, 0x314, 0x35c, 0x360,
                                                   0x344, 0x340, 0x34c, 0x348, 0x354, 0x350, 0x310, 0x32c,
                                                   0x330, 0x36c, 0x324, 0x320, 0x358, 0x398, 0x368, 0x370};
            for (unsigned offset : offsets)
                Copy(destination, previous, offset, 4);
            Copy(destination, previous, 0x6b8, 8);
            Copy(destination, previous, 0x6c0, 8);
            Copy(destination, previous, 0x6b0, 4);
            Copy(destination, previous, 0x768, 8);
            Copy(destination, previous, 0x770, 8);
        }
    }
    RelocateField(destination, 0x6c8, sharedWorker);
    RelocateField(destination, 0x6d0, 1u);
    // CPU function dispatch is rebound by the caller after this transfer. The
    // primitive does not invent header magic or reproduce an original handle.
}
} // namespace RecoveredContourPatMatch

// ============================================================================
// 4. CPU feature checks and numerical function dispatch
// ============================================================================

extern "C"
{
    void L_180b755b0();
    void L_180bec1c0();
    void L_180bed010();
    void L_180bf8d80();
    void L_180bf9570();
    void L_180bf9d10();
    void L_180bfa470();
    void L_180bff810();
    void L_180c004d0();
    void L_180c07e30();
    void L_180c0b190();
    void L_180c0b4e0();
    void L_180c0c2b0();
    void L_180c0c5c0();
    void L_180c0f710();
    void L_180c1a830();
    void L_180c1b7e0();
    void L_180c1c870();
    void L_180c1d710();
    void L_180c1e720();
    void L_180c20c30();
    void L_180c21a00();
    void L_180c228c0();
    void L_180c235b0();
    void L_180c243f0();
    void L_180c25370();
    void L_180c263f0();
    void L_180c272a0();
    void L_180c33130();
    void L_180c36900();
    void L_180c38480();
    void L_180c39e20();
    void L_180c3b860();
    void L_180c3d190();
    void L_180c3e9a0();
    void L_180c3ff60();
    void L_180c41600();
    void L_180c42d70();
    void L_180c446b0();
    void L_180c45df0();
    void L_180c475b0();
    void L_180c48d20();
    void L_180c4a640();
    void L_180c4bd80();
    void L_180c4d510();
    void L_180c4e050();
    void L_180c513d0();
    void L_180c51b40();
    void L_180c525d0();
    void L_180c52b20();
    void L_180c52f00();
    void L_180c538c0();
    void L_180c53c60();
    void L_180c53f80();
    void L_180c54230();
    void L_180c54660();
    void L_180c54b20();
    void L_180c55060();
    void L_180c55260();
    void L_180c554e0();
    void L_180c565e0();
    void L_180c58200();
    void L_180c598f0();
    void L_180c59de0();
    void L_180c5a300();
    void L_180c5a4e0();
    void L_180c5c140();
    void L_180c5d850();
    void L_180c5f460();
    void L_180c5f5e0();
    void L_180c60bb0();
    void L_180c62760();
    void L_180c642f0();
    void L_180c65930();
    void L_180c660d0();
    void L_180c66880();
    void L_180c66a60();
    void L_180c66d20();
    void L_180c67ed0();
    void L_180c69750();
    void L_180c6b150();
    void L_180c6b890();
    void L_180c6c010();
    void L_180c6c850();
    void L_180c6cbe0();
    void L_180c6dd90();
    void L_180c6e780();
    void L_180c71b30();
    void L_180c72450();
    void L_180c73000();
    void L_180c736e0();
    void L_180c73c10();
    void L_180c75210();
    void L_180c75c60();
    void L_180d51e80();
}
namespace RecoveredContourPatMatch
{
unsigned ReadContourSIMDFeature()
{
    int r[4]{};
    __cpuidex(r, 1, 0);
    if (!(unsigned(r[3]) & 0x2000000))
        return 0;
    if (!(unsigned(r[3]) & 0x4000000))
        return 1;
    if (!(unsigned(r[2]) & 1))
        return 2;
    if (!(unsigned(r[2]) & 0x200))
        return 3;
    if (!(unsigned(r[2]) & 0x80000))
        return 4;
    return 5 + ((unsigned(r[2]) >> 20) & 1);
}
unsigned ReadContourAVXFeature()
{
    int r[4]{};
    __cpuidex(r, 1, 0);
    unsigned type = 0;
    if (unsigned(r[2]) & 0x10000000)
    {
        __cpuidex(r, 7, 0);
        type = 1 + ((unsigned(r[1]) >> 5) & 1);
    }
    __cpuidex(r, 1, 0);
    const bool xsave = !!(unsigned(r[2]) & 0x8000000);
    __cpuidex(r, 13, 0);
    if (!xsave || (r[0] & 6) != 6)
        type = 0;
    OSVERSIONINFOEXW version{};
    version.dwOSVersionInfoSize = sizeof version;
    version.dwMajorVersion = 6;
    version.dwMinorVersion = 1;
    version.wServicePackMajor = 1;
    ULONGLONG mask = VerSetConditionMask(0, VER_MAJORVERSION, VER_GREATER_EQUAL);
    mask = VerSetConditionMask(mask, VER_MINORVERSION, VER_GREATER_EQUAL);
    mask = VerSetConditionMask(mask, VER_SERVICEPACKMAJOR, VER_GREATER_EQUAL);
    return VerifyVersionInfoW(&version, VER_MAJORVERSION | VER_MINORVERSION | VER_SERVICEPACKMAJOR, mask)
               ? type
               : 0;
}
unsigned ConfigureContourCpu(void *raw)
{
    auto *context = static_cast<unsigned char *>(raw);
    const auto simd = ReadContourSIMDFeature(), avx = ReadContourAVXFeature();
    std::memcpy(context + 0x6ac, &simd, sizeof simd);
    if (simd != 6 || avx != 2)
        return 0x10000001;
    int threads = 0;
    std::memcpy(&threads, context + 0xa0, sizeof threads);
    auto set = [&](unsigned offset, void (*entry)()) { std::memcpy(context + offset, &entry, sizeof entry); };
    if (threads > 1)
    {
        set(0x3a8, &L_180c4e050);
        set(0x3b0, &L_180c71b30);
        set(0x3b8, &L_180bec1c0);
        set(0x3c0, &L_180bff810);
        set(0x3c8, &L_180bed010);
        set(0x3d0, &L_180c004d0);
        set(0x3d8, &L_180c52f00);
        set(0x3e0, &L_180c73000);
        set(0x3e8, &L_180c72450);
        set(0x3f0, &L_180c54230);
        set(0x3f8, &L_180c54660);
        set(0x400, &L_180c736e0);
        set(0x408, &L_180c73c10);
        set(0x410, &L_180c52b20);
        set(0x418, &L_180c53c60);
        set(0x420, &L_180c538c0);
        set(0x428, &L_180c53f80);
        set(0x430, &L_180c54b20);
        set(0x438, &L_180c07e30);
        set(0x440, &L_180c0b4e0);
        set(0x448, &L_180c0b190);
        set(0x450, &L_180c59de0);
        set(0x458, &L_180c598f0);
        set(0x460, &L_180c58200);
        set(0x468, &L_180c565e0);
        set(0x480, &L_180c5c140);
        set(0x488, &L_180c5a4e0);
        set(0x490, &L_180c5f5e0);
        set(0x498, &L_180c60bb0);
        set(0x4a0, &L_180c0c2b0);
        set(0x4a8, &L_180c5a300);
        set(0x4b0, &L_180c33130);
        set(0x4b8, &L_180c0f710);
        set(0x4c0, &L_180c5d850);
        set(0x4c8, &L_180c5f460);
        set(0x4d8, &L_180c642f0);
        set(0x4e0, &L_180c62760);
        set(0x4e8, &L_180c660d0);
        set(0x4f0, &L_180c65930);
        set(0x4f8, &L_180c554e0);
        set(0x500, &L_180d51e80);
        set(0x508, &L_180c55060);
        set(0x510, &L_180c55260);
        set(0x518, &L_180c66880);
        set(0x520, &L_180c66a60);
        set(0x528, &L_180c66d20);
        set(0x530, &L_180c6cbe0);
        set(0x538, &L_180c67ed0);
        set(0x540, &L_180c69750);
        set(0x548, &L_180c75c60);
        set(0x550, &L_180b755b0);
        set(0x558, &L_180c1a830);
        set(0x560, &L_180c1b7e0);
        set(0x568, &L_180c1c870);
        set(0x570, &L_180c1d710);
        set(0x578, &L_180c20c30);
        set(0x580, &L_180c21a00);
        set(0x588, &L_180c228c0);
        set(0x590, &L_180c235b0);
        set(0x598, &L_180c243f0);
        set(0x5a0, &L_180c25370);
        set(0x5a8, &L_180c263f0);
        set(0x5b0, &L_180c272a0);
        set(0x5b8, &L_180bf8d80);
        set(0x5c0, &L_180bf9570);
        set(0x5c8, &L_180bf9d10);
        set(0x5d0, &L_180bfa470);
        set(0x5d8, &L_180c75210);
        set(0x5e0, &L_180c36900);
        set(0x5e8, &L_180c38480);
        set(0x5f0, &L_180c39e20);
        set(0x5f8, &L_180c3b860);
        set(0x600, &L_180c3d190);
        set(0x608, &L_180c3e9a0);
        set(0x610, &L_180c3ff60);
        set(0x618, &L_180c41600);
        set(0x620, &L_180c42d70);
        set(0x628, &L_180c446b0);
        set(0x630, &L_180c45df0);
        set(0x638, &L_180c475b0);
        set(0x640, &L_180c48d20);
        set(0x648, &L_180c4a640);
        set(0x650, &L_180c4bd80);
        set(0x658, &L_180c4d510);
        set(0x660, &L_180c1e720);
        set(0x668, &L_180c6b150);
        set(0x670, &L_180c6b890);
        set(0x678, &L_180c6c010);
        set(0x680, &L_180c0c5c0);
        set(0x688, &L_180c0c5c0);
        set(0x690, &L_180c6dd90);
        set(0x698, &L_180c6e780);
    }
    else
    {
        set(0x3a8, &L_180c4e050);
        set(0x3b8, &L_180bec1c0);
        set(0x3c8, &L_180bed010);
        set(0x3d8, &L_180c52f00);
        set(0x3e0, &L_180c51b40);
        set(0x3e8, &L_180c513d0);
        set(0x3f0, &L_180c54230);
        set(0x3f8, &L_180c54660);
        set(0x400, &L_180c525d0);
        set(0x408, &L_180c6c850);
        set(0x410, &L_180c52b20);
        set(0x418, &L_180c53c60);
        set(0x420, &L_180c538c0);
        set(0x428, &L_180c53f80);
        set(0x430, &L_180c54b20);
        set(0x438, &L_180c07e30);
        set(0x440, &L_180c0b4e0);
        set(0x448, &L_180c0b190);
        set(0x450, &L_180c59de0);
        set(0x458, &L_180c598f0);
        set(0x460, &L_180c58200);
        set(0x468, &L_180c565e0);
        set(0x480, &L_180c5c140);
        set(0x488, &L_180c5a4e0);
        set(0x490, &L_180c5f5e0);
        set(0x498, &L_180c60bb0);
        set(0x4a0, &L_180c0c2b0);
        set(0x4a8, &L_180c5a300);
        set(0x4b8, &L_180c0f710);
        set(0x4c0, &L_180c5d850);
        set(0x4c8, &L_180c5f460);
        set(0x4d8, &L_180c642f0);
        set(0x4e0, &L_180c62760);
        set(0x4e8, &L_180c660d0);
        set(0x4f0, &L_180c65930);
        set(0x4f8, &L_180c554e0);
        set(0x500, &L_180d51e80);
        set(0x508, &L_180c55060);
        set(0x510, &L_180c55260);
        set(0x518, &L_180c66880);
        set(0x520, &L_180c66a60);
        set(0x528, &L_180c66d20);
        set(0x530, &L_180c6cbe0);
        set(0x538, &L_180c67ed0);
        set(0x540, &L_180c69750);
        set(0x550, &L_180b755b0);
        set(0x558, &L_180c1a830);
        set(0x560, &L_180c1b7e0);
        set(0x568, &L_180c1c870);
        set(0x570, &L_180c1d710);
        set(0x578, &L_180c20c30);
        set(0x580, &L_180c21a00);
        set(0x588, &L_180c228c0);
        set(0x590, &L_180c235b0);
        set(0x598, &L_180c243f0);
        set(0x5a0, &L_180c25370);
        set(0x5a8, &L_180c263f0);
        set(0x5b0, &L_180c272a0);
        set(0x5b8, &L_180bf8d80);
        set(0x5c0, &L_180bf9570);
        set(0x5c8, &L_180bf9d10);
        set(0x5d0, &L_180bfa470);
        set(0x660, &L_180c1e720);
        set(0x668, &L_180c6b150);
        set(0x670, &L_180c6b890);
        set(0x678, &L_180c6c010);
        set(0x680, &L_180c0c5c0);
        set(0x688, &L_180c0c5c0);
        set(0x690, &L_180c6dd90);
        set(0x698, &L_180c6e780);
    }
    return 0;
}
} // namespace RecoveredContourPatMatch

// ============================================================================
// 5. Worker and memory lifetimes
// ============================================================================

namespace RecoveredContourPatMatch
{
SharedWorkers::~SharedWorkers()
{
    // Qt plugin singletons can be destroyed after ExitProcess terminated workers.
    // Normal instance destruction and DLL unload still join and release them.
    using ShutdownQuery = BOOLEAN(NTAPI *)();
    const auto shutdown = reinterpret_cast<ShutdownQuery>(
        GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "RtlDllShutdownInProgress"));
    if (shutdown && shutdown())
        return; // The OS reclaims process storage.
    if (pool_)
        entries_.destroyWorkers(pool_);
    if (storage_)
        std::free(static_cast<void **>(storage_)[-1]);
}
unsigned SharedWorkers::Ensure(unsigned requested)
{
    if (requested > 64)
        return 0x10000019;
    if (!requested)
    {
        SYSTEM_INFO info{};
        GetSystemInfo(&info);
        requested = info.dwNumberOfProcessors > 8 ? 8 : info.dwNumberOfProcessors;
    }
    if (pool_ && count_ == requested)
        return 0;
    if (pool_)
    {
        const auto code = entries_.destroyWorkers(pool_);
        if (code)
            return code;
        pool_ = nullptr;
    }
    if (storage_)
    {
        std::free(static_cast<void **>(storage_)[-1]);
        storage_ = nullptr;
    }
    // Original5eab30: malloc(bytes+8+alignment), align(base+8), retain base at-8.
    const unsigned bytes = requested * 0x40 + 0x80;
    auto base = std::malloc(size_t(bytes) + 8 + 128);
    if (!base)
        return 0x80100009;
    const auto aligned = (reinterpret_cast<std::uintptr_t>(base) + 8 + 127) & ~std::uintptr_t(127);
    storage_ = reinterpret_cast<void *>(aligned);
    static_cast<void **>(storage_)[-1] = base;
    const auto code = entries_.initializeWorkers(requested, storage_, int(bytes), 128, &pool_);
    if (code)
    {
        std::free(base);
        storage_ = nullptr;
        pool_ = nullptr;
        count_ = 0;
        return code;
    }
    count_ = requested;
    return 0;
}
NumericBackend::NumericBackend(const BackendEntries &entries, SharedWorkers &workers, unsigned capabilities)
    : entries_(entries), workers_(workers), capabilities_(capabilities)
{
}
unsigned NumericBackend::ReleaseByRole(std::array<MemoryDescriptor, 8> &table, unsigned mask)
{
    unsigned result = 0;
    for (auto &d : table)
        if (d.allocation && (mask & (1u << d.role)))
        {
            const auto code = entries_.release(&d, 1);
            if (!result)
                result = code;
        }
    return result;
}
NumericBackend::~NumericBackend()
{
    if (initialized_ && memory_[0].aligned)
        entries_.release(static_cast<unsigned char *>(memory_[0].aligned) + 0x6f0, 1);
    ReleaseByRole(memory_, 7);
}
unsigned NumericBackend::InitializeDefault()
{
    MemoryPlanInput input{640, 480, 640, 480, capabilities_, 640, 480, 0, 1, true};
    auto code = Begin(input);
    if (!code)
    {
        if (capabilities_ == 0x4000)
            Apply(TrainNumericOptions{});
        else if (capabilities_ == 0x8000)
            Apply(MatchNumericOptions{});
        code = Finish();
    }
    return code;
}
unsigned NumericBackend::Begin(MemoryPlanInput input)
{
    input.capabilities = capabilities_;
    input.sharedWorker = true;
    auto code = workers_.Ensure(unsigned(input.threadCount));
    if (code)
        return code;
    input.threadCount = int(workers_.Count());
    MemoryDescriptor queried[8]{};
    code = QueryContourMemory(input, queried);
    if (code)
        return code;
    std::array<MemoryDescriptor, 8> next{};
    std::memcpy(next.data(), queried, sizeof queried);
    bool grow = !initialized_;
    if (initialized_)
        for (unsigned i = 0; i < 8; ++i)
            if ((queried[i].role == 1 || queried[i].role == 2) && memory_[i].bytes < queried[i].bytes)
                grow = true;
    if (!grow)
        for (unsigned i = 0; i < 8; ++i)
            if (queried[i].role == 1 || queried[i].role == 2)
                next[i] = memory_[i];
    // 5b540 mask7 allocates all descriptors on first/growth; mask1 allocates
    // only temporary role0 when persistent capacities suffice. Empty entries
    // are skipped, just as the original pool broker's per-descriptor loop.
    unsigned allocated = 0;
    for (unsigned i = 0; i < 8; ++i)
        if (next[i].bytes && (grow || next[i].role == 0))
        {
            code = entries_.allocate(&next[i], 1);
            if (code)
            {
                for (unsigned j = 0; j < i; ++j)
                    if (allocated & (1u << j))
                        entries_.release(&next[j], 1);
                return code;
            }
            allocated |= 1u << i;
        }
    void *previous = initialized_ ? memory_[0].aligned : nullptr;
    ReinitializeContourNumericContext(next[0].aligned, input, next[1].aligned, previous, workers_.Pool());
    code = entries_.bind(next[0].aligned);
    if (code)
    {
        for (unsigned i = 0; i < 8; ++i)
            if (allocated & (1u << i))
                entries_.release(&next[i], 1);
        return code;
    }
    if (initialized_ && grow)
    {
        code = ReleaseByRole(memory_, 6);
        if (code)
            return code;
    }
    memory_ = next;
    initialized_ = true;
    return 0;
}
unsigned NumericBackend::Finish()
{
    return ReleaseByRole(memory_, 1);
}
void NumericBackend::Apply(const TrainNumericOptions &options)
{
    if (initialized_)
        ApplyContourTrainOptions(Context(), options);
}
void NumericBackend::Apply(const MatchNumericOptions &options)
{
    if (initialized_)
        ApplyContourMatchOptions(Context(), options);
}
unsigned NumericBackend::Train(const TrainInput &input, TrainOutput &output)
{
    MemoryPlanInput plan{int(input.image->width),
                         int(input.image->height),
                         int(input.image->width),
                         int(input.image->height),
                         capabilities_,
                         0,
                         0,
                         0,
                         1,
                         true};
    const auto code = Begin(plan);
    if (code)
        return code;
    const auto result = entries_.train(&input, sizeof input, &output, sizeof output, Context());
    const auto released = Finish();
    return result ? result : released;
}
unsigned NumericBackend::Match(const MatchInput &input, MatchOutput &output)
{
    const auto result = entries_.match(&input, sizeof input, &output, sizeof output, Context());
    return result;
}
} // namespace RecoveredContourPatMatch

// ============================================================================
// 6. Native entry binding
// ============================================================================

extern "C"
{
    unsigned L_180006320(void *, int);
    unsigned L_180006410(void *, int);
    unsigned L_1805ebea0(unsigned, void *, int, int, void **);
    unsigned L_1805ec030(void *);
    unsigned L_180be48d0(const RecoveredContourPatMatch::TrainInput *, std::uint64_t,
                         RecoveredContourPatMatch::TrainOutput *, std::uint64_t, void *);
    unsigned L_180be62f0(const RecoveredContourPatMatch::MatchInput *, std::uint64_t,
                         RecoveredContourPatMatch::MatchOutput *, std::uint64_t, void *);
    unsigned L_180be5450(const void *, std::uint64_t, void *, std::uint64_t);
    unsigned L_180be5630(const void *, std::uint64_t, void *, std::uint64_t);
    unsigned L_180be7770(const void *, std::uint64_t, void *, std::uint64_t, void *);
}

namespace RecoveredContourPatMatch
{
namespace
{
unsigned Bind(void *context)
{
    const auto allocate = &L_180006320;
    const auto release = &L_180006410;
    std::memcpy(static_cast<unsigned char *>(context) + 0x768, &allocate, sizeof allocate);
    std::memcpy(static_cast<unsigned char *>(context) + 0x770, &release, sizeof release);
    return ConfigureContourCpu(context);
}
} // namespace
const BackendEntries &OwnedBackendEntries()
{
    static const BackendEntries entries{L_180006320, L_180006410, Bind,       L_1805ebea0,
                                        L_1805ec030, L_180be48d0, L_180be62f0};
    return entries;
}
unsigned OwnedModelMetadata(const void *i, std::uint64_t ib, void *o, std::uint64_t ob)
{
    return L_180be5450(i, ib, o, ob);
}
unsigned OwnedModelOutlines(const void *i, std::uint64_t ib, void *o, std::uint64_t ob)
{
    return L_180be5630(i, ib, o, ob);
}
unsigned OwnedMatchOutlines(const void *i, std::uint64_t ib, void *o, std::uint64_t ob, void *c)
{
    return L_180be7770(i, ib, o, ob, c);
}
} // namespace RecoveredContourPatMatch

// ============================================================================
// 7. Aligned reusable memory pool
// ============================================================================

namespace
{
constexpr std::size_t MiB = 1024 * 1024;
struct Block
{
    void *address;
    std::size_t bytes;
    int alignment;
    int bucket;
    bool busy;
    std::time_t released;
};
// The numerical kernel only imports the aligned, process-local pool API.
// Retain its alignment, size buckets, best-fit reuse and 30 MiB excess bound.
// Trim idle blocks synchronously instead of creating a process-global timer.
class Pool
{
    std::mutex mutex_;
    std::vector<Block> blocks_;
    std::size_t idleBytes_ = 0;
    static int Bucket(std::size_t bytes)
    {
        const int q = static_cast<int>(bytes / (50 * MiB));
        return q ? std::min(q + 1, 11) : (bytes >= 20 * MiB ? 1 : 0);
    }
    void Collect(bool all)
    {
        const auto now = std::time(nullptr);
        auto i = blocks_.begin();
        while (i != blocks_.end())
        {
            if (!i->busy && (all || (idleBytes_ > 300 * MiB && now - i->released >= 30)))
            {
                std::free(static_cast<void **>(i->address)[-1]);
                idleBytes_ -= i->bytes;
                i = blocks_.erase(i);
            }
            else
                ++i;
        }
    }

  public:
    ~Pool()
    {
        for (const auto &b : blocks_)
            std::free(static_cast<void **>(b.address)[-1]);
    }
    int Allocate(std::size_t bytes, int alignment, void **result)
    {
        if (!result || alignment < 1 || bytes > SIZE_MAX - std::size_t(alignment) - sizeof(void *))
            return int(0x80100006u);
        std::lock_guard<std::mutex> lock(mutex_);
        Collect(false);
        const int bucket = Bucket(bytes);
        Block *best = nullptr;
        for (auto &b : blocks_)
            if (!b.busy && b.alignment == alignment && b.bucket == bucket && b.bytes >= bytes &&
                b.bytes - bytes <= 30 * MiB && (!best || b.bytes < best->bytes))
                best = &b;
        if (best)
        {
            best->busy = true;
            idleBytes_ -= best->bytes;
            *result = best->address;
            return 0;
        }
        void *base = std::malloc(bytes + alignment + sizeof(void *));
        if (!base)
        {
            Collect(true);
            base = std::malloc(bytes + alignment + sizeof(void *));
        }
        if (!base)
            return int(0x80100009u);
        const auto start = reinterpret_cast<std::uintptr_t>(base) + sizeof(void *);
        void *aligned = reinterpret_cast<void *>((start + alignment - 1) / alignment * alignment);
        static_cast<void **>(aligned)[-1] = base;
        try
        {
            blocks_.push_back({aligned, bytes, alignment, bucket, true, 0});
        }
        catch (...)
        {
            std::free(base);
            return int(0x80100009u);
        }
        *result = aligned;
        return 0;
    }
    int Release(void *address)
    {
        std::lock_guard<std::mutex> lock(mutex_);
        for (auto &b : blocks_)
            if (b.address == address && b.busy)
            {
                b.busy = false;
                b.released = std::time(nullptr);
                idleBytes_ += b.bytes;
                return 0;
            }
        return int(0x80100006u);
    }
};
Pool &Storage()
{
    static Pool pool;
    return pool;
}
int Allocate(std::size_t bytes, int alignment, void **address)
{
    return Storage().Allocate(bytes, alignment, address);
}
int Release(void *address)
{
    return Storage().Release(address);
}
} // namespace

// Preserve the recovered numerical instructions. Their import slots bind to our
// source-built platform support, never to an installed MVD SDK.
extern "C"
{
    decltype(&Allocate) __imp_AllocateAlignedPoolMemory = &Allocate;
    decltype(&Release) __imp_FreePoolMemory = &Release;
}

// ============================================================================
// 8. Public OpenCV training and matching adapter
// ============================================================================

namespace
{
using namespace RecoveredContourPatMatch;
template <class T> T read(const void *p, size_t offset)
{
    T value;
    std::memcpy(&value, static_cast<const unsigned char *>(p) + offset, sizeof value);
    return value;
}
void checked(unsigned code)
{
    if (code)
    {
        char text[80];
        std::snprintf(text, sizeof text, "Recovered contour engine error 0x%08X", code);
        throw std::runtime_error(text);
    }
}
cv::Mat grayImage(const cv::Mat &image)
{
    if (image.empty() || image.cols < 16 || image.rows < 16 || image.cols > 32768 || image.rows > 32768 ||
        image.total() > 32u * 1024u * 1024u ||
        (image.type() != CV_8UC1 && image.type() != CV_8UC3 && image.type() != CV_8UC4))
        throw std::runtime_error("Invalid contour image.");
    cv::Mat gray;
    if (image.type() == CV_8UC1)
        gray = image;
    else
        cv::cvtColor(image, gray, image.channels() == 3 ? cv::COLOR_BGR2GRAY : cv::COLOR_BGRA2GRAY);
    return gray;
}
ImageDescriptor describe(const cv::Mat &image)
{
    ImageDescriptor d{};
    d.format = 1;
    d.width = image.cols;
    d.height = image.rows;
    d.stride[0] = static_cast<unsigned>(image.step[0]);
    d.planes[0] = image.data;
    return d;
}
MemoryPlanInput plan(cv::Size size, unsigned role, int threads)
{
    return {size.width, size.height, size.width,  size.height,
            role,       size.width,  size.height, role == 0x8000 ? 1 : 0,
            threads,    true};
}
struct Finish
{
    NumericBackend &backend;
    ~Finish()
    {
        backend.Finish();
    }
};
void validateMask(const cv::Mat &mask, cv::Size size)
{
    if (!mask.empty() && (mask.type() != CV_8UC1 || mask.size() != size))
        throw std::runtime_error("Contour mask must be Mono8 with the input image size.");
}
// Native outline storage owns a header, 16-byte chain records and 12-byte points.
// Validate the returned pointers before translating the result to value types.
bool contained(const std::vector<unsigned char> &storage, const void *p, size_t n)
{
    const auto begin = reinterpret_cast<std::uintptr_t>(storage.data());
    const auto address = reinterpret_cast<std::uintptr_t>(p);
    return address >= begin && address - begin <= storage.size() && n <= storage.size() - (address - begin);
}
CContourMatchVM::Contours outlines(const std::vector<unsigned char> &storage, cv::Point2d offset = {})
{
    if (storage.size() < 16)
        throw std::runtime_error("Invalid contour outline header.");
    const auto *records = read<const unsigned char *>(storage.data(), 0);
    const int count = read<int>(storage.data(), 8);
    if (count < 0 || !contained(storage, records, size_t(count) * 16))
        throw std::runtime_error("Invalid contour chain array.");
    CContourMatchVM::Contours result;
    result.reserve(count);
    for (int i = 0; i < count; ++i)
    {
        const auto *points = read<const unsigned char *>(records, size_t(i) * 16);
        const int n = read<int>(records, size_t(i) * 16 + 8);
        if (n < 0 || !contained(storage, points, size_t(n) * 12))
            throw std::runtime_error("Invalid contour point array.");
        std::vector<cv::Point2d> chain;
        chain.reserve(n);
        for (int j = 0; j < n; ++j)
            chain.emplace_back(read<float>(points, size_t(j) * 12) + offset.x,
                               read<float>(points, size_t(j) * 12 + 4) + offset.y);
        result.push_back(std::move(chain));
    }
    return result;
}
} // namespace

struct CContourMatchVM::Impl
{
    Parameters parameters;
    SharedWorkers workers{OwnedBackendEntries()};
    NumericBackend matcher{OwnedBackendEntries(), workers, 0x8000};
    std::vector<unsigned char> model;
    Contours contours;
    mutable std::vector<unsigned char> records;
    mutable std::mutex mutex;
};
CContourMatchVM::CContourMatchVM() : impl_(new Impl) {}
CContourMatchVM::~CContourMatchVM() = default;
CContourMatchVM::CContourMatchVM(CContourMatchVM &&) noexcept = default;
CContourMatchVM &CContourMatchVM::operator=(CContourMatchVM &&) noexcept = default;
void CContourMatchVM::clear()
{
    impl_.reset(new Impl);
}
bool CContourMatchVM::hasModel() const
{
    return impl_ && !impl_->model.empty();
}
const CContourMatchVM::Contours &CContourMatchVM::templateContours() const
{
    return impl_->contours;
}

bool CContourMatchVM::createModel(const cv::Mat &image, const cv::Mat &mask, const Parameters &p,
                                  std::string &message)
{
    clear();
    try
    {
        if (p.numLevels < 0 || p.numLevels > 10 || p.returnLevel < 1 || p.returnLevel > 10 ||
            p.threshold < 1 || p.threshold > 255 || p.minContourLength < 0 || p.minContourLength > 10000 ||
            p.threads < 1 || p.threads > 64 || p.timeoutMs < 0 || p.timeoutMs > 10000 ||
            !std::isfinite(p.angleStart) || !std::isfinite(p.angleEnd) || p.angleStart < -180 ||
            p.angleEnd > 180 || p.angleStart > p.angleEnd || !std::isfinite(p.scaleToleranceX) ||
            !std::isfinite(p.scaleToleranceY) || p.scaleToleranceX < 0 || p.scaleToleranceX > 0.5 ||
            p.scaleToleranceY < 0 || p.scaleToleranceY > 0.5 || p.searchThresholdMode < 0 ||
            p.searchThresholdMode > 2 || p.searchThreshold < 1 || p.searchThreshold > 255)
            throw std::runtime_error("Invalid recovered contour parameters.");
        auto gray = grayImage(image);
        validateMask(mask, gray.size());
        cv::Mat domain = mask.empty() ? cv::Mat(gray.size(), CV_8U, cv::Scalar(255)) : mask;
        const cv::Rect bounds = cv::boundingRect(domain);
        if (bounds.width < 8 || bounds.height < 8)
            throw std::runtime_error("Contour template region must be at least 8 x 8 pixels.");
        impl_->parameters = p;
        NumericBackend trainer(OwnedBackendEntries(), impl_->workers, 0x4000);
        checked(trainer.Begin(plan(gray.size(), 0x4000, p.threads)));
        Finish finish{trainer};
        TrainNumericOptions options;
        options.scaleFlag = p.numLevels == 0 ? 1 : 0;
        options.scaleLevel = p.numLevels == 0 ? 5 : p.numLevels;
        options.returnLevel = std::min(p.returnLevel, options.scaleLevel);
        options.thresholdFlag = p.automaticThreshold ? 1 : 0;
        options.threshold = p.threshold;
        options.chain = p.minContourLength > 0 ? 0 : 1;
        options.minChain = p.minContourLength > 0 ? p.minContourLength : 4;
        options.includeImage = 0;
        trainer.Apply(options);
        auto inputImage = describe(gray), inputMask = describe(domain);
        const cv::Point2d fixed(bounds.x + bounds.width * .5, bounds.y + bounds.height * .5);
        TrainInput input{&inputImage, &inputMask, float(fixed.x), float(fixed.y), 0, 0, 0, 0};
        TrainOutput output{};
        // Begin/Apply must precede the raw entry; NumericBackend::Train would
        // begin again and reset first-use training options.
        checked(OwnedBackendEntries().train(&input, sizeof input, &output, sizeof output, trainer.Context()));
        if (!output.model || output.modelBytes < 64 || output.modelBytes > 256ull * 1024 * 1024)
            throw std::runtime_error("Invalid recovered contour model.");
        impl_->model.assign(static_cast<unsigned char *>(output.model),
                            static_cast<unsigned char *>(output.model) + output.modelBytes);
        struct Meta
        {
            const void *model;
            std::uint64_t bytes;
            unsigned layer, include;
        };
        Meta meta{impl_->model.data(), impl_->model.size(), 1, 0};
        std::array<unsigned char, 72> info{};
        checked(OwnedModelMetadata(&meta, sizeof meta, info.data(), info.size()));
        auto required = read<std::uint64_t>(info.data(), 48);
        if (required < 16 || required > 256ull * 1024 * 1024)
            throw std::runtime_error("Invalid contour outline size.");
        std::vector<unsigned char> storage(static_cast<size_t>(required));
        void *target = storage.data();
        struct View
        {
            const void *model;
            std::uint64_t bytes;
        } view{impl_->model.data(), impl_->model.size()};
        checked(OwnedModelOutlines(&view, sizeof view, &target, sizeof target));
        impl_->contours =
            outlines(storage, {fixed.x - read<float>(info.data(), 4), fixed.y - read<float>(info.data(), 8)});
        message = "OK";
        return true;
    }
    catch (const std::exception &e)
    {
        message = e.what();
        clear();
        return false;
    }
}

bool CContourMatchVM::find(const cv::Mat &image, double minScore, int maxMatches, double maxOverlap,
                           std::vector<Match> &matches, std::string &message, const cv::Mat &mask) const
{
    matches.clear();
    try
    {
        if (!hasModel())
            throw std::runtime_error("No contour model.");
        std::lock_guard<std::mutex> lock(impl_->mutex);
        if (!std::isfinite(minScore) || minScore < 0 || minScore > 1 || maxMatches < 1 || maxMatches > 9999 ||
            !std::isfinite(maxOverlap) || maxOverlap < 0 || maxOverlap > 1)
            throw std::runtime_error("Invalid contour search parameters.");
        const auto gray = grayImage(image);
        validateMask(mask, gray.size());
        if (!mask.empty() && cv::countNonZero(mask) == 0)
        {
            message = "OK";
            return true;
        }
        const auto &p = impl_->parameters;
        auto &backend = impl_->matcher;
        checked(backend.Begin(plan(gray.size(), 0x8000, p.threads)));
        Finish finish{backend};
        MatchNumericOptions options;
        options.minScore = std::clamp(int(std::round(minScore * 100)), 0, 100);
        options.maxMatches = maxMatches;
        options.overlap = int(std::round(maxOverlap * 100));
        options.modelOverlap = options.overlap;
        options.polarity = p.polarity ? 1 : 0;
        options.angleStart = int(std::floor(p.angleStart));
        options.angleEnd = int(std::ceil(p.angleEnd));
        options.xStart = int(std::round((1 - p.scaleToleranceX) * 100));
        options.xEnd = int(std::round((1 + p.scaleToleranceX) * 100));
        options.yStart = int(std::round((1 - p.scaleToleranceY) * 100));
        options.yEnd = int(std::round((1 + p.scaleToleranceY) * 100));
        options.thresholdFlag = p.searchThresholdMode;
        options.threshold = p.searchThreshold;
        options.timeout = p.timeoutMs;
        backend.Apply(options);
        auto imageDescriptor = describe(gray),
             maskDescriptor = mask.empty() ? ImageDescriptor{} : describe(mask);
        const void *models[] = {impl_->model.data()};
        MatchInput input{&imageDescriptor,
                         0,
                         0,
                         gray.cols,
                         gray.rows,
                         models,
                         mask.empty() ? 0u : 1u,
                         0,
                         mask.empty() ? nullptr : &maskDescriptor,
                         1,
                         0};
        impl_->records.resize(size_t(maxMatches) * 92 + 4);
        MatchOutput output{impl_->records.data(), impl_->records.data() + size_t(maxMatches) * 92, 0, 0};
        checked(backend.Match(input, output));
        if (output.count < 0 || output.count > maxMatches)
            throw std::runtime_error("Invalid contour result count.");
        if (output.count == 0)
        {
            message = "OK";
            return true;
        }
        struct Meta
        {
            const void *model;
            std::uint64_t bytes;
            unsigned layer, include;
        };
        Meta meta{impl_->model.data(), impl_->model.size(), read<unsigned>(output.outlines, 0), 2};
        std::array<unsigned char, 72> info{};
        checked(OwnedModelMetadata(&meta, sizeof meta, info.data(), info.size()));
        const auto required = read<std::uint64_t>(info.data(), 48);
        if (required < 16 || required > 256ull * 1024 * 1024)
            throw std::runtime_error("Invalid matched contour storage size.");
        std::vector<unsigned char> storage(static_cast<size_t>(required));
        void *target = storage.data();
        struct OutlineInput
        {
            MatchInput input;
            void *matches;
            std::uint64_t count, bytes;
        };
        OutlineInput outline{input, output.records92, static_cast<std::uint64_t>(output.count), required};
        checked(OwnedMatchOutlines(&outline, sizeof outline, &target, sizeof target, backend.Context()));
        auto contours = outlines(storage);
        for (int i = 0; i < output.count; ++i)
        {
            const auto *row = static_cast<const unsigned char *>(output.records92) + size_t(i) * 92;
            Match m;
            m.boxCenter = {read<float>(row, 0), read<float>(row, 4)};
            m.boxSize = {read<float>(row, 8), read<float>(row, 12)};
            m.angle = read<float>(row, 16);
            m.center = {read<float>(row, 20), read<float>(row, 24)};
            m.scaleX = read<float>(row, 32);
            m.scaleY = read<float>(row, 36);
            m.score = read<float>(row, 40);
            m.rms = read<float>(row, 44);
            if (m.score + 1e-7 < minScore || m.angle < p.angleStart - 1e-5 || m.angle > p.angleEnd + 1e-5)
                continue;
            if (size_t(i) < contours.size())
                m.contours.push_back(std::move(contours[i]));
            matches.push_back(std::move(m));
        }
        message = "OK";
        return true;
    }
    catch (const std::exception &e)
    {
        matches.clear();
        message = e.what();
        return false;
    }
}
