using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>4棱镜端子专用解析入口，复用RL十二类测量规则并把四面结果映射回原图。</summary>
    public static class FourPrismTerminalParse
    {
        /// <summary>匹配公共RL解析器生成的中、英、日范围值后缀。</summary>
        private static readonly Regex RangeSuffixRegex = new Regex(
            @"\s+(?:范围值|Range|範囲):\s*\[[^\]]*\]\s*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>不同棱镜面的临时坐标间隔，必须大于客户端可能使用的单幅图像宽度。</summary>
        public const int FaceCoordinateStride = 100000;

        /// <summary>创建不依赖外部文件的十二项固定检测配置。</summary>
        public static List<DetectItemInfo> CreateDefaultDetectItems()
        {
            return new List<DetectItemInfo>
            {
                Item("飞丝", "0", "0", true),
                Item("防水栓面积", "0", "99999999"),
                Item("前铆脚露线芯长度", "0", "99999999"),
                Item("前铆脚露线芯宽度", "0", "99999999"),
                Item("前铆脚露线芯面积", "0", "99999999"),
                Item("前铆脚面积", "0", "99999999"),
                Item("后铆脚面积", "0", "99999999"),
                Item("后铆脚露线芯长度", "0", "99999999"),
                Item("后铆脚露线芯宽度", "0", "99999999"),
                Item("后铆脚露线芯面积", "0", "99999999"),
                Item("咬胶占比", "0", "100"),
                Item("飞胶", "0", "0", true)
            };
        }

        /// <summary>解析四面检测结果，并将解析器生成的全部矩形仿射回原图坐标。</summary>
        public static void Parse(List<DetResult> results, NodeParamTDAI param, Process process, ref NodeResultTDAI nodeResult)
        {
            param.FourPrismDetectItems = ResolveCurrentDetectItems(
                param.CurDetectItemName, param.FourPrismDetectItems, CreateDefaultDetectItems);
            UpgradeLegacyDisplayKeys(param.FourPrismDetectItems);

            RL12Parse.Parse(results, results == null ? 0 : results.Count, param, process, ref nodeResult);
            RemoveRangeSuffixes(nodeResult.AlgorithmResult.Texts);
            TransformRectangles(nodeResult.AlgorithmResult.Rects, param.FourPrismInverseTransforms);
            foreach (List<ColorRotatedRect> rectangles in nodeResult.AlgorithmResult.RectsNgMap.Values)
                TransformRectangles(rectangles, param.FourPrismInverseTransforms);
        }

        /// <summary>移除四棱镜结果文本后的范围值，仅保留检测项名称和当前值。</summary>
        /// <param name="texts">公共RL解析器生成的彩色文本集合。</param>
        internal static void RemoveRangeSuffixes(IList<ColorText> texts)
        {
            if (texts == null)
                return;

            foreach (ColorText text in texts)
            {
                if (!string.IsNullOrEmpty(text?.Text))
                    text.Text = RangeSuffixRegex.Replace(text.Text, string.Empty);
            }
        }

        /// <summary>取得运行时当前检测项，优先保留手动调参已经写入方案的启用状态和上下限。</summary>
        /// <param name="configurationName">节点当前检测项配置名。</param>
        /// <param name="nodeItems">节点参数中保存的回退列表。</param>
        /// <param name="defaultFactory">缺少历史配置时使用的默认模板工厂。</param>
        /// <returns>本次运行应使用的检测项列表。</returns>
        internal static List<DetectItemInfo> ResolveCurrentDetectItems(
            string configurationName,
            List<DetectItemInfo> nodeItems,
            Func<List<DetectItemInfo>> defaultFactory)
        {
            if (!string.IsNullOrWhiteSpace(configurationName) &&
                Solution.Instance.DetectItemDic != null &&
                Solution.Instance.DetectItemDic.TryGetValue(configurationName, out List<DetectItemInfo> currentItems) &&
                currentItems != null && currentItems.Count > 0)
            {
                return currentItems;
            }

            List<DetectItemInfo> resolvedItems = nodeItems != null && nodeItems.Count > 0
                ? nodeItems
                : defaultFactory();
            if (!string.IsNullOrWhiteSpace(configurationName))
            {
                if (Solution.Instance.DetectItemDic == null)
                    Solution.Instance.DetectItemDic = new Dictionary<string, List<DetectItemInfo>>();
                Solution.Instance.DetectItemDic[configurationName] = resolvedItems;
            }
            return resolvedItems;
        }

        /// <summary>迁移首版4棱镜节点已保存的公共内部键，恢复需求定义的“宽度”和“防水栓面积”名称。</summary>
        private static void UpgradeLegacyDisplayKeys(IEnumerable<DetectItemInfo> items)
        {
            foreach (DetectItemInfo item in items)
            {
                if (item == null)
                    continue;
                switch (item.Name)
                {
                    case "DetectItem.FrontRivetCoreHeight":
                        item.Name = "DetectItem.FrontRivetCoreWidth";
                        break;
                    case "DetectItem.BackRivetCoreHeight":
                        item.Name = "DetectItem.BackRivetCoreWidth";
                        break;
                    case "DetectItem.ForwardWaterproofPlugArea":
                        item.Name = "DetectItem.WaterproofPlugArea";
                        break;
                }
            }
        }

        /// <summary>创建一个固定检测项。</summary>
        private static DetectItemInfo Item(string name, string minimum, string maximum, bool isCount = false)
        {
            return new DetectItemInfo
            {
                Name = name,
                MinValue = minimum,
                MaxValue = maximum,
                Enable = true,
                IsCountItem = isCount,
                CurValue = "0"
            };
        }

        /// <summary>把带临时面偏移的矩形中心、角度映射回原图。</summary>
        internal static void TransformRectangles(IList<ColorRotatedRect> rectangles, IReadOnlyList<double[]> transforms)
        {
            if (rectangles == null || transforms == null)
                return;

            for (int i = 0; i < rectangles.Count; i++)
            {
                ColorRotatedRect colored = rectangles[i];
                RotatedRect source = colored.RotatedRect;
                int faceIndex = Math.Max(0, Math.Min(3, (int)(source.center.x / FaceCoordinateStride)));
                if (faceIndex >= transforms.Count || transforms[faceIndex] == null || transforms[faceIndex].Length != 6)
                    continue;

                double[] matrix = transforms[faceIndex];
                float localX = source.center.x - faceIndex * FaceCoordinateStride;
                float localY = source.center.y;
                float targetX = (float)(matrix[0] * localX + matrix[1] * localY + matrix[2]);
                float targetY = (float)(matrix[3] * localX + matrix[4] * localY + matrix[5]);
                float angle = source.angle + (float)(Math.Atan2(matrix[3], matrix[0]) * 180D / Math.PI);
                colored.RotatedRect = new RotatedRect
                {
                    center = new Point2f(targetX, targetY),
                    size = source.size,
                    angle = angle
                };
            }
        }
    }
}
