using System;
using System.Collections.Generic;
using System.Linq;
using TDJS_Vision.Node._3_Detection.MatchTemplate;
using TDJS_Vision.Node._4_Measurement.Common;

namespace TDJS_Vision.Node._4_Measurement.PositionCorrection
{
    /// <summary>定义同帧模板基准补算与修正锚点恢复，便于替换标定策略而不改变节点订阅。</summary>
    internal interface ITemplateBaselineCalibrator
    {
        /// <summary>返回补充后的独立基准；没有可补算模板时返回原引用，不修改输入或写盘。</summary>
        TemplateMatchPose ExtendBaseline(TemplateMatchPose baseline, IReadOnlyList<TemplateMatchPose> targets);

        /// <summary>恢复模板对应的修正信息，自动补算模板继续沿用原工艺定位锚点。</summary>
        PositionCorrectionInfo CreateCorrection(TemplateMatchPose reference, TemplateMatchPose current);
    }

    /// <summary>无状态的同帧标定策略，仅使用已确定属于同一目标的模板位姿，不执行额外图像搜索。</summary>
    internal sealed class TemplateBaselineCalibrator : ITemplateBaselineCalibrator
    {
        /// <inheritdoc />
        public TemplateMatchPose ExtendBaseline(TemplateMatchPose baseline, IReadOnlyList<TemplateMatchPose> targets)
        {
            // 无模板身份的历史基准不能猜测身份，继续沿用原兼容逻辑。
            if (!HasIdentity(baseline) || !IsUsable(baseline) || targets == null || targets.Count == 0)
                return baseline;

            List<TemplateMatchPose> references = Flatten(baseline);
            var groups = targets.Select(Flatten).ToList();
            var additions = new Dictionary<string, TemplateMatchPose>(StringComparer.Ordinal);
            var conflicts = new HashSet<string>(StringComparer.Ordinal);
            var known = new HashSet<string>(references.Where(HasIdentity).Select(Key), StringComparer.Ordinal);
            for (int index = 0; index < groups.Count; index++)
            {
                List<TemplateMatchPose> group = groups[index];
                if (group.Count < 2 || group.All(pose => known.Contains(Key(pose))) ||
                    group.GroupBy(pose => pose.TemplateId).Any(items => items.Count() != 1) ||
                    SharesObservation(groups, index))
                    continue;

                TemplateMatchPose reference = null;
                TemplateMatchPose matched = null;
                foreach (TemplateMatchPose candidate in references)
                {
                    if (!HasIdentity(candidate) || !IsUsable(candidate)) continue;
                    matched = group.FirstOrDefault(pose => Key(pose) == Key(candidate));
                    if (matched == null) continue;
                    reference = candidate;
                    break;
                }
                if (reference == null) continue;

                PositionCorrectionInfo correction = CreateCorrection(reference, matched);
                foreach (TemplateMatchPose pose in group)
                {
                    string key = Key(pose);
                    if (known.Contains(key) || conflicts.Contains(key)) continue;
                    TemplateMatchPose inferred = InferBaseline(pose, correction, reference);
                    if (!IsUsable(inferred)) continue;
                    TemplateMatchPose previous;
                    if (additions.TryGetValue(key, out previous) && !Agrees(previous, inferred))
                    {
                        // 多工件给出互相矛盾的标定时不挑最高分猜测，保留已有基准并拒绝补入。
                        additions.Remove(key);
                        conflicts.Add(key);
                    }
                    else if (previous == null)
                        additions.Add(key, inferred);
                }
            }

            if (additions.Count == 0) return baseline;
            TemplateMatchPose updated = baseline.Clone();
            if (updated.ReferencePoses == null) updated.ReferencePoses = new List<TemplateMatchPose>();
            foreach (TemplateMatchPose addition in additions.Values)
            {
                // 同身份重新建模可由其他已标定模板重新建立关系，只保留最新备用版本。
                updated.ReferencePoses.RemoveAll(pose => pose.TemplateId == addition.TemplateId);
                updated.ReferencePoses.Add(addition);
            }
            return updated;
        }

        /// <inheritdoc />
        public PositionCorrectionInfo CreateCorrection(TemplateMatchPose reference, TemplateMatchPose current)
        {
            if (!IsUsable(reference) || !IsUsable(current))
                throw new InvalidOperationException(LanguageManager.T("模板定位数据无效，无法计算位置修正。"));
            PositionCorrectionInfo correction = PositionCorrectionInfo.FromPoses(reference, current);
            double ratioX = correction.CurrentScaleX / correction.BaseScaleX;
            double ratioY = correction.CurrentScaleY / correction.BaseScaleY;
            if (!Finite(ratioX) || !Finite(ratioY) || ratioX <= 0 || ratioY <= 0)
                throw new InvalidOperationException(LanguageManager.T("模板定位数据无效，无法计算位置修正。"));
            TemplateMatchPose anchor = reference.CorrectionAnchor;
            if (anchor == null) return correction;
            if (!IsUsable(anchor))
                throw new InvalidOperationException(LanguageManager.T("自动补算的定位锚点无效，请重新创建位置基准。"));

            double angle = correction.DeltaAngle;
            double radians = angle * Math.PI / 180.0;
            double x = (anchor.CenterX - correction.BaseX) * ratioX;
            double y = (anchor.CenterY - correction.BaseY) * ratioY;
            // 等价改写完整仿射变换的支点，保持忽略尺度的工艺ROI也沿用学习前的锚点。
            correction.CurrentX += x * Math.Cos(radians) - y * Math.Sin(radians);
            correction.CurrentY += x * Math.Sin(radians) + y * Math.Cos(radians);
            correction.BaseX = anchor.CenterX;
            correction.BaseY = anchor.CenterY;
            correction.BaseAngle = anchor.Angle;
            correction.CurrentAngle = NormalizeAngle(anchor.Angle + angle);
            correction.BaseScaleX = anchor.ScaleX;
            correction.BaseScaleY = anchor.ScaleY;
            correction.CurrentScaleX = anchor.ScaleX * ratioX;
            correction.CurrentScaleY = anchor.ScaleY * ratioY;
            correction.TargetWidth = anchor.Width * ratioX;
            correction.TargetHeight = anchor.Height * ratioY;
            if (!Finite(correction.CurrentX) || !Finite(correction.CurrentY) ||
                !Finite(correction.CurrentScaleX) || !Finite(correction.CurrentScaleY) ||
                !Finite(correction.TargetWidth) || !Finite(correction.TargetHeight))
                throw new InvalidOperationException(LanguageManager.T("模板定位数据无效，无法计算位置修正。"));
            return correction;
        }

        /// <summary>使用已标定模板的完整逆变换，把新增模板中心、角度和尺度还原到固定基准。</summary>
        private static TemplateMatchPose InferBaseline(TemplateMatchPose pose, PositionCorrectionInfo correction,
            TemplateMatchPose reference)
        {
            double radians = correction.DeltaAngle * Math.PI / 180.0;
            double x = pose.CenterX - correction.CurrentX;
            double y = pose.CenterY - correction.CurrentY;
            double ratioX = correction.CurrentScaleX / correction.BaseScaleX;
            double ratioY = correction.CurrentScaleY / correction.BaseScaleY;
            TemplateMatchPose inferred = pose.Clone();
            inferred.ReferencePoses = null;
            inferred.CenterX = correction.BaseX + (x * Math.Cos(radians) + y * Math.Sin(radians)) / ratioX;
            inferred.CenterY = correction.BaseY + (-x * Math.Sin(radians) + y * Math.Cos(radians)) / ratioY;
            inferred.Angle = NormalizeAngle(pose.Angle - correction.DeltaAngle);
            inferred.ScaleX = pose.ScaleX / ratioX;
            inferred.ScaleY = pose.ScaleY / ratioY;
            inferred.Width = pose.Width / ratioX;
            inferred.Height = pose.Height / ratioY;
            inferred.CorrectionAnchor = (reference.CorrectionAnchor ?? reference).Clone();
            inferred.CorrectionAnchor.ReferencePoses = null;
            inferred.CorrectionAnchor.CorrectionAnchor = null;
            return inferred;
        }

        /// <summary>只取当前目标和其直接关联的备用模板，排除无效和无身份观测。</summary>
        private static List<TemplateMatchPose> Flatten(TemplateMatchPose pose)
        {
            var result = new List<TemplateMatchPose>();
            if (pose == null || !pose.IsValid) return result;
            if (HasIdentity(pose) && IsUsable(pose)) result.Add(pose);
            foreach (TemplateMatchPose reference in pose.ReferencePoses ?? Enumerable.Empty<TemplateMatchPose>())
                if (HasIdentity(reference) && IsUsable(reference)) result.Add(reference);
            return result;
        }

        /// <summary>同一个观测被关联到多个目标时整组不自动学习，避免把不同工件串成永久基准。</summary>
        private static bool SharesObservation(List<List<TemplateMatchPose>> groups, int index)
        {
            for (int other = 0; other < groups.Count; other++)
            {
                if (other == index) continue;
                foreach (TemplateMatchPose first in groups[index])
                    foreach (TemplateMatchPose second in groups[other])
                        if (Key(first) == Key(second) && Math.Abs(first.CenterX - second.CenterX) < 0.001 &&
                            Math.Abs(first.CenterY - second.CenterY) < 0.001)
                            return true;
            }
            return false;
        }

        /// <summary>多个工件对同一新增模板的基准估计需在1像素、0.5度及1%尺度内一致。</summary>
        private static bool Agrees(TemplateMatchPose first, TemplateMatchPose second)
        {
            return Math.Abs(first.CenterX - second.CenterX) <= 1.0 &&
                Math.Abs(first.CenterY - second.CenterY) <= 1.0 &&
                Math.Abs(NormalizeAngle(first.Angle - second.Angle)) <= 0.5 &&
                Math.Abs(first.ScaleX / second.ScaleX - 1.0) <= 0.01 &&
                Math.Abs(first.ScaleY / second.ScaleY - 1.0) <= 0.01;
        }

        /// <summary>同时核对稳定模板身份与建模版本，禁止复用重建前的几何关系。</summary>
        private static bool HasIdentity(TemplateMatchPose pose)
        {
            return pose != null && !string.IsNullOrEmpty(pose.TemplateId) && !string.IsNullOrEmpty(pose.TemplateRevision);
        }

        /// <summary>生成仅用于本次计算的模板版本键，不持久化运行缓存。</summary>
        private static string Key(TemplateMatchPose pose) { return pose.TemplateId + "\u001f" + pose.TemplateRevision; }

        /// <summary>几何输入必须有限且具有正尺度，不能把异常定位结果永久写入基准。</summary>
        private static bool IsUsable(TemplateMatchPose pose)
        {
            return pose != null && pose.IsValid && Finite(pose.CenterX) && Finite(pose.CenterY) &&
                Finite(pose.Angle) && Finite(pose.ScaleX) && Finite(pose.ScaleY) &&
                pose.ScaleX > 0 && pose.ScaleY > 0 && Finite(pose.Width) && Finite(pose.Height) &&
                pose.Width > 0 && pose.Height > 0;
        }

        /// <summary>排除NaN和正负无穷，兼容.NET Framework 4.8。</summary>
        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }

        /// <summary>先取余再规范化角度，避免异常大角度造成循环耗时。</summary>
        private static double NormalizeAngle(double value) { return PositionCorrectionHelper.NormalizeAngle(value % 360.0); }
    }
}
