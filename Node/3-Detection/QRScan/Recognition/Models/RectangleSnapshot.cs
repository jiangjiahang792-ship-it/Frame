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
/// 以可序列化方式保存 OpenCV 矩形区域。
/// </summary>
public sealed class RectangleSnapshot
{
    /// <summary>
    /// 矩形左上角 X 坐标。
    /// </summary>
    public int X { get; set; }

    /// <summary>
    /// 矩形左上角 Y 坐标。
    /// </summary>
    public int Y { get; set; }

    /// <summary>
    /// 矩形宽度。
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// 矩形高度。
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// 从 OpenCV 矩形创建可序列化快照。
    /// </summary>
    /// <param name="rect">OpenCV 图像坐标矩形。</param>
    /// <returns>矩形快照。</returns>
    public static RectangleSnapshot FromRect(Rect rect)
    {
        return new RectangleSnapshot
        {
            X = rect.X,
            Y = rect.Y,
            Width = rect.Width,
            Height = rect.Height,
        };
    }

    /// <summary>
    /// 转换为 OpenCV 矩形。
    /// </summary>
    /// <returns>OpenCV 图像坐标矩形。</returns>
    public Rect ToRect()
    {
        return new Rect(X, Y, Width, Height);
    }
}


