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
/// 表示工业 DPM 模块网格恢复后的解码结果。
/// </summary>
public sealed class DpmGridDecodeResult
{
    /// <summary>
    /// 获取或设置解码后的文本内容。
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置码区在输入图像坐标系中的四个角点。
    /// </summary>
    public IReadOnlyList<Point2f> Corners { get; set; } = Array.Empty<Point2f>();

    /// <summary>
    /// 获取或设置恢复出的 Data Matrix 行数。
    /// </summary>
    public int Rows { get; set; }

    /// <summary>
    /// 获取或设置恢复出的 Data Matrix 列数。
    /// </summary>
    public int Columns { get; set; }

    /// <summary>
    /// 获取或设置定位边匹配分数。
    /// </summary>
    public double FinderScore { get; set; }
}


