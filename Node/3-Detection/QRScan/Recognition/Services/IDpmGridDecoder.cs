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
/// 定义工业 Data Matrix DPM 模块网格恢复解码接口。
/// </summary>
public interface IDpmGridDecoder
{
    /// <summary>
    /// 尝试从图像中定位全部 DPM 码、恢复标准模块网格并逐个解码。
    /// </summary>
    /// <param name="image">待识别的 BGR 图像或 ROI 图像。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>按图像从上到下、从左到右排列的解码结果集合。</returns>
    IReadOnlyList<DpmGridDecodeResult> DecodeAll(Mat image, CancellationToken cancellationToken);
}


