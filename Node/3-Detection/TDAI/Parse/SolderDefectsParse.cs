using System;
using System.Collections.Generic;
using System.Drawing;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>按当前模型标签解析焊锡顶部和侧面检测结果，保留英文检测项存储键。</summary>
    internal static class SolderDefectsParse
    {
        /// <summary>顶部业务使用的标签集合；此顺序不参与模型类别编号映射。</summary>
        private static readonly string[] TopLabels = { "pad", "line", "solder", "solder_spike", "solder_bridge" };

        /// <summary>侧面业务使用的标签集合；额外模型标签不参与焊锡判定。</summary>
        private static readonly string[] SideLabels = { "pad", "solder", "solder_spike", "solder_bridge", "wire_head" };

        /// <summary>已恢复到原图坐标的单个检测目标。</summary>
        private struct SolderTarget
        {
            /// <summary>模型输出的置信度。</summary>
            public float Score;

            /// <summary>检测框；OBB 保留归一化后的角度和边长。</summary>
            public RotatedRect Box;
        }

        /// <summary>解析顶部 DET 输出；沿用框架现有检测项数量上下限判定。</summary>
        internal static void ParseTop(List<DetResult> results, NodeParamTDAI param, ref NodeResultTDAI nodeResult)
        {
            Parse(results, TopLabels, item => item.ClassId, item => item.Score,
                item => new RotatedRect(item.Box), param, ref nodeResult);
        }

        /// <summary>解析侧面 DET 输出，兼容现场仍使用普通目标检测模型的配置。</summary>
        internal static void ParseSide(List<DetResult> results, NodeParamTDAI param, ref NodeResultTDAI nodeResult)
        {
            Parse(results, SideLabels, item => item.ClassId, item => item.Score,
                item => new RotatedRect(item.Box), param, ref nodeResult);
        }

        /// <summary>解析侧面 OBB 输出，保留框架已归一化的旋转框与 ROI 偏移。</summary>
        internal static void ParseSide(List<ObbResult> results, NodeParamTDAI param, ref NodeResultTDAI nodeResult)
        {
            Parse(results, SideLabels, item => item.class_id, item => item.confidence,
                item => new RotatedRect(item), param, ref nodeResult);
        }

        /// <summary>按标签名称映射当前模型的类别编号，并统一统计、判定和发布结果。</summary>
        private static void Parse<T>(List<T> results, IReadOnlyList<string> businessLabels,
            Func<T, int> getClassId, Func<T, float> getScore, Func<T, RotatedRect> getBox,
            NodeParamTDAI param, ref NodeResultTDAI nodeResult)
        {
            if (param == null) throw new ArgumentNullException(nameof(param));
            if (nodeResult == null) throw new ArgumentNullException(nameof(nodeResult));
            if (string.IsNullOrWhiteSpace(param.CurDetectItemName) ||
                !Solution.Instance.DetectItemDic.TryGetValue(param.CurDetectItemName, out List<DetectItemInfo> items) ||
                items == null)
                throw new InvalidOperationException("焊锡检测项配置不存在，请先选择检测项模板。");

            IReadOnlyList<string> modelLabels = param.AIInputInfo?.ClassNames;
            if (modelLabels == null || modelLabels.Count == 0)
                throw new InvalidOperationException("焊锡模型没有加载类别标签，请检查AI配置和模型文件。");

            ParseCommon.NormalizeDetectItems(items);
            var configuredItems = new Dictionary<string, DetectItemInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (DetectItemInfo item in items)
                if (item != null && !string.IsNullOrWhiteSpace(item.Name))
                {
                    if (configuredItems.ContainsKey(item.Name))
                        throw new InvalidOperationException("焊锡检测项名称重复：" + item.Name);
                    if (item.Enable && !ContainsLabel(businessLabels, item.Name))
                        throw new InvalidOperationException("焊锡模型不支持已启用检测项：" + item.Name);
                    configuredItems.Add(item.Name, item);
                }

            var businessIndexByClass = new int[modelLabels.Count];
            for (int i = 0; i < businessIndexByClass.Length; i++) businessIndexByClass[i] = -1;
            var grouped = new List<SolderTarget>[businessLabels.Count];
            for (int i = 0; i < businessLabels.Count; i++)
            {
                grouped[i] = new List<SolderTarget>();
                int foundClassId = -1;
                for (int classId = 0; classId < modelLabels.Count; classId++)
                {
                    if (!string.Equals(modelLabels[classId]?.Trim(), businessLabels[i], StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (foundClassId >= 0)
                        throw new InvalidOperationException("焊锡模型类别标签重复：" + businessLabels[i]);
                    foundClassId = classId;
                }
                if (foundClassId >= 0) businessIndexByClass[foundClassId] = i;
                else if (configuredItems.TryGetValue(businessLabels[i], out DetectItemInfo item) && item.Enable)
                    throw new InvalidOperationException("焊锡模型缺少已启用检测项的类别标签：" + businessLabels[i]);
            }

            // 模型标签由实际配置决定；额外类别可存在，但不能被误当成业务类别。
            if (results != null)
                foreach (T result in results)
                {
                    int classId = getClassId(result);
                    if (classId < 0 || classId >= businessIndexByClass.Length || businessIndexByClass[classId] < 0)
                        continue;
                    grouped[businessIndexByClass[classId]].Add(new SolderTarget
                    {
                        Score = getScore(result),
                        Box = getBox(result)
                    });
                }

            bool allOk = true;
            for (int i = 0; i < businessLabels.Count; i++)
            {
                string label = businessLabels[i];
                if (!configuredItems.TryGetValue(label, out DetectItemInfo item)) continue;
                item.CurValue = grouped[i].Count.ToString();
                if (!item.Enable) continue;

                bool countOk = param.IsAutoStudy || ParseCommon.IsValueWithinLimits(item, grouped[i].Count);
                bool itemOk = countOk;
                var values = new List<SingleDetectResult>(Math.Max(1, grouped[i].Count));
                foreach (SolderTarget target in grouped[i])
                {
                    bool targetOk = param.IsAutoStudy || countOk;
                    itemOk &= targetOk;
                    values.Add(new SingleDetectResult(label, target.Score.ToString("F3"), targetOk));
                    nodeResult.AlgorithmResult.Rects.Add(new ColorRotatedRect(target.Box)
                    {
                        Color = targetOk ? Color.Green : Color.Red
                    });
                }
                if (values.Count == 0) values.Add(new SingleDetectResult(label, item.CurValue, itemOk));
                nodeResult.AlgorithmResult.DetectResults[label] = values;
                nodeResult.AlgorithmResult.Texts.Add(new ColorText(
                    LanguageManager.Format("{0}({1})：数量{2}，{3}",
                        ParseCommon.GetDisplayName(label), label, item.CurValue, itemOk ? "OK" : "NG"),
                    itemOk ? Color.Green : Color.Red));
                allOk &= itemOk;
            }
            nodeResult.AlgorithmResult.IsAllOk = param.IsAutoStudy || allOk;
        }

        /// <summary>按业务标签名称判断检测项是否受当前顶部或侧面解析器支持。</summary>
        private static bool ContainsLabel(IReadOnlyList<string> labels, string name)
        {
            foreach (string label in labels)
                if (string.Equals(label, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

    }
}
