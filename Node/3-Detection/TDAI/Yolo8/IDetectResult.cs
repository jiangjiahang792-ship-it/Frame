using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using OpenCvSharp;
using Point = OpenCvSharp.Point;

namespace TDJS_Vision.Node._3_Detection.TDAI.Yolo8
{
    /// <summary>
    /// 分类模型的单个类别结果。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ClsResult
    {
        /// <summary>类别编号。</summary>
        public int ClassId;

        /// <summary>分类分数。</summary>
        public float Score;
    }

    // 定义DetResult结构体
    [StructLayout(LayoutKind.Sequential)]
    public struct DetResult
    {
        public int ClassId;
        public float Score;
        public Rect Box;
    }
    // 定义 ObbResult 结构体
    [StructLayout(LayoutKind.Sequential)]
    public struct ObbResult
    {
        public float center_x;
        public float center_y;
        public float width;
        public float height;
        public float angle;
        public int class_id;
        public float confidence;
    }

    // 定义 PoseResult 结构体
    [StructLayout(LayoutKind.Sequential)]
    public struct PoseResult
    {
        public List<Rect> Boxs;
        public List<Point> KeyPoints;
    }

    // 定义 SegResult 结构体
    [StructLayout(LayoutKind.Sequential)]
    public struct SegResult
    {
        public int ClassId;
        public float Score;
        public Rect Rect;
        public Box Box;
        /// <summary>真实掩膜几何，未提取或掩膜为空时为null，不能用检测框替代。</summary>
        public SegMaskGeometry MaskGeometry;
    }
    /// <summary>
    /// SEG模型的不规则框
    /// </summary>
    public struct Box
    {
        public PointF TopLeft;
        public PointF TopRight;
        public PointF BottomLeft;
        public PointF BottomRight;

        public Box(PointF topLeft, PointF topRight, PointF bottomLeft, PointF bottomRight)
        {
            TopLeft = topLeft;
            TopRight = topRight;
            BottomLeft = bottomLeft;
            BottomRight = bottomRight;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RotatedRect
    {
        public Point2f center;
        public Size2f size;
        public float angle;

        // 构造函数，从Rect对象初始化RotatedRect
        public RotatedRect(Rect rect, float angle = 0)
        {
            // 初始化中心点为Rect的中心
            this.center = new Point2f(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);

            // 初始化尺寸为Rect的宽度和高度
            this.size = new Size2f(rect.Width, rect.Height);

            // 使用传入的角度，或者默认为0度
            this.angle = angle;
        }
        public RotatedRect(ObbResult obbResult)
        {
            // 初始化中心点为Rect的中心
            this.center = new Point2f(obbResult.center_x, obbResult.center_y);

            // 初始化尺寸为Rect的宽度和高度
            this.size = new Size2f(obbResult.width, obbResult.height);

            // 使用传入的角度，或者默认为0度
            this.angle = obbResult.angle;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point2f
    {
        public float x;
        public float y;
        public Point2f(float x, float y) 
        {
            this.x = x;
            this.y = y;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Size2f
    {
        public float width;
        public float height;
        public Size2f(float w, float h)
        {
            this.width = w;
            this.height = h;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RotatedRectResult
    {
        public float center_x;
        public float center_y;
        public float width;
        public float height;
        public float angle;
        public int class_id;
        public float confidence;
    }
}
