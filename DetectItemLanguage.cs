using System.Collections.Generic;
using TDJS_Vision.Node._3_Detection.TDAI;

namespace TDJS_Vision
{
    public static class DetectItemLanguage
    {
        /// <summary>工位2检测项的新旧名称映射，供配置、显示和结果订阅统一使用。</summary>
        private static readonly Dictionary<string, string> Station2NameAliases = new Dictionary<string, string>
        {
            { "胶皮顶部到屏蔽网顶部的距离", "编组反转代-1" },
            { "胶皮顶部到屏蔽网底部的距离", "编组反转代-2" },
            { "胶皮顶部到绝缘体顶部的距离", "L5_绝缘体长度" },
            { "绝缘体宽度", "L6_箔剥宽度" },
            { "绝缘体长度", "L6_箔剥长度" },
            { "L5_绝缘体宽度", "L6_箔剥长度" }
        };

        private static readonly Dictionary<string, string> LegacyNameToKey = new Dictionary<string, string>
        {
            { "胶皮长度", "DetectItem.RubberLength" },
            { "露线芯长度", "DetectItem.ExposedCoreLength" },
            { "压接长度", "DetectItem.CrimpLength" },
            { "飞丝", "DetectItem.FlyingWire" },
            { "注塑状态脱落", "DetectItem.InjectionDetached" },
            { "缺胶", "DetectItem.GlueMissing" },
            { "脏污", "DetectItem.Dirty" },
            { "咬胶长度", "DetectItem.BiteGlueLength" },
            { "Type-C金属数量", "DetectItem.TypeCMetalCount" },
            { "Type-C金属上边界", "DetectItem.TypeCMetalTop" },
            { "Type-C金属宽度", "DetectItem.TypeCMetalWidth" },
            { "Type-C金属高度", "DetectItem.TypeCMetalHeight" },
            { "Type-C焊锡数量", "DetectItem.TypeCSolderCount" },
            { "Type-C焊锡上边界", "DetectItem.TypeCSolderTop" },
            { "Type-A金属数量", "DetectItem.TypeAMetalCount" },
            { "Type-A金属上边界", "DetectItem.TypeAMetalTop" },
            { "Type-A金属宽度", "DetectItem.TypeAMetalWidth" },
            { "Type-A金属高度", "DetectItem.TypeAMetalHeight" },
            { "Type-A焊锡数量", "DetectItem.TypeASolderCount" },
            { "Type-A焊锡上边界", "DetectItem.TypeASolderTop" },
            { "线在槽", "DetectItem.WireInSlot" },
            { "线不在槽", "DetectItem.WireOutOfSlot" },
            { "端子数量", "DetectItem.TerminalCount" },
            { "线芯聚拢度", "DetectItem.CoreGathering" },
            { "A_C插头数量", "DetectItem.ACPlugCount" },
            { "A_C插尾数量", "DetectItem.ACTailCount" },
            { "A_C插尾到位", "DetectItem.ACTailInPlace" },
            { "A_C插头到位", "DetectItem.ACPlugInPlace" },
            { "定位", "DetectItem.Positioning" },
            { "定位面积", "DetectItem.PositioningArea" },
            { "前铆脚露线芯长度", "DetectItem.FrontRivetCoreLength" },
            { "前铆脚露线芯高度", "DetectItem.FrontRivetCoreHeight" },
            { "前铆脚露线芯宽度", "DetectItem.FrontRivetCoreWidth" },
            { "前铆脚露线芯面积", "DetectItem.FrontRivetCoreArea" },
            { "前铆脚面积", "DetectItem.FrontRivetArea" },
            { "后铆脚露线芯长度", "DetectItem.BackRivetCoreLength" },
            { "后铆脚露线芯宽度", "DetectItem.BackRivetCoreWidth" },
            { "后铆脚露线芯面积", "DetectItem.BackRivetCoreArea" },
            { "防水栓面积", "DetectItem.WaterproofPlugArea" },
            { "后铆脚面积", "DetectItem.BackRivetArea" },
            { "前铆脚露线芯数量", "DetectItem.FrontRivetCoreCount" },
            { "前铆脚数量", "DetectItem.FrontRivetCount" },
            { "后铆脚数量", "DetectItem.BackRivetCount" },
            { "后铆脚露线芯数量", "DetectItem.BackRivetCoreCount" },
            { "前铆露线芯高度", "DetectItem.HongShengFrontCoreHeight" },
            { "前铆露线芯长度", "DetectItem.HongShengFrontCoreLength" },
            { "前铆露线芯面积", "DetectItem.HongShengFrontCoreArea" },
            { "后铆露线芯高度", "DetectItem.HongShengBackCoreHeight" },
            { "后铆露线芯长度", "DetectItem.HongShengBackCoreLength" },
            { "后铆露线芯面积", "DetectItem.HongShengBackCoreArea" },
            { "防水栓反装", "DetectItem.HongShengPlugReverse" },
            { "正向防水栓面积", "DetectItem.HongShengForwardPlugArea" },
            { "正插防水栓面积", "DetectItem.ForwardWaterproofPlugArea" },
            { "反插防水栓", "DetectItem.ReverseWaterproofPlug" },
            { "防水栓破损", "DetectItem.WaterproofPlugDamaged" },
            { "线芯长度", "DetectItem.CoreLength" },
            { "线芯高度", "DetectItem.CoreHeight" },
            { "正插防水栓长度", "DetectItem.ForwardWaterproofPlugLength" },
            { "正插防水栓高度", "DetectItem.ForwardWaterproofPlugHeight" },
            { "线弯曲", "DetectItem.WireBent" },
            { "少焊", "DetectItem.InsufficientSolder" },
            { "假焊", "DetectItem.FalseSolder" },
            { "线破损", "DetectItem.WireDamaged" },
            { "焊盘破损", "DetectItem.PadDamaged" },
            { "咬胶占比", "DetectItem.BiteGlueRatio" },
            { "间距", "DetectItem.Spacing" },
            { "注塑个数", "DetectItem.InjectionCount" },
            { "注塑面积", "DetectItem.InjectionArea" },
            { "注塑状态存在", "DetectItem.InjectionExists" },
            { "水口", "DetectItem.Gate" },
            { "端子头", "DetectItem.TerminalHead" },
            { "屏蔽网顶部到端子头顶部的距离", "DetectItem.ShieldingMeshTopToTerminalHeadTopDistance" },
            { "屏蔽网长度", "DetectItem.ShieldingMeshLength" },
            { "屏蔽网宽度", "DetectItem.ShieldingMeshWidth" },
            { "端子头面积", "DetectItem.TerminalHeadArea" },
            { "铝箔长度", "DetectItem.AluminumFoilLength" },
            { "铝箔宽度", "DetectItem.AluminumFoilWidth" },
            { "胶皮面积", "DetectItem.RubberArea" },
            { "红线数量", "DetectItem.RedWireCount" },
            { "黑线数量", "DetectItem.BlackWireCount" },
            { "红黑线序", "DetectItem.RedBlackWireOrder" },
            { "线芯数量", "DetectItem.CoreCount" },
            { "焊锡面积", "DetectItem.SolderArea" }
        };

        /// <summary>
        /// 由现有中文名称映射生成导出用反向索引，避免把内部键写入检测项文件。
        /// </summary>
        private static readonly Dictionary<string, string> KeyToChineseName = CreateKeyToChineseName();

        /// <summary>焊锡模型标签对应的中文显示资源键；英文标签继续用于配置和下游订阅。</summary>
        private static readonly Dictionary<string, string> SolderLabelDisplayKeys =
            new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "pad", "焊盘" },
                { "line", "线" },
                { "solder", "焊锡" },
                { "solder_spike", "锡尖" },
                { "solder_bridge", "连锡" },
                { "wire_head", "线头" }
            };

        /// <summary>
        /// 构建内部键到中文检测项名称的索引。
        /// </summary>
        /// <returns>导出名称索引。</returns>
        private static Dictionary<string, string> CreateKeyToChineseName()
        {
            var names = new Dictionary<string, string>();
            foreach (var pair in LegacyNameToKey)
                names[pair.Value] = pair.Key;
            return names;
        }

        /// <summary>
        /// 获取检测项文件应保存的中文名称，不改变内存中的解析键。
        /// </summary>
        /// <param name="name">内部键或中文名称。</param>
        /// <returns>对应的中文名称。</returns>
        public static string GetConfigName(string name)
        {
            name = NormalizeName(name);
            if (string.IsNullOrWhiteSpace(name))
                return name;

            return KeyToChineseName.TryGetValue(name, out var chineseName) ? chineseName : name;
        }

        public static string NormalizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return name;

            if (Station2NameAliases.TryGetValue(name, out var currentName))
                return currentName;

            return LegacyNameToKey.TryGetValue(name, out var key) ? key : name;
        }

        public static string GetDisplayName(string name)
        {
            string normalizedName = NormalizeName(name);
            if (string.IsNullOrWhiteSpace(normalizedName))
                return normalizedName;

            if (SolderLabelDisplayKeys.TryGetValue(normalizedName, out string displayKey))
                return LanguageManager.T(displayKey);

            string translatedName = LanguageManager.T(normalizedName);
            if (!string.Equals(translatedName, normalizedName, System.StringComparison.Ordinal))
                return translatedName;

            // 客户端可能只增量替换程序或检测项文件，外置语言包尚未包含新键。
            // 此时必须回退到内置中文名称，不能把 DetectItem.* 内部键直接显示给操作员。
            return KeyToChineseName.TryGetValue(normalizedName, out string chineseName)
                ? chineseName
                : normalizedName;
        }


        public static void NormalizeItems(IEnumerable<DetectItemInfo> items)
        {
            if (items == null)
                return;

            foreach (var item in items)
            {
                if (item != null)
                    item.Name = NormalizeName(item.Name);
            }
        }
    }
}
