using System;
using System.Reflection;
using TDJS_Vision.Node._5_EquipmentCommunication.ModbusRead;
using TDJS_Vision.Node._5_EquipmentCommunication.ModbusSoftTrigger;

/// <summary>Modbus软触发配置和触发值比较回归。</summary>
internal static class ModbusSoftTriggerConfigurationTests
{
    /// <summary>已通过的断言数量。</summary>
    private static int _checks;

    /// <summary>验证条件，失败时抛出包含业务场景的异常。</summary>
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        _checks++;
    }

    /// <summary>验证参数契约与旧方案默认触发值。</summary>
    private static void VerifyParamContract()
    {
        Type type = typeof(NodeParamModbusSoftTrigger);
        PropertyInfo property = type.GetProperty("CompareValue");
        Check(property != null, "Modbus软触发参数缺少触发值。");
        Check((string)property.GetValue(new NodeParamModbusSoftTrigger()) == "True",
            "旧方案必须默认按True触发。");
    }

    /// <summary>验证触发值控件由设计器文件声明并可实例化。</summary>
    private static void VerifyFormContract()
    {
        using (var form = new ParamFormModbusSoftTrigger())
        {
            FieldInfo field = form.GetType().GetField("textBoxCompareValue",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Check(field != null && field.GetValue(form) != null, "参数窗体缺少设计器触发值输入框。");
        }
    }

    /// <summary>验证所有受支持读取类型都按当前值等于触发值判定。</summary>
    private static void VerifyMatcher()
    {
        Check(ModbusSoftTriggerValueMatcher.IsMatch(true, RegistersType.Bool, "1"), "布尔True对比失败。");
        Check(!ModbusSoftTriggerValueMatcher.IsMatch(false, RegistersType.Bool, "True"), "布尔False误触发。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(false, RegistersType.线圈, "0"), "线圈False对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(true, RegistersType.离散输入, "是"), "离散输入True对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch((short)-7, RegistersType.Short, "-7"), "Short对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch((ushort)7, RegistersType.UShort, "7"), "UShort对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(-123, RegistersType.Int, "-123"), "Int对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(123U, RegistersType.UInt, "123"), "UInt对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(12.5F, RegistersType.Float, "12.5"), "Float对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(12.5D, RegistersType.Double, "12.5"), "Double对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(5000000000L, RegistersType.Long, "5000000000"), "Long对比失败。");
        Check(ModbusSoftTriggerValueMatcher.IsMatch(5000000000UL, RegistersType.ULong, "5000000000"), "ULong对比失败。");

        bool rejected = false;
        try
        {
            ModbusSoftTriggerValueMatcher.NormalizeCompareValue(RegistersType.Int, "不是整数");
        }
        catch (FormatException)
        {
            rejected = true;
        }
        Check(rejected, "非法整数触发值未被保存校验拒绝。");
    }

    /// <summary>执行全部离线回归。</summary>
    [STAThread]
    private static int Main()
    {
        try
        {
            VerifyParamContract();
            VerifyFormContract();
            VerifyMatcher();
            Console.WriteLine("Modbus软触发配置验证通过，共" + _checks + "项断言。");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
