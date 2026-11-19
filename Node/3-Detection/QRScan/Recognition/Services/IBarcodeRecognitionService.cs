#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using QRCodeRecognitionDemo.Models;

namespace QRCodeRecognitionDemo.Services;

/// <summary>
/// 定义多码制条码识别服务接口，便于替换 OpenCV、相机 SDK 或商业解码器实现。
/// </summary>
public interface IBarcodeRecognitionService
{
    /// <summary>
    /// 当前识别服务支持或预留兼容的工业常见一维码和二维码类型。
    /// </summary>
    IReadOnlyList<string> SupportedCodeTypes { get; }

    /// <summary>
    /// 在图像或指定 ROI 中执行条码识别。
    /// </summary>
    /// <param name="image">OpenCV BGR 原图。</param>
    /// <param name="roi">图像坐标系下的 ROI，空值表示全图识别。</param>
    /// <param name="codeType">用户选择的条码类型。</param>
    /// <param name="timeoutMilliseconds">本次识别允许使用的总毫秒数。</param>
    /// <returns>条码识别结果。</returns>
    BarcodeRecognitionResult Recognize(
        Mat image,
        Rect? roi,
        BarcodeCodeType codeType,
        int timeoutMilliseconds = 200);
}


