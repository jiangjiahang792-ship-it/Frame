using OpenCvSharp;
using OpenCvSharp.Dnn;
using Sunny.UI;
using Sunny.UI.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI.Parse
{
    /// <summary>
    /// 厦门山高端子模型
    /// </summary>
    public class XMSGParse
    {
        /// <summary>厦门山高当前九类模型标签；仅在节点尚未加载AI配置时作为兼容回退。</summary>
        public static readonly IReadOnlyList<string> ClassNames = Array.AsReadOnly(new[]
        {
            "out_line", "front_foot", "line", "rubber", "head", "fly_line", "fly_rubber",
            "aluminum_foil", "shielding_mesh"
        });

        /// <summary>
        /// 用于记录检测结果数量，自动学习模式下使用
        /// </summary>
        static int _count = 0;

        /// <summary>
        /// 用于自动学习模式下存储检测项数据
        /// </summary>
        private static Dictionary<string, List<float>> _autoStudyDatas = new Dictionary<string, List<float>>();

        /// <summary>
        /// 格式化XM_Fakra检测项当前值，并兼容尚未同步新增语言键的客户旧语言包。
        /// </summary>
        /// <param name="displayName">已按当前语言转换的检测项显示名称。</param>
        /// <param name="currentValue">当前检测值。</param>
        /// <returns>仅包含检测项名称和当前值的显示文字。</returns>
        private static string FormatCurrentValueText(string displayName, string currentValue)
        {
            const string key = "检测项当前值文本";
            string format = LanguageManager.T(key);
            if (string.Equals(format, key, StringComparison.Ordinal))
                format = "{0}: {1}";

            return string.Format(format, displayName, currentValue);
        }

        /// <summary>
        /// 厦门山高结果解析；先统一过滤业务目标，再执行测量、判定与自动学习。
        /// </summary>
        /// <param name="results">原始检测框；不修改输入集合。</param>
        /// <param name="resultCount">保留的兼容参数；实际数量以检测框集合为准。</param>
        /// <param name="param">当前节点的模型标签、检测项和学习参数。</param>
        /// <param name="process">接收本轮OK/NG计数的流程。</param>
        /// <param name="nodeResult">接收测量、判定和显示结果的节点输出。</param>
        /// <returns>实际参与业务解析的检测框，供下游类别订阅使用。</returns>
        public static List<DetResult> Parse(List<DetResult> results, int resultCount, NodeParamTDAI param, Process process, ref NodeResultTDAI nodeResult)
        {
            // 当前使用的检测项配置
            var deteItems = Solution.Instance.DetectItemDic[param.CurDetectItemName];
            ParseCommon.NormalizeDetectItems(deteItems);

            IReadOnlyList<string> activeClassNames = param.AIInputInfo?.ClassNames != null &&
                param.AIInputInfo.ClassNames.Count > 0 ? param.AIInputInfo.ClassNames : ClassNames;
            int outLineClassId = GetClassId(activeClassNames, "out_line");
            int rubberClassId = GetClassId(activeClassNames, "rubber");
            int headClassId = GetClassId(activeClassNames, "head");
            int flyLineClassId = GetClassId(activeClassNames, "fly_line");
            int aluminumFoilClassId = GetClassId(activeClassNames, "aluminum_foil");
            int shieldingMeshClassId = GetClassId(activeClassNames, "shielding_mesh");

            results = FilterBusinessResults(results, shieldingMeshClassId, flyLineClassId, rubberClassId);

            // 用来保存检测结果的检测项OK/NG、带颜色的框、带颜色的文本
            var detectResults = new Dictionary<string, List<SingleDetectResult>>();
            var texts = new List<ColorText>();
            HashSet<string> addedRectKeys = new HashSet<string>(); // 非数量型仍需去重


            foreach (var item in deteItems)
            {
                string itemName = item.Name;
                // 检测项没启用就不用处理
                if (!item.Enable) continue;

                bool hasData = false;

                #region 提取函数定义，某个检测项的值取自哪个class_id结果的什么属性？

                Func<DetResult, string> extractValueFunc = null;
                bool isAreaItem = false;

                switch (itemName)
                {
                    case "DetectItem.FrontRivetCoreLength":
                        extractValueFunc = r => r.ClassId == outLineClassId ? r.Box.Width.ToString("F2") : null;
                        break;
                    case "DetectItem.FlyingWire":
                        extractValueFunc = r => r.ClassId == flyLineClassId ? "1" : null;
                        break;
                    case "DetectItem.ShieldingMeshTopToTerminalHeadTopDistance":
                        extractValueFunc = r => r.ClassId == shieldingMeshClassId ? r.Box.Top.ToString("F2") : null;
                        break;
                    case "DetectItem.ShieldingMeshLength":
                        extractValueFunc = r => r.ClassId == shieldingMeshClassId ? r.Box.Height.ToString("F2") : null;
                        break;
                    case "DetectItem.ShieldingMeshWidth":
                        extractValueFunc = r => r.ClassId == shieldingMeshClassId ? r.Box.Width.ToString("F2") : null;
                        break;
                    case "DetectItem.TerminalHeadArea":
                        isAreaItem = true;
                        extractValueFunc = r => r.ClassId == headClassId
                            ? (r.Box.Width * r.Box.Height).ToString("F2") : null;
                        break;
                    case "DetectItem.AluminumFoilLength":
                        extractValueFunc = r => r.ClassId == aluminumFoilClassId ? r.Box.Height.ToString("F2") : null;
                        break;
                    case "DetectItem.AluminumFoilWidth":
                        extractValueFunc = r => r.ClassId == aluminumFoilClassId ? r.Box.Width.ToString("F2") : null;
                        break;
                    case "DetectItem.RubberArea":
                        isAreaItem = true;
                        extractValueFunc = r => r.ClassId == rubberClassId
                            ? (r.Box.Width * r.Box.Height).ToString("F2") : null;
                        break;
                    default:
                        extractValueFunc = null;
                        break;
                }

                if (extractValueFunc == null)
                    continue;

                #endregion

                #region 匹配结果提取
                var matchedResults = results.Where(r =>
                {
                    string v = extractValueFunc(r);
                    return v != null;
                }).ToList();

                #endregion

                var singleResults = new List<SingleDetectResult>();

                #region 正常情况: 检测项已启用，模型有检出该项的DetResult结果

                // 获取当前检测项是否为“数量型”
                bool isCountItem = item.IsCountItem;

                if (isCountItem)
                {
                    // 数量型检测项：统计总数，只添加一次结果
                    int count = matchedResults.Count;
                    string valueStr = count.ToString();
                    bool isOk = false;

                    // 添加自动学习数据
                    if (param.IsAutoStudy)
                    {
                        if (!_autoStudyDatas.ContainsKey(itemName))
                            _autoStudyDatas.Add(itemName, new List<float>());
                        _autoStudyDatas[itemName].Add(count);
                    }

                    #region 判断检测项是否OK

                    // 数量型检测项没有检出时按0参与上下限判断，支持0~0直接判OK。
                    valueStr = count.ToString();
                    isOk = ParseCommon.IsValueWithinLimits(item, count);

                    #endregion

                    #region 添加检测项结果

                    var singleResult = new SingleDetectResult
                    {
                        Name = itemName,
                        Value = valueStr,
                        IsOk = param.IsAutoStudy ? true : isOk // 如果是自动学习模式，则结果默认标记为OK
                    };
                    singleResults.Add(singleResult);

                    #endregion

                    #region 添加矩形框

                    if (count > 0)
                    {
                        foreach (var aiRes in matchedResults)
                        {
                            // 添加不重复矩形框
                            ParseCommon.AddRect(addedRectKeys, aiRes.Box, param.IsAutoStudy ? true : isOk, ref nodeResult);
                        }
                    }

                    #endregion

                    #region 添加文本信息

                    var isEnable = ParseCommon.GetItemEnableStatus(deteItems, itemName);
                    if (isEnable && !texts.Any(t => t.Text.StartsWith($"{ParseCommon.GetDisplayName(itemName)}:")))
                    {
                        texts.Add(new ColorText(
                            FormatCurrentValueText(ParseCommon.GetDisplayName(itemName), valueStr),
                            (param.IsAutoStudy ? true : isOk) ? Color.Green : Color.Red
                        ));
                    }

                    #endregion

                    // 设置当前检测项的值到结果中
                    ParseCommon.SetDetectItemCurValue(ref param, itemName, valueStr);

                    hasData = true;
                }
                else
                {
                    bool allOk = true;
                    var valueStr = "";

                    List<DetResult> orderedTerminalHeads = null;
                    if (itemName == "DetectItem.ShieldingMeshTopToTerminalHeadTopDistance")
                    {
                        matchedResults = OrderByHorizontalPosition(matchedResults);
                        orderedTerminalHeads = OrderByHorizontalPosition(results.Where(r => r.ClassId == headClassId));
                    }

                    for (int resultIndex = 0; resultIndex < matchedResults.Count; resultIndex++)
                    {
                        DetResult result = matchedResults[resultIndex];
                        string rawValue = extractValueFunc(result);
                        if (!float.TryParse(rawValue, out float value))
                            value = 0;

                        bool hasRequiredDependency = true;
                        Rect? dependencyRect = null;
                        if (itemName == "DetectItem.ShieldingMeshTopToTerminalHeadTopDistance")
                        {
                            hasRequiredDependency = resultIndex < orderedTerminalHeads.Count;
                            if (hasRequiredDependency)
                            {
                                dependencyRect = orderedTerminalHeads[resultIndex].Box;
                                value = Math.Abs(result.Box.Top - dependencyRect.Value.Top);
                                rawValue = value.ToString("F2");
                            }
                            else
                            {
                                allOk = false;
                                value = 0;
                                rawValue = "0";
                            }
                        }

                        // 是否需要转成物理值
                        if (param.NeedConvert)
                        {
                            value = isAreaItem ? value * param.Scale * param.Scale : value * param.Scale;
                            rawValue = value.ToString("F2"); // 保留两位小数
                        }



                        bool isOk = hasRequiredDependency && ParseCommon.IsValueWithinLimits(item, value);

                        // 一旦有一个 false，则整体不是 OK
                        if (!isOk)
                            allOk = false;

                        var singleResult = new SingleDetectResult
                        {
                            Name = itemName,
                            Value = rawValue,
                            IsOk = param.IsAutoStudy ? true : isOk // 如果是自动学习模式，则结果默认标记为OK
                        };
                        valueStr += (value.ToString("F2") + ","); // 拼接所有值
                        singleResults.Add(singleResult);

                        // 添加自动学习数据
                        if (param.IsAutoStudy)
                        {
                            if (!_autoStudyDatas.ContainsKey(itemName))
                                _autoStudyDatas.Add(itemName, new List<float>());
                            _autoStudyDatas[itemName].Add(value);
                        }

                        // 添加不重复矩形框
                        ParseCommon.AddRect(addedRectKeys, result.Box, param.IsAutoStudy ? true : isOk, ref nodeResult);
                        if (dependencyRect.HasValue)
                        {
                            ParseCommon.AddRect(addedRectKeys, dependencyRect.Value,
                                param.IsAutoStudy ? true : isOk, ref nodeResult);
                            ParseCommon.AddAstMeasurementArrow(nodeResult.AlgorithmResult, result.Box, dependencyRect,
                                false, false, false, resultIndex + 1, matchedResults.Count);
                        }

                        hasData = true;
                    }

                    if (matchedResults.Count>0)
                    {
                        // -------- 添加文本显示 --------0
                        texts.Add(new ColorText(
                            FormatCurrentValueText(ParseCommon.GetDisplayName(itemName), valueStr),
                            (param.IsAutoStudy ? true : allOk) ? Color.Green : Color.Red
                        ));

                        // 设置当前检测项的值到结果中
                        ParseCommon.SetDetectItemCurValue(ref param, itemName, (matchedResults.Count > 0 ? valueStr.TrimEnd(',') : "0"));
                    }
                }

                #endregion


                #region 特殊情况处理：检测项已启用，但模型没有检出一个该项的DetResult结果

                // 对于数量型检测项，在正常流程中已处理了这种情况（valueStr = "-1", isOk = false）

                if (!matchedResults.Any() && item.Enable && !isCountItem)
                {
                    bool zeroIsOk = ParseCommon.IsValueWithinLimits(item, 0F);

                    #region 对于“存在”即NG的非数量型检测项要这样设置
                    
                    #endregion

                    #region 对于“不存在”即NG的非数量型检测项要这样设置

                    if (matchedResults.Count<=0)
                    {
                        var singleResult = new SingleDetectResult
                        {
                            Name = itemName,
                            Value = "0",
                            IsOk = param.IsAutoStudy ? true : zeroIsOk
                        };
                        singleResults.Add(singleResult);

                        // 添加文本
                        var isEnable = ParseCommon.GetItemEnableStatus(deteItems, itemName);
                        if (isEnable && !texts.Any(t => t.Text.StartsWith($"{ParseCommon.GetDisplayName(itemName)}:")))
                        {
                            texts.Add(new ColorText(
                                FormatCurrentValueText(ParseCommon.GetDisplayName(itemName), "0"),
                                (param.IsAutoStudy ? true : zeroIsOk) ? Color.Green : Color.Red
                            ));
                        }

                        ParseCommon.SetDetectItemCurValue(ref param, itemName, "0");
                        hasData = true;
                    }

                    #endregion
                }

                #endregion

                // 添加一个检测项的结果数据
                if (hasData)
                {
                    detectResults[itemName] = singleResults;
                }
            }

            // 更新 AlgorithmResult
            nodeResult.AlgorithmResult.DetectResults = detectResults;
            
            //写入当前结果
            bool allOk2 = detectResults.Values
                .SelectMany(list => list)     // 展开所有 List
                .All(r => r.IsOk);            // 只要有一个 false 就返回 false


            if (allOk2)
            {
                process.OKNumber++;
            }
            else process.NGNumber++;

            //nodeResult.AlgorithmResult.Rects = rects;
            nodeResult.AlgorithmResult.Texts = texts;

            // 自动学习模式下
            if (param.IsAutoStudy)
            {
                // _count 自增
                _count++;
                // 自动学习上下限完成
                if (param.StudyNum <= _count)
                {
                    try
                    {
                        // 设置检测项的上下限
                        ParseCommon.SetDetectItemMinMax(deteItems, _autoStudyDatas, param.StudyPercentage);
                        ParseCommon.CloseAutoStudyEvent?.Invoke(null, param.NodeName);
                        _count = 0; // 重置计数器
                    }
                    catch (Exception)
                    {
                        _count = 0;
                        throw;
                    }
                    return results;
                }
            }
            return results;
        }

        /// <summary>
        /// 屏蔽网只保留最高分目标，飞丝只保留顶部高于参考胶皮顶部的目标。
        /// 两次线性扫描保持原始顺序；同分取首个，缺少胶皮时不排除飞丝。
        /// </summary>
        /// <param name="results">原始目标集合，可为空；不会就地删除或修改目标。</param>
        /// <param name="shieldingMeshClassId">屏蔽网类别编号，负数表示模型没有该标签。</param>
        /// <param name="flyLineClassId">飞丝类别编号，负数表示模型没有该标签。</param>
        /// <param name="rubberClassId">胶皮类别编号，负数表示模型没有该标签。</param>
        /// <returns>统一用于测量、学习、绘制和类别订阅的新集合。</returns>
        private static List<DetResult> FilterBusinessResults(List<DetResult> results,
            int shieldingMeshClassId, int flyLineClassId, int rubberClassId)
        {
            if (results == null || results.Count == 0)
                return new List<DetResult>();

            int bestMeshIndex = -1;
            int bestRubberIndex = -1;
            for (int index = 0; index < results.Count; index++)
            {
                DetResult target = results[index];
                if (shieldingMeshClassId >= 0 && target.ClassId == shieldingMeshClassId &&
                    (bestMeshIndex < 0 || target.Score > results[bestMeshIndex].Score))
                    bestMeshIndex = index;

                // 多个胶皮时以最高分目标确定参考线，其他胶皮仍保留原有测量行为。
                if (rubberClassId >= 0 && target.ClassId == rubberClassId &&
                    (bestRubberIndex < 0 || target.Score > results[bestRubberIndex].Score))
                    bestRubberIndex = index;
            }

            var filtered = new List<DetResult>(results.Count);
            for (int index = 0; index < results.Count; index++)
            {
                DetResult target = results[index];
                if (shieldingMeshClassId >= 0 && target.ClassId == shieldingMeshClassId && index != bestMeshIndex)
                    continue;

                // 图像Y向下递增；只比较胶皮左上角的Y，不额外限制飞丝的左右位置。
                // 边界相等不属于“以上”；没有可靠参考目标时保留缺陷候选。
                if (flyLineClassId >= 0 && target.ClassId == flyLineClassId && bestRubberIndex >= 0 &&
                    target.Box.Top >= results[bestRubberIndex].Box.Top)
                    continue;

                filtered.Add(target);
            }
            return filtered;
        }

        /// <summary>按当前模型标签名称取得类别编号，缺失时返回-1以避免串用其它类别。</summary>
        /// <param name="classNames">节点实际加载的模型标签。</param>
        /// <param name="expectedName">业务要求的标签名称。</param>
        /// <returns>类别编号；不存在时返回-1。</returns>
        internal static int GetClassId(IReadOnlyList<string> classNames, string expectedName)
        {
            if (classNames == null || string.IsNullOrWhiteSpace(expectedName))
                return -1;

            for (int index = 0; index < classNames.Count; index++)
            {
                if (string.Equals(classNames[index]?.Trim(), expectedName,
                    StringComparison.OrdinalIgnoreCase))
                    return index;
            }

            return -1;
        }

        /// <summary>竖直物料按检测框中心X从左到右排序，供屏蔽网与端子头稳定配对。</summary>
        /// <param name="results">待排序的目标。</param>
        /// <returns>排序后的新列表。</returns>
        private static List<DetResult> OrderByHorizontalPosition(IEnumerable<DetResult> results)
        {
            return (results ?? Enumerable.Empty<DetResult>())
                .OrderBy(result => result.Box.X + result.Box.Width / 2.0)
                .ThenBy(result => result.Box.Y + result.Box.Height / 2.0)
                .ToList();
        }

    }
}
