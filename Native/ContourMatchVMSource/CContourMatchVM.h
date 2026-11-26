#pragma once
#include <opencv2/core.hpp>
#include <memory>
#include <string>
#include <vector>

// Self-contained OpenCV API. Link the three implementation sources listed in
// the module projects directly compile CContourMatchVM.cpp, ContourThreads.c and ContourPatMatchNative.asm;
// no Qt, VisionUltra, HALCON or installed VM SDK is needed.
// ContourThreads.c remains a C translation unit to preserve pthreads-win32
// atomic, cleanup and ABI semantics; compiling it as C++ is not equivalent. Angles are degrees; scale
// tolerances are fractions (0.1 = +/-10%). Mask values: 0 excludes a pixel, nonzero includes it; empty masks
// include all.
#if defined(CONTOUR_MATCH_VM_EXPORTS)
#define CONTOUR_MATCH_VM_API __declspec(dllexport)
#else
#define CONTOUR_MATCH_VM_API __declspec(dllimport)
#endif

class CONTOUR_MATCH_VM_API CContourMatchVM final
{
  public:
    using Contours = std::vector<std::vector<cv::Point2d>>;
    struct Parameters
    {
        int numLevels = 0;
        int returnLevel = 2;
        bool automaticThreshold = true;
        int threshold = 40;
        int minContourLength = 0; // 0 selects the native automatic chain length.
        double angleStart = -180, angleEnd = 180;
        double scaleToleranceX = 0, scaleToleranceY = 0;
        bool polarity = true;
        int timeoutMs = 0;
        int threads = 1;
        int searchThresholdMode = 0, searchThreshold = 40;
    };
    struct Match
    {
        cv::Point2d center;
        double angle = 0.0;
        double scaleX = 1.0;
        double scaleY = 1.0;
        double score = 0.0;
        Contours contours; // Already in search-image coordinates.
        cv::Point2d boxCenter;
        cv::Size2d boxSize;
        double rms = 0;
    };
    CContourMatchVM();
    ~CContourMatchVM();
    CContourMatchVM(CContourMatchVM &&) noexcept;
    CContourMatchVM &operator=(CContourMatchVM &&) noexcept;
    // Build a template; a failed build clears any previous model.
    bool createModel(const cv::Mat &image, const cv::Mat &mask, const Parameters &parameters,
                     std::string &message);
    // Scores and overlap are fractions in [0, 1]; results are cleared on entry.
    bool find(const cv::Mat &image, double minScore, int maxMatches, double maxOverlap,
              std::vector<Match> &matches, std::string &message, const cv::Mat &mask = {}) const;
    const Contours &templateContours() const;
    bool hasModel() const;
    void clear();

  private:
    struct Impl;
    std::unique_ptr<Impl> impl_;
};
