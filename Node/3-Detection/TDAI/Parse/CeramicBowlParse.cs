using Logger;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>
    /// 陶瓷碗九类目标检测结果解析器，负责中文检测项映射和检测框面积判定。
    /// </summary>
    public static class CeramicBowlParse
    {
        /// <summary>
        /// 模型类别编号对应的中文检测项，顺序必须与陶瓷碗模型训练类别保持一致。
        /// </summary>
        private static readonly string[] ClassNames =
        {
            "碗正面",
            "碗底",
            "碗外侧面",
            "缺口",
            "铁屑",
            "裂纹",
            "凸起",
            "印刷不良",
            "其他不良"
        };

        /// <summary>
        /// 三个主体类别编号；主体目标面积越界时保留结果并判为不合格。
        /// </summary>
        private static readonly HashSet<int> MainClassIds = new HashSet<int> { 0, 1, 2 };

        /// <summary>
        /// 解析陶瓷碗模型结果，并把面积、矩形框和中文判定写入通用算法结果。
        /// </summary>
        /// <param name="results">模型输出的目标集合。</param>
        /// <param name="param">当前AI节点参数。</param>
        /// <param name="process">当前运行流程，用于更新相机独立产能计数。</param>
        /// <param name="nodeResult">待写入的AI节点结果。</param>
        public static void Parse(
            List<DetResult> results,
            NodeParamTDAI param,
            Process process,
            ref NodeResultTDAI nodeResult)
        {
            if (nodeResult == null)
                nodeResult = new NodeResultTDAI();

            List<DetectItemInfo> detectItems = GetDetectItems(param);
            List<ParsedTarget> parsedTargets = new List<ParsedTarget>();

            foreach (DetResult result in results ?? new List<DetResult>())
            {
                if (result.ClassId < 0 || result.ClassId >= ClassNames.Length)
                {
                    LogHelper.AddLog(
                        MsgLevel.Warn,
                        $"陶瓷碗模型返回未知类别编号：{result.ClassId}，已跳过该结果。",
                        true);
                    continue;
                }

                string className = ClassNames[result.ClassId];
                DetectItemInfo detectItem = detectItems?.Find(item => item.Name == className);
                bool areaQualified = detectItem == null || IsAreaQualified(result.Box, detectItem, param);

                // 缺陷面积范围用于过滤无效小框；主体面积越界则必须保留并报告不合格。
                if (!areaQualified && !MainClassIds.Contains(result.ClassId))
                    continue;

                parsedTargets.Add(new ParsedTarget(result, className, areaQualified));
            }

            UpdateCurrentAreas(parsedTargets, detectItems, param);

            bool hasDefect = false;
            Dictionary<string, int> indexes = new Dictionary<string, int>();
            foreach (ParsedTarget target in parsedTargets.OrderBy(item => item.Result.ClassId))
            {
                DetectItemInfo detectItem = detectItems?.Find(item => item.Name == target.ClassName);
                if (detectItem != null && !detectItem.Enable)
                    continue;

                indexes.TryGetValue(target.ClassName, out int currentIndex);
                currentIndex++;
                indexes[target.ClassName] = currentIndex;

                bool isDefectClass = target.Result.ClassId >= 3;
                bool isQualified = !isDefectClass && target.AreaQualified;
                hasDefect |= !isQualified;

                if (!nodeResult.AlgorithmResult.DetectResults.TryGetValue(
                    target.ClassName,
                    out List<SingleDetectResult> classResults))
                {
                    classResults = new List<SingleDetectResult>();
                    nodeResult.AlgorithmResult.DetectResults[target.ClassName] = classResults;
                }

                string areaText = FormatArea(target.Result.Box, param);
                classResults.Add(new SingleDetectResult(target.ClassName, areaText, isQualified));
                nodeResult.AlgorithmResult.Rects.Add(new ColorRotatedRect(
                    target.Result.Box,
                    isQualified ? Color.Green : Color.Red));
                nodeResult.AlgorithmResult.Texts.Add(new ColorText(
                    $"{target.ClassName}{currentIndex}：{(isQualified ? "合格" : "不合格")}，面积：{areaText}{GetAreaUnit(param)}",
                    isQualified ? Color.Green : Color.Red));
            }

            nodeResult.AlgorithmResult.IsAllOk = !hasDefect;
            UpdateCapacity(process, nodeResult, hasDefect);
        }

        /// <summary>
        /// 获取节点独立检测项副本；旧方案没有副本时回退到方案检测项字典。
        /// </summary>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>当前生效的中文检测项列表；未配置时返回空值。</returns>
        private static List<DetectItemInfo> GetDetectItems(NodeParamTDAI param)
        {
            List<DetectItemInfo> items = null;
            if (param != null &&
                Solution.Instance.DetectItemDic != null)
            {
                Solution.Instance.DetectItemDic.TryGetValue(param.CurDetectItemName, out items);
            }

            if (items != null)
                ParseCommon.NormalizeDetectItems(items);
            return items;
        }

        /// <summary>
        /// 把每个检测项当前帧的目标面积写入“当前值”列。
        /// </summary>
        /// <param name="targets">通过类别和面积过滤后的目标。</param>
        /// <param name="items">当前检测项列表。</param>
        /// <param name="param">当前AI节点参数。</param>
        private static void UpdateCurrentAreas(
            List<ParsedTarget> targets,
            List<DetectItemInfo> items,
            NodeParamTDAI param)
        {
            if (items == null || param == null)
                return;

            foreach (DetectItemInfo item in items)
            {
                List<ParsedTarget> itemTargets = targets
                    .Where(target => target.ClassName == item.Name)
                    .ToList();
                string value = itemTargets.Count == 0
                    ? "0"
                    : string.Join(";", itemTargets.Select((target, index) =>
                        $"{index + 1}:{FormatArea(target.Result.Box, param)}"));
                ParseCommon.SetDetectItemCurValue(ref param, item.Name, value);
            }
        }

        /// <summary>
        /// 判断检测框面积是否满足检测项的可选上下限。
        /// </summary>
        /// <param name="box">模型输出检测框。</param>
        /// <param name="item">面积上下限检测项。</param>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>面积在有效范围内时返回真。</returns>
        private static bool IsAreaQualified(OpenCvSharp.Rect box, DetectItemInfo item, NodeParamTDAI param)
        {
            double area = GetArea(box, param);
            bool lowerQualified = !TryParsePositive(item.MinValue, out double minimum) || area >= minimum;
            bool upperQualified = !TryParsePositive(item.MaxValue, out double maximum) || area <= maximum;
            return lowerQualified && upperQualified;
        }

        /// <summary>
        /// 尝试读取大于零的面积边界，零值和无效文本表示不限制。
        /// </summary>
        /// <param name="text">待读取的边界文本。</param>
        /// <param name="value">读取后的正数。</param>
        /// <returns>读取到有效正数时返回真。</returns>
        private static bool TryParsePositive(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0;
        }

        /// <summary>
        /// 计算检测框面积；启用物理换算时使用线性比例的平方。
        /// </summary>
        /// <param name="box">模型输出检测框。</param>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>像素平方面积或平方毫米面积。</returns>
        private static double GetArea(OpenCvSharp.Rect box, NodeParamTDAI param)
        {
            double area = (double)box.Width * box.Height;
            return IsPhysicalConversionEnabled(param) ? area * param.Scale * param.Scale : area;
        }

        /// <summary>
        /// 格式化检测框面积，物理面积保留三位小数。
        /// </summary>
        /// <param name="box">模型输出检测框。</param>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>用于界面显示的面积文本。</returns>
        private static string FormatArea(OpenCvSharp.Rect box, NodeParamTDAI param)
        {
            return GetArea(box, param).ToString(
                IsPhysicalConversionEnabled(param) ? "F3" : "0",
                CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 获取当前面积显示单位。
        /// </summary>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>平方毫米或像素平方中文单位。</returns>
        private static string GetAreaUnit(NodeParamTDAI param)
        {
            return IsPhysicalConversionEnabled(param) ? "平方毫米" : "像素平方";
        }

        /// <summary>
        /// 判断当前节点是否启用有效物理比例换算。
        /// </summary>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>启用换算且比例大于零时返回真。</returns>
        private static bool IsPhysicalConversionEnabled(NodeParamTDAI param)
        {
            return param != null && param.NeedConvert && param.Scale > 0;
        }

        /// <summary>
        /// 更新当前相机流程的合格、不合格和总产能数量。
        /// </summary>
        /// <param name="process">当前运行流程。</param>
        /// <param name="nodeResult">待追加产能文字的节点结果。</param>
        /// <param name="hasDefect">当前结果是否存在不合格项。</param>
        private static void UpdateCapacity(Process process, NodeResultTDAI nodeResult, bool hasDefect)
        {
            if (process == null)
                return;

            if (hasDefect)
                process.NGNumber++;
            else
                process.OKNumber++;

            nodeResult.AlgorithmResult.Texts.Add(new ColorText(
                $"产能数量：{process.OKNumber + process.NGNumber}，合格品：{process.OKNumber}，不合格品：{process.NGNumber}",
                hasDefect ? Color.Red : Color.Lime));
        }

        /// <summary>
        /// 单个已解析陶瓷碗目标，保存中文类别和面积判定结果。
        /// </summary>
        private sealed class ParsedTarget
        {
            /// <summary>
            /// 初始化单个已解析目标。
            /// </summary>
            /// <param name="result">模型目标。</param>
            /// <param name="className">中文类别名称。</param>
            /// <param name="areaQualified">面积是否合格。</param>
            public ParsedTarget(DetResult result, string className, bool areaQualified)
            {
                Result = result;
                ClassName = className;
                AreaQualified = areaQualified;
            }

            /// <summary>模型原始目标。</summary>
            public DetResult Result { get; }

            /// <summary>中文检测项名称。</summary>
            public string ClassName { get; }

            /// <summary>检测框面积是否位于配置范围内。</summary>
            public bool AreaQualified { get; }
        }
    }
}
