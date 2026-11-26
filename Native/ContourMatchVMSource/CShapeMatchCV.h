#pragma once

#include "CContourMatchVM.h"
#include <opencv2/imgproc.hpp>
#include <cmath>
#include <stdexcept>

/// <summary>将 VM 模型映射到节点使用的建模、擦除与搜索协议。</summary>
class CShapeMatchCV {
    /// <summary>模板灰度图与当前有效掩膜，用于角度变化和特征擦除后重建。</summary>
    cv::Mat image_, mask_;
    /// <summary>最近一次成功建模使用的参数。</summary>
    CContourMatchVM::Parameters parameters_;
    /// <summary>当前有效模型及其定位基准。</summary>
    CContourMatchVM model_;
    cv::Point2d origin_;

    /// <summary>先构建候选模型，失败时保留已生效的模型。</summary>
    bool rebuild(const cv::Mat& image, const cv::Mat& mask,
                 const CContourMatchVM::Parameters& parameters, std::string& message) {
        CContourMatchVM candidate;
        if (!candidate.createModel(image, mask, parameters, message))
            return false;

        const auto bounds = cv::boundingRect(mask);
        origin_ = {bounds.x + bounds.width * .5, bounds.y + bounds.height * .5};
        model_ = std::move(candidate);
        image_ = image;
        mask_ = mask;
        parameters_ = parameters;
        return true;
    }

public:
    /// <summary>每个输出匹配的横向和纵向比例。</summary>
    std::vector<cv::Point2d> scales;

    /// <summary>应用 VM 后端支持的建模与搜索参数。</summary>
    void configure(int version, double scaleX, double scaleY, double, double length, int timeout) {
        if (version != 3 || !std::isfinite(length) || length < 0 || length > 10000)
            throw std::invalid_argument("VM 轮廓匹配算法参数无效。");
        parameters_.scaleToleranceX = scaleX;
        parameters_.scaleToleranceY = scaleY;
        parameters_.minContourLength = cvRound(length);
        parameters_.timeoutMs = timeout;
    }

    /// <summary>裁剪模板区域并保留其原始像素，使用单阈值建模。</summary>
    bool createModel(const cv::Mat& image, int x, int y, int w, int h, int levels,
        double start, double end, double, const std::string& metric, double contrast,
        double minContrast, int, const cv::Mat& mask, std::string& message) {
        const cv::Rect roi(x, y, w, h);
        if (w < 8 || h < 8 || (roi & cv::Rect(0, 0, image.cols, image.rows)) != roi) {
            message = "模板区域无效。";
            return false;
        }

        auto parameters = parameters_;
        parameters.numLevels = levels;
        parameters.angleStart = start;
        parameters.angleEnd = end;
        parameters.automaticThreshold = false;
        parameters.threshold = cvRound(contrast);
        parameters.searchThresholdMode = 1;
        parameters.searchThreshold = cvRound(minContrast);
        parameters.polarity = metric.find("ignore") == std::string::npos;
        const cv::Mat selected = mask.empty()
            ? cv::Mat(h, w, CV_8U, cv::Scalar(255)) : mask(roi).clone();
        return rebuild(image(roi).clone(), selected, parameters, message);
    }

    /// <summary>通过模板局部掩膜擦除特征，保留原始图像。</summary>
    bool eraseFeatures(const cv::Mat& erased, std::string& message) {
        if (!hasModel() || erased.size() != mask_.size() || erased.type() != CV_8U) {
            message = "擦除掩膜尺寸无效。";
            return false;
        }
        cv::Mat selected = mask_.clone();
        selected.setTo(0, erased);
        return rebuild(image_, selected, parameters_, message);
    }

    /// <summary>运行 VM 搜索并转换为节点约定的 ROI 中心、尺度和角度。</summary>
    bool find(const cv::Mat& image, double start, double end, double score, int count,
        double overlap, bool, int levels, int, std::string& message,
        std::vector<cv::Point2d>& centers, std::vector<double>& angles,
        std::vector<double>& scores, std::vector<double>& widths, std::vector<double>& heights) {
        scales.clear();
        if (!hasModel()) {
            message = "请先创建模板。";
            return false;
        }
        if (parameters_.angleStart != start || parameters_.angleEnd != end
            || (levels > 0 && parameters_.numLevels != levels)) {
            auto parameters = parameters_;
            parameters.angleStart = start;
            parameters.angleEnd = end;
            if (levels > 0) parameters.numLevels = levels;
            if (!rebuild(image_, mask_, parameters, message)) return false;
        }

        std::vector<CContourMatchVM::Match> matches;
        if (!model_.find(image, score, count, overlap, matches, message))
            return false;

        for (const auto& match : matches) {
            const double radians = match.angle * CV_PI / 180;
            const double dx = (image_.cols * .5 - origin_.x) * match.scaleX;
            const double dy = (image_.rows * .5 - origin_.y) * match.scaleY;
            centers.push_back(match.center + cv::Point2d(std::cos(radians) * dx - std::sin(radians) * dy,
                                                        std::sin(radians) * dx + std::cos(radians) * dy));
            angles.push_back(match.angle);
            scores.push_back(match.score);
            widths.push_back(image_.cols * match.scaleX);
            heights.push_back(image_.rows * match.scaleY);
            scales.emplace_back(match.scaleX, match.scaleY);
        }
        return true;
    }

    /// <summary>获取当前模板有效状态。</summary>
    bool hasModel() const { return model_.hasModel(); }

    /// <summary>释放模型及其模板像素和掩膜。</summary>
    void clear() { model_.clear(); image_.release(); mask_.release(); scales.clear(); }

    /// <summary>返回实际使用的建模阈值。</summary>
    double modelContrast() const { return parameters_.threshold; }

    /// <summary>展开 ROI 局部轮廓点供编辑器显示。</summary>
    std::vector<cv::Point2f> modelFeatures() const {
        std::vector<cv::Point2f> points;
        for (const auto& path : modelContours())
            for (const auto& point : path)
                points.emplace_back(point);
        return points;
    }

    /// <summary>提供 ROI 局部有序轮廓。</summary>
    const CContourMatchVM::Contours& modelContours() const { return model_.templateContours(); }
};
