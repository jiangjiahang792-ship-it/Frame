using System.Collections.Generic;
using Newtonsoft.Json;
using OpenCvSharp;
using TDJS_Vision.Forms.ShapeDraw;
using TDJS_Vision.Node._4_Measurement.Common;
using QRCodeRecognitionDemo.Models;

namespace TDJS_Vision.Node._3_Detection.QRScan
{
    public class NodeParamQRScan : INodeParam
    {
        /// <summary>
        /// 需要识别的码制；默认自动尝试常见一维码和二维码。
        /// </summary>
        public BarcodeCodeType CodeType { get; set; } = BarcodeCodeType.Automatic;

        /// <summary>
        /// 单次识别总超时，单位为毫秒；旧方案未保存该字段时由界面回退为 1000 毫秒。
        /// </summary>
        public int TimeoutMilliseconds { get; set; } = 1000;

        /// <summary>获取或设置是否仅识别指定的旋转矩形区域。</summary>
        public bool EnableDetectionRegion { get; set; }

        /// <summary>获取或设置是否使用位置修正结果跟随目标。</summary>
        public bool UsePositionCorrection { get; set; }

        /// <summary>获取或设置位置修正订阅节点名称。</summary>
        public string CorrectionText1 { get; set; }

        /// <summary>获取或设置位置修正订阅结果名称。</summary>
        public string CorrectionText2 { get; set; }

        /// <summary>获取或设置旋转区域中心行坐标。</summary>
        public float RegionRow { get; set; }

        /// <summary>获取或设置旋转区域中心列坐标。</summary>
        public float RegionColumn { get; set; }

        /// <summary>获取或设置旋转区域角度，单位为弧度。</summary>
        public float RegionPhi { get; set; }

        /// <summary>获取或设置旋转区域半宽。</summary>
        public float RegionLength1 { get; set; }

        /// <summary>获取或设置旋转区域半高。</summary>
        public float RegionLength2 { get; set; }

        /// <summary>获取或设置绘制 ROI 时的位置修正快照，用于防止坐标重复叠加。</summary>
        public PositionCorrectionInfo RegionCorrectionReference { get; set; }

        /// <summary>
        /// 订阅节点的名称
        /// </summary>
        public string Text1 { get; set; }
        /// <summary>
        /// 订阅节点的属性
        /// </summary>
        public string Text2 { get; set; }
        /// <summary>
        /// 显示更多参数开关
        /// </summary>
        public bool MoreParamsEnable { get; set; }
        /// <summary>
        /// 高斯模糊值
        /// </summary>
        public int GaussianBlur { get; set; }
        /// <summary>
        /// 是否使用直方图均衡化
        /// </summary>
        public bool ISHistogramEqualization { get; set; }
        /// <summary>
        /// 控制对比度限制的阈值
        /// </summary>
        public double ClipLimit { get; set; }
        /// <summary>
        /// 定义了用于计算直方图的局部区域的大小
        /// </summary>
        public Size TileGridSize { get; set; }
        /// <summary>
        /// ROI（反序列化用）
        /// </summary>
        [JsonConverter(typeof(ROIListConverter<ROI>))]
        public List<ROI> ROIs { get; set; }
        
    }
}
