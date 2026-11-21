using System.Collections.Generic;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>四棱镜剥皮专用解析器，负责六项固定测量及四面结果原图坐标还原。</summary>
    public static class FourPrismStripParse
    {
        /// <summary>创建四棱镜剥皮节点内置的六项检测配置。</summary>
        public static List<DetectItemInfo> CreateDefaultDetectItems()
        {
            return new List<DetectItemInfo>
            {
                Item("防水栓面积", "0", "99999999"),
                Item("飞胶", "0", "0", true),
                Item("线芯长度", "0", "99999999"),
                Item("线芯宽度", "0", "99999999"),
                Item("胶皮长度", "0", "99999999"),
                Item("胶皮宽度", "0", "99999999")
            };
        }

        /// <summary>解析四个棱镜面的全部六项检测结果，并把结果仿射回原图。</summary>
        public static void Parse(List<DetResult> results, NodeParamTDAI param, Process process, ref NodeResultTDAI nodeResult)
        {
            param.FourPrismStripDetectItems = FourPrismTerminalParse.ResolveCurrentDetectItems(
                param.CurDetectItemName, param.FourPrismStripDetectItems, CreateDefaultDetectItems);
            UpgradeDisplayKeys(param.FourPrismStripDetectItems);

            RL12Parse.Parse(results, results == null ? 0 : results.Count, param, process, ref nodeResult);
            FourPrismTerminalParse.RemoveRangeSuffixes(nodeResult.AlgorithmResult.Texts);
            FourPrismTerminalParse.TransformRectangles(
                nodeResult.AlgorithmResult.Rects, param.FourPrismInverseTransforms);
            foreach (List<ColorRotatedRect> rectangles in nodeResult.AlgorithmResult.RectsNgMap.Values)
                FourPrismTerminalParse.TransformRectangles(rectangles, param.FourPrismInverseTransforms);
        }

        /// <summary>创建固定检测项。</summary>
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

        /// <summary>把中文配置名升级为剥皮专用稳定键，避免与其它模型的宽高定义互相影响。</summary>
        private static void UpgradeDisplayKeys(IEnumerable<DetectItemInfo> items)
        {
            foreach (DetectItemInfo item in items)
            {
                if (item == null)
                    continue;
                switch (item.Name)
                {
                    case "防水栓面积":
                    case "DetectItem.WaterproofPlugArea":
                        item.Name = "DetectItem.FourPrismStripWaterproofPlugArea";
                        break;
                    case "线芯长度":
                    case "DetectItem.CoreLength":
                        item.Name = "DetectItem.FourPrismStripCoreLength";
                        break;
                    case "线芯宽度":
                    case "DetectItem.CoreHeight":
                        item.Name = "DetectItem.FourPrismStripCoreWidth";
                        break;
                    case "胶皮长度":
                    case "DetectItem.RubberLength":
                        item.Name = "DetectItem.FourPrismStripRubberLength";
                        break;
                    case "胶皮宽度":
                        item.Name = "DetectItem.FourPrismStripRubberWidth";
                        break;
                }
            }
        }
    }
}
