using Logger;
using System;
using System.Threading;
using System.Threading.Tasks;
using TDJS_Vision.Device.Modbus;
using TDJS_Vision.Node._3_Detection.TDAI;

namespace TDJS_Vision.Node._5_EquipmentCommunication.ModbusSoftTrigger
{
    public class NodeModbusSoftTrigger: NodeBase
    {

        public NodeModbusSoftTrigger(int nodeId, string nodeName, Process process, NodeType nodeType) : base(nodeId, nodeName, process, nodeType)
        {
            ParamForm = new ParamFormModbusSoftTrigger();
            Result = new NodeReusltModbusSoftTrigger();
        }

        /// <summary>
        /// 节点运行
        /// </summary>
        public override async Task<NodeReturn> Run(CancellationToken token, bool showLog)
        {
            DateTime startTime = DateTime.Now;

            if (!Active)
            {
                SetRunResult(startTime, NodeStatus.Unexecuted);
                return new NodeReturn(NodeRunFlag.StopRun);
            }
            if (ParamForm.Params == null)
            {
                LogHelper.AddLog(MsgLevel.Fatal, $"节点({NodeName})运行参数未设置或保存！", true);
                SetRunResult(startTime, NodeStatus.Failed);
                throw new Exception($"节点({NodeName})运行参数未设置或保存！");
            }

            if (ParamForm is ParamFormModbusSoftTrigger form)
            {
                if (form.Params is NodeParamModbusSoftTrigger param)
                {
                    try
                    {
                        SetStatus(NodeStatus.Unexecuted, "*");
                        base.CheckTokenCancel(token);

                        //如果没有连接则不运行
                        if (param.modbus == null || !param.modbus.IsConnect)
                            throw new Exception("Modbus设备资源已释放或尚未连接！");

                        // 监听拍照信号
                        await Task.Run(() => GetShotSignalFromModbus(param, token));
                        startTime = DateTime.Now;
                        var time = SetRunResult(startTime, NodeStatus.Successful);
                        Result.RunTime = time;
                        if (showLog)
                            LogHelper.AddLog(MsgLevel.Info, $"节点({ID}.{NodeName})运行成功！({time} ms)", true);
                        return new NodeReturn(NodeRunFlag.ContinueRun);
                    }
                    catch (OperationCanceledException)
                    {
                        LogHelper.AddLog(MsgLevel.Warn, $"节点({ID}.{NodeName})运行取消！", true);
                        SetRunResult(startTime, NodeStatus.Unexecuted);
                        throw new OperationCanceledException($"节点({ID}.{NodeName})运行取消！");
                    }
                    catch (Exception ex)
                    {
                        LogHelper.AddLog(MsgLevel.Fatal, $"节点({ID}.{NodeName})运行失败！原因:{ex.Message}", true);
                        SetRunResult(startTime, NodeStatus.Failed);
                        throw new Exception($"节点({ID}.{NodeName})运行失败，原因：{ex.Message}");
                    }
                }
            }
            return new NodeReturn(NodeRunFlag.StopRun);
        }

        /// <summary>持续读取当前值，直到其等于用户配置的触发值。</summary>
        private Task GetShotSignalFromModbus(NodeParamModbusSoftTrigger param, CancellationToken token)
        {
            string compareValue = string.IsNullOrWhiteSpace(param.CompareValue) ? "True" : param.CompareValue;
            while (true)
            {
                base.CheckTokenCancel(token);
                object currentValue = ReadTriggerValue(param);
                if (ModbusSoftTriggerValueMatcher.IsMatch(currentValue, param.Type, compareValue))
                {
                    LogHelper.AddLog(MsgLevel.Info,
                        $"收到Modbus触发信号，地址：{param.Address}，当前值：{currentValue}，触发值：{compareValue}。", true);
                    break;
                }
                Thread.Sleep(10);
            }

            // 只有Bool类型映射到可写布尔地址；线圈和离散输入沿用既有不复位行为。
            if (param.Reset && param.Type == ModbusRead.RegistersType.Bool)
                param.modbus.Write(param.Address, false);

            return Task.CompletedTask;
        }

        /// <summary>按配置类型读取一个Modbus当前值，供触发条件比较。</summary>
        private static object ReadTriggerValue(NodeParamModbusSoftTrigger param)
        {
            switch (param.Type)
            {
                case ModbusRead.RegistersType.Bool: return GetFirstValue(param.modbus.ReadBool(param.Address, 1));
                case ModbusRead.RegistersType.Short: return GetFirstValue(param.modbus.ReadInt16(param.Address, 1));
                case ModbusRead.RegistersType.UShort: return GetFirstValue(param.modbus.ReadUInt16(param.Address, 1));
                case ModbusRead.RegistersType.Int: return GetFirstValue(param.modbus.ReadInt32(param.Address, 1));
                case ModbusRead.RegistersType.UInt: return GetFirstValue(param.modbus.ReadUInt32(param.Address, 1));
                case ModbusRead.RegistersType.Float: return GetFirstValue(param.modbus.ReadFloat(param.Address, 1));
                case ModbusRead.RegistersType.Double: return GetFirstValue(param.modbus.ReadDouble(param.Address, 1));
                case ModbusRead.RegistersType.Long: return GetFirstValue(param.modbus.ReadInt64(param.Address, 1));
                case ModbusRead.RegistersType.ULong: return GetFirstValue(param.modbus.ReadUInt64(param.Address, 1));
                case ModbusRead.RegistersType.线圈: return GetFirstValue(param.modbus.ReadCoils(param.Address, 1));
                case ModbusRead.RegistersType.离散输入: return GetFirstValue(param.modbus.ReadDiscretes(param.Address, 1));
                default: throw new InvalidOperationException($"Modbus软触发不支持读取数据类型：{param.Type}。");
            }
        }

        /// <summary>提取单值读取结果；空结果按通信异常处理，避免错误触发。</summary>
        private static T GetFirstValue<T>(T[] values)
        {
            if (values == null || values.Length == 0)
                throw new InvalidOperationException("Modbus读取未返回数据。");
            return values[0];
        }
    }
}
