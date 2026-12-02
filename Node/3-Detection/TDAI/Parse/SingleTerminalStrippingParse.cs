using System;
using System.Collections.Generic;
using System.Linq;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>
    /// 单根检测端子剥皮模型解析器。
    /// 当前类别映射、检测项提取、上下限判定、绘制及自动学习规则与RL_12类线芯模型一致，
    /// 独立入口用于后续扩展本模型专属规则。
    /// </summary>
    public static class SingleTerminalStrippingParse
    {
        /// <summary>
        /// 只允许保留最高置信度结果的类别编号：前铆脚露线芯、后铆脚露线芯、后铆脚和线芯。
        /// </summary>
        private static readonly HashSet<int> HighestScoreClassIds = new HashSet<int> { 0, 2, 4, 7 };

        /// <summary>
        /// 按RL_12类线芯模型的成熟规则解析单根端子剥皮检测结果。
        /// </summary>
        /// <param name="results">模型输出的目标检测结果。</param>
        /// <param name="resultCount">模型输出的结果数量。</param>
        /// <param name="param">当前AI节点参数。</param>
        /// <param name="process">当前运行流程。</param>
        /// <param name="nodeResult">待写入的AI节点结果。</param>
        public static void Parse(
            List<DetResult> results,
            int resultCount,
            NodeParamTDAI param,
            Process process,
            ref NodeResultTDAI nodeResult)
        {
            if (param == null)
                throw new ArgumentNullException(nameof(param));

            List<DetResult> filteredResults = FilterHighestScores(results);
            ModelName originalModelName = param.ModelName;
            try
            {
                // RL12首次学习规则会核对模型枚举；调用基线解析期间临时映射，确保当前行为完全一致。
                param.ModelName = ModelName.RL_12类线芯模型;
                RL12Parse.Parse(filteredResults, filteredResults.Count, param, process, ref nodeResult);
            }
            finally
            {
                // 节点参数需要继续保存新模型名称，任何解析异常都必须恢复，避免污染方案配置。
                param.ModelName = originalModelName;
            }
        }

        /// <summary>
        /// 对指定四个业务类别分别保留置信度最高的一个结果，其它类别保持原有顺序和数量。
        /// 分数并列时保留模型输出顺序中的第一个，保证每次运行结果稳定。
        /// </summary>
        /// <param name="results">模型原始检测结果；允许为空。</param>
        /// <returns>过滤后的新集合，不修改模型原始结果。</returns>
        private static List<DetResult> FilterHighestScores(IEnumerable<DetResult> results)
        {
            List<DetResult> source = (results ?? Enumerable.Empty<DetResult>()).ToList();
            Dictionary<int, float> highestScoreByClass = new Dictionary<int, float>();

            foreach (DetResult result in source)
            {
                if (!HighestScoreClassIds.Contains(result.ClassId))
                    continue;

                if (!highestScoreByClass.TryGetValue(result.ClassId, out float highestScore)
                    || result.Score > highestScore)
                {
                    highestScoreByClass[result.ClassId] = result.Score;
                }
            }

            var filteredResults = new List<DetResult>(source.Count);
            var emittedClassIds = new HashSet<int>();
            foreach (DetResult result in source)
            {
                if (!HighestScoreClassIds.Contains(result.ClassId))
                {
                    filteredResults.Add(result);
                    continue;
                }

                if (!emittedClassIds.Contains(result.ClassId)
                    && highestScoreByClass.TryGetValue(result.ClassId, out float highestScore)
                    && result.Score == highestScore)
                {
                    filteredResults.Add(result);
                    emittedClassIds.Add(result.ClassId);
                }
            }

            return filteredResults;
        }
    }
}
