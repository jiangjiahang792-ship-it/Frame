using System;
using System.Globalization;
using TDJS_Vision.Node._5_EquipmentCommunication.ModbusRead;

namespace TDJS_Vision.Node._5_EquipmentCommunication.ModbusSoftTrigger
{
    /// <summary>负责校验并比较Modbus软触发的实际值和目标触发值。</summary>
    public static class ModbusSoftTriggerValueMatcher
    {
        /// <summary>判断当前读取值是否等于配置的触发值。</summary>
        public static bool IsMatch(object actualValue, RegistersType dataType, string compareValue)
        {
            string normalizedValue = NormalizeCompareValue(dataType, compareValue);
            switch (dataType)
            {
                case RegistersType.Bool:
                case RegistersType.线圈:
                case RegistersType.离散输入:
                    return Convert.ToBoolean(actualValue, CultureInfo.InvariantCulture) == ParseBool(normalizedValue);
                case RegistersType.Short:
                    return Convert.ToInt16(actualValue, CultureInfo.InvariantCulture) == short.Parse(normalizedValue, CultureInfo.InvariantCulture);
                case RegistersType.UShort:
                    return Convert.ToUInt16(actualValue, CultureInfo.InvariantCulture) == ushort.Parse(normalizedValue, CultureInfo.InvariantCulture);
                case RegistersType.Int:
                    return Convert.ToInt32(actualValue, CultureInfo.InvariantCulture) == int.Parse(normalizedValue, CultureInfo.InvariantCulture);
                case RegistersType.UInt:
                    return Convert.ToUInt32(actualValue, CultureInfo.InvariantCulture) == uint.Parse(normalizedValue, CultureInfo.InvariantCulture);
                case RegistersType.Float:
                    return Math.Abs(Convert.ToSingle(actualValue, CultureInfo.InvariantCulture) - float.Parse(normalizedValue, CultureInfo.InvariantCulture)) < 0.0001F;
                case RegistersType.Double:
                    return Math.Abs(Convert.ToDouble(actualValue, CultureInfo.InvariantCulture) - double.Parse(normalizedValue, CultureInfo.InvariantCulture)) < 0.0000001D;
                case RegistersType.Long:
                    return Convert.ToInt64(actualValue, CultureInfo.InvariantCulture) == long.Parse(normalizedValue, CultureInfo.InvariantCulture);
                case RegistersType.ULong:
                    return Convert.ToUInt64(actualValue, CultureInfo.InvariantCulture) == ulong.Parse(normalizedValue, CultureInfo.InvariantCulture);
                default:
                    throw new InvalidOperationException($"Modbus软触发不支持读取数据类型：{dataType}。");
            }
        }

        /// <summary>保存参数前校验并规范化触发值。</summary>
        public static string NormalizeCompareValue(RegistersType dataType, string compareValue)
        {
            string text = (compareValue ?? string.Empty).Trim();
            switch (dataType)
            {
                case RegistersType.Bool:
                case RegistersType.线圈:
                case RegistersType.离散输入:
                    return ParseBool(text) ? "True" : "False";
                case RegistersType.Short:
                    return short.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.UShort:
                    return ushort.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.Int:
                    return int.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.UInt:
                    return uint.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.Float:
                    return float.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.Double:
                    return double.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.Long:
                    return long.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case RegistersType.ULong:
                    return ulong.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                default:
                    throw new InvalidOperationException($"Modbus软触发不支持读取数据类型：{dataType}。");
            }
        }

        /// <summary>解析布尔触发值，兼容常见的现场配置写法。</summary>
        private static bool ParseBool(string value)
        {
            string text = (value ?? string.Empty).Trim();
            if (bool.TryParse(text, out bool boolValue)) return boolValue;
            if (text == "1" || text == "是" || text.Equals("ON", StringComparison.OrdinalIgnoreCase)) return true;
            if (text == "0" || text == "否" || text.Equals("OFF", StringComparison.OrdinalIgnoreCase)) return false;
            throw new FormatException("布尔触发值必须为 True/False、1/0、是/否 或 ON/OFF。");
        }
    }
}
