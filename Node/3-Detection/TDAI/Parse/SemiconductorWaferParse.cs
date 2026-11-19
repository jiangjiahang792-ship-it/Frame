using System;
using System.Collections.Generic;
using System.Drawing;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>
    /// 半导体晶圆单类 OBB 模型解析器，将类别 0（black_square）的检出数作为数量型检测结果。
    /// </summary>
    public static class SemiconductorWaferParse
    {
        /// <summary>
        /// 解析晶圆黑色方块数量，并生成数量判定、旋转框和流程统计结果。
        /// </summary>
        /// <param name="results">已经还原到原图坐标的 OBB 检测结果。</param>
        /// <param name="param">当前 AI 节点参数。</param>
        /// <param name="process">接收 OK/NG 数量统计的所属流程。</param>
        /// <param name="nodeResult">接收本次算法结果的节点结果。</param>
        public static void Parse(
            List<ObbResult> results,
            NodeParamTDAI param,
            Process process,
            ref NodeResultTDAI nodeResult)
        {
            if (param == null) throw new ArgumentNullException(nameof(param));
            if (process == null) throw new ArgumentNullException(nameof(process));
            if (nodeResult == null) throw new ArgumentNullException(nameof(nodeResult));
            if (string.IsNullOrWhiteSpace(param.CurDetectItemName) ||
                !Solution.Instance.DetectItemDic.TryGetValue(param.CurDetectItemName, out List<DetectItemInfo> items) ||
                items == null)
            {
                throw new InvalidOperationException("半导体晶圆检测项配置不存在，请先导入并选择检测项模板。");
            }

            List<ObbResult> blackSquares = new List<ObbResult>();
            foreach (ObbResult result in results ?? new List<ObbResult>())
            {
                if (result.class_id == 0 && result.width > 0F && result.height > 0F)
                    blackSquares.Add(result);
            }

            nodeResult.AlgorithmResult = new AlgorithmResult();
            HashSet<string> addedRectKeys = new HashSet<string>();
            bool hasEnabledItem = false;
            bool allOk = true;
            int number = 0;
            foreach (DetectItemInfo item in items)
            {
                if (item == null || !item.Enable) continue;
                if (item.Name != "黑色方块数量")
                {
                    throw new InvalidOperationException(
                        "半导体晶圆检测模型不支持检测项：" + ParseCommon.GetDisplayName(item.Name));
                }

                hasEnabledItem = true;
                item.IsCountItem = true;
                int count = blackSquares.Count;
                bool isOk = ParseCommon.IsValueWithinLimits(item, count);
                allOk &= isOk;
                SingleDetectResult singleResult = new SingleDetectResult
                {
                    Name = item.Name,
                    Value = count.ToString(),
                    IsOk = isOk
                };
                nodeResult.AlgorithmResult.DetectResults[item.Name] =
                    new List<SingleDetectResult> { singleResult };
                ParseCommon.SetDetectItemCurValue(ref param, item.Name, singleResult.Value);
                nodeResult.AlgorithmResult.Texts.Add(new ColorText(
                    $"{++number}. {item.Name}: {singleResult.Value}",
                    isOk ? Color.Green : Color.Red));

                // 数量是整帧判定，但现有有效框仍按本项结果着色，保持当前 TDAI 数量模型的显示习惯。
                foreach (ObbResult result in blackSquares)
                {
                    ParseCommon.AddRect(addedRectKeys, new RotatedRect(result), isOk, ref nodeResult);
                }
            }

            if (!hasEnabledItem)
                throw new InvalidOperationException("半导体晶圆检测项模板中没有启用的检测项。");

            if (allOk) process.OKNumber++;
            else process.NGNumber++;
        }
    }
}
