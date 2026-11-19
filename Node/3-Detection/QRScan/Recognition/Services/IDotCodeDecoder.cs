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
/// 定义可插拔的 DotCode 专用解码后端。
/// </summary>
public interface IDotCodeDecoder : IDisposable
{
    /// <summary>
    /// 识别图像中的全部 GS1 DotCode。
    /// </summary>
    /// <param name="image">当前 ROI 或全图 BGR 图像。</param>
    /// <param name="timeoutMilliseconds">本次调用可使用的最大毫秒数。</param>
    /// <param name="cancellationToken">识别总任务的取消令牌。</param>
    /// <returns>识别结果、超时状态或后端错误。</returns>
    DotCodeDecodeOutcome DecodeAll(
        Mat image,
        int timeoutMilliseconds,
        CancellationToken cancellationToken);
}


