#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace QRCodeRecognitionDemo.Models;

/// <summary>
/// 表示单个一维码或二维码识别结果。
/// </summary>
public sealed class BarcodeRecognitionItem
{
    /// <summary>
    /// 结果序号，从 1 开始。
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    /// 码制类型，例如 QR Code、Data Matrix、Aztec 或 PDF417。
    /// </summary>
    public string CodeType { get; set; } = "QR Code";

    /// <summary>
    /// 解码出的文本内容。
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// 命中结果来自的图像处理流水线。
    /// </summary>
    public string PipelineName { get; set; } = string.Empty;

    /// <summary>
    /// 用于后续扩展第三方解码器或相机 SDK 的引擎名称。
    /// </summary>
    public string EngineName { get; set; } = "OpenCV QRCodeDetector";

    /// <summary>
    /// 图像坐标系下的最小外接矩形。
    /// </summary>
    public RectangleSnapshot BoundingBox { get; set; } = new();

    /// <summary>
    /// 图像坐标系下的四个码区域角点。
    /// </summary>
    public List<CodePointSnapshot> Corners { get; set; } = new();
}


