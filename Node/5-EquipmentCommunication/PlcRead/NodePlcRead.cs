using HslCommunication.Profinet.Melsec;
using Logger;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TDJS_Vision.Device.PLC;

namespace TDJS_Vision.Node._5_EquipmentCommunication.PlcRead
{
    /// <summary>读取 PLC 数据，并按当前配置公开可订阅的单值结果。</summary>
    public class NodePlcRead : NodeBase, IDynamicResultVariableProvider, IDynamicResultVariableTypeProvider
    {
        /// <summary>保留PLC字符串中的全部空格与空白字符，仅按协议空字符终止符截断。</summary>
        internal static string NormalizeReadString(string value, TDJS_Vision.Device.DeviceBrand brand)
        {
            if (value == null)
                return null;

            // ASCII空格是有效业务字符；只有NUL才表示PLC定长缓冲区的字符串结束位置。
            int terminatorIndex = value.IndexOf('\0');
            return terminatorIndex < 0 ? value : value.Substring(0, terminatorIndex);
        }

        /// <summary>初始化 PLC 读取节点和参数界面。</summary>
        public NodePlcRead(int nodeId, string nodeName, Process process, NodeType nodeType) : base(nodeId, nodeName, process, nodeType)
        {
            ParamForm = new ParamFormPlcRead();
            Result = new NodeResultPlcRead();
        }

        /// <summary>根据已保存的地址和类型发布变量，尚未连接或运行也能配置订阅。</summary>
        public IEnumerable<string> GetDynamicResultVariableNames()
        {
            var param = ParamForm?.Params as NodeParamPlcRead;
            return PlcReadDynamicVariable.BuildNames(param?.Address, param?.DataType);
        }

        /// <summary>提供 PLC 单个读取值的真实类型，供订阅筛选和条件运算使用。</summary>
        public bool TryGetDynamicResultVariableType(string variableName, out Type valueType)
        {
            var param = ParamForm?.Params as NodeParamPlcRead;
            valueType = PlcReadDynamicVariable.GetValueType(param?.DataType);
            return PlcReadDynamicVariable.ResolveIndex(param?.Address, param?.DataType, variableName) >= 0;
        }

        /// <summary>
        /// 节点运行
        /// </summary>
        public override async Task<NodeReturn> Run(CancellationToken token, bool showLog)
        {
            DateTime startTime = DateTime.Now;

            // 清除上轮数据，失败、取消或禁用时不能让单值订阅读到旧结果。
            if (Result is NodeResultPlcRead previousResult)
                previousResult.ReadResult = null;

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

            var param = (NodeParamPlcRead)ParamForm.Params;

            if (Result is NodeResultPlcRead res)
            {
                try
                {
                    SetStatus(NodeStatus.Unexecuted, "*");
                    await base.CheckTokenCancel(token);

                    //如果没有连接则不运行
                    if (!param.Plc.IsConnect)
                        throw new Exception("设备尚未连接！");

                    #region 读取PLC代码
                    string type = param.DataType;
                    if (param.DataType == typeof(bool).Name)
                    {
                        // 地址中有“-”隔开是多地址
                        string[] adds = param.Address.Split('-');
                        if (adds.Length > 1)
                        {
                            type = typeof(bool[]).Name;
                            var result = await param.Plc.ReadBoolAsync(adds);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                        else if (adds.Length == 1)
                        {
                            var result = await param.Plc.ReadBoolAsync(param.Address, 1);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content[0], type, param.Address);
                        }
                    }
                    else if (param.DataType == typeof(short).Name)
                    {
                        // 地址中有“-”隔开是多地址
                        if (param.Address.Contains("-"))
                        {
                            type = typeof(short[]).Name;
                            string[] adds = param.Address.Split('-');
                            var result = await param.Plc.ReadInt16Async(adds);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                        else
                        {
                            var result = await param.Plc.ReadInt16Async(param.Address);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                    }
                    else if (param.DataType == typeof(int).Name)
                    {
                        // 地址中有“-”隔开是多地址
                        if (param.Address.Contains("-"))
                        {
                            type = typeof(int[]).Name;
                            string[] adds = param.Address.Split('-');
                            var result = await param.Plc.ReadInt32Async(adds);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                        else
                        {
                            var result = await param.Plc.ReadInt32Async(param.Address);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                    }
                    else if (param.DataType == typeof(long).Name)
                    {
                        // 地址中有“-”隔开是多地址
                        if (param.Address.Contains("-"))
                        {
                            type = typeof(long[]).Name;
                            string[] adds = param.Address.Split('-');
                            var result = await param.Plc.ReadInt64Async(adds);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                        else
                        {
                            var result = await param.Plc.ReadInt64Async(param.Address);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                    }
                    else if (param.DataType == typeof(float).Name)
                    {
                        // 地址中有“-”隔开是多地址
                        if (param.Address.Contains("-"))
                        {
                            throw new Exception("暂不支持浮点数多地址读功能！");
                        }
                        else
                        {
                            var result = await param.Plc.ReadFloatAsync(param.Address);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            res.ReadResult = new PlcReadResult(result.Content, type, param.Address);
                        }
                    }
                    else if (param.DataType == typeof(string).Name)
                    {
                        // 地址中有“-”隔开是多地址
                        if (param.Address.Contains("-"))
                        {
                            throw new Exception("暂不支持浮点数多地址读功能！");
                        }
                        else
                        {
                            var result = await param.Plc.ReadStringAsync(param.Address, param.Length, param.StringByteOrder);
                            if (!result.IsSuccess) throw new Exception("读取失败！");
                            // 保留所有空格与空白字符，仅移除NUL终止符后的PLC缓冲区内容，供所有下游订阅共用。
                            res.ReadResult = new PlcReadResult(NormalizeReadString(result.Content, param.Plc.Brand), type, param.Address);
                        }
                    }
                    else
                        throw new Exception("不支持的类型");
                    #endregion

                    var time = SetRunResult(startTime, NodeStatus.Successful);
                    res.RunTime = time;
                    Result = res;
                    string resStr = "[";
                    if (showLog)
                    {
                        #region 构造读取结果字符串
                        if (type == typeof(bool[]).Name)
                        {
                            foreach (var item in (bool[])res.ReadResult.Data)
                            {
                                resStr += (item.ToString() + ",");
                            }
                            resStr = resStr.TrimEnd(',') + "]";
                        }
                        else if (type == typeof(bool).Name)
                        {
                            resStr += (((bool)res.ReadResult.Data).ToString() + "]");
                        }
                        else if (type == typeof(short[]).Name)
                        {
                            foreach (var item in (short[])res.ReadResult.Data)
                            {
                                resStr += (item.ToString() + ",");
                            }
                            resStr = resStr.TrimEnd(',') + "]";
                        }
                        else if (type == typeof(short).Name)
                        {
                            resStr += (((short)res.ReadResult.Data).ToString() + "]");
                        }
                        else if (type == typeof(int[]).Name)
                        {
                            foreach (var item in (int[])res.ReadResult.Data)
                            {
                                resStr += (item.ToString() + ",");
                            }
                            resStr = resStr.TrimEnd(',') + "]";
                        }
                        else if (type == typeof(int).Name)
                        {
                            resStr += (((int)res.ReadResult.Data).ToString() + "]");
                        }
                        else if (type == typeof(long[]).Name)
                        {
                            foreach (var item in (long[])res.ReadResult.Data)
                            {
                                resStr += (item.ToString() + ",");
                            }
                            resStr = resStr.TrimEnd(',') + "]";
                        }
                        else if (type == typeof(long).Name)
                        {
                            resStr += (((long)res.ReadResult.Data).ToString() + "]");
                        }
                        else if (type == typeof(float).Name)
                        {
                            resStr += (((float)res.ReadResult.Data).ToString() + "]");
                        }
                        else if (type == typeof(string).Name)
                        {
                            resStr += (res.ReadResult.Data.ToString() + "]");
                        }
                        #endregion

                        LogHelper.AddLog(MsgLevel.Info, $"节点({ID}.{NodeName})运行成功！({time} ms, 读取结果：{resStr})", true);
                    }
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
                    throw new Exception($"节点({ID}.{NodeName})运行失败！原因:{ex.Message}");
                }
            }
            return new NodeReturn(NodeRunFlag.StopRun);
        }
    }
}
