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
/// 表示一次 DotCode 专用后端的完整解码结果。
/// </summary>
public sealed class DotCodeDecodeOutcome
{
    /// <summary>
    /// 已成功解码的 DotCode 列表。
    /// </summary>
    public List<DotCodeDecodeItem> Items { get; } = new();

    /// <summary>
    /// 本次识别是否由解码器内部超时终止。
    /// </summary>
    public bool IsTimedOut { get; set; }

    /// <summary>
    /// 后端不可用或调用失败时的中文错误说明。
    /// </summary>
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// 表示单个 DotCode 的解码内容和图像角点。
/// </summary>
public sealed class DotCodeDecodeItem
{
    /// <summary>
    /// DotCode 中解码出的原始文本。
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// DotCode 在当前搜索图像坐标系中的四个角点。
    /// </summary>
    public IReadOnlyList<Point2f> Corners { get; set; } = Array.Empty<Point2f>();
}


