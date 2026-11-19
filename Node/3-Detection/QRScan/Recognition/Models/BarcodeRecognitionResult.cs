#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;

namespace QRCodeRecognitionDemo.Models;

/// <summary>
/// 表示一次多码制条码识别的完整结果。
/// </summary>
public sealed class BarcodeRecognitionResult : IDisposable
{
    /// <summary>
    /// 识别出的一维码和二维码结果列表。
    /// </summary>
    public List<BarcodeRecognitionItem> Items { get; } = new();

    /// <summary>
    /// 本次识别使用的 ROI 区域，空值表示全图识别。
    /// </summary>
    public RectangleSnapshot? SearchRegion { get; set; }

    /// <summary>
    /// 叠加绘制检测框和编号后的可视化图像。
    /// </summary>
    public Mat? VisualizationImage { get; set; }

    /// <summary>
    /// 最后一条预处理流水线生成的二值图，用于诊断低对比图像。
    /// </summary>
    public Mat? DiagnosticBinaryImage { get; set; }

    /// <summary>
    /// 本次识别耗时。
    /// </summary>
    public TimeSpan Elapsed { get; set; }

    /// <summary>
    /// 本次识别是否因超过用户配置的总时限而提前结束。
    /// </summary>
    public bool IsTimedOut { get; set; }

    /// <summary>
    /// 本次识别摘要。
    /// </summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// 释放 OpenCV 图像资源。
    /// </summary>
    public void Dispose()
    {
        VisualizationImage?.Dispose();
        DiagnosticBinaryImage?.Dispose();
    }
}


