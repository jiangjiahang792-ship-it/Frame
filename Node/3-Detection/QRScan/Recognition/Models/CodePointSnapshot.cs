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
/// 表示识别码角点的可序列化坐标。
/// </summary>
public sealed class CodePointSnapshot
{
    /// <summary>
    /// 角点 X 坐标。
    /// </summary>
    public float X { get; set; }

    /// <summary>
    /// 角点 Y 坐标。
    /// </summary>
    public float Y { get; set; }

    /// <summary>
    /// 从 OpenCV 浮点坐标创建快照。
    /// </summary>
    /// <param name="point">OpenCV 浮点坐标。</param>
    /// <returns>坐标快照。</returns>
    public static CodePointSnapshot FromPoint(Point2f point)
    {
        return new CodePointSnapshot
        {
            X = point.X,
            Y = point.Y,
        };
    }

    /// <summary>
    /// 转换为 OpenCV 浮点坐标。
    /// </summary>
    /// <returns>OpenCV 浮点坐标。</returns>
    public Point2f ToPoint()
    {
        return new Point2f(X, Y);
    }
}


