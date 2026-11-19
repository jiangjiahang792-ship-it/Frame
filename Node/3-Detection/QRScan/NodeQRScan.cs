using Logger;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using TDJS_Vision.Node._3_Detection.TDAI;
using QRCodeRecognitionDemo.Models;
using System.Linq;

namespace TDJS_Vision.Node._3_Detection.QRScan
{
    public class NodeQRScan : NodeBase
    {
        public NodeQRScan(int nodeId, string nodeName, Process process, NodeType nodeType) : base(nodeId, nodeName, process, nodeType)
        {
            var form = new NodeParamFormQRScan(process, this);
            form.SetNodeBelong(this);
            ParamForm = form;
            Result = new NodeResultQRScan();
        }

        /// <summary>
        /// 节点运行
        /// </summary>
        public override async Task<NodeReturn> Run(CancellationToken token, bool showLog)
        {
            DateTime startTime = DateTime.Now;
            // 参数合法性校验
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

            if (ParamForm is NodeParamFormQRScan form)
            {
                if (ParamForm.Params is NodeParamQRScan param)
                {
                    try
                    {
                        // 初始化状态
                        SetStatus(NodeStatus.Unexecuted, "*");
                        base.CheckTokenCancel(token);

                        NodeResultQRScan res = (NodeResultQRScan)Result;
                        using (BarcodeRecognitionResult recognitionResult = await form.RecognizeAsync(false))
                        {
                            base.CheckTokenCancel(token);
                            string[] codes = recognitionResult.Items
                                .Select(item => item.Content)
                                .Where(content => !string.IsNullOrWhiteSpace(content))
                                .ToArray();
                            if (codes.Length == 0)
                            {
                                // 保留旧节点的空值协议，避免既有通信和存图方案发生行为变化。
                                codes = new[] { "null          " };
                            }

                            bool isOk = codes[0] != "null          ";
                            res.Codes = codes;
                            res.FirstCode = codes[0];
                            res.Result.Clear();
                            if (!isOk)
                            {
                                res.Result.Texts.Add(new ColorText("条码识别结果：[空]", Color.Red));
                            }
                            else
                            {
                                for (int index = 0; index < recognitionResult.Items.Count; index++)
                                {
                                    var item = recognitionResult.Items[index];
                                    res.Result.Texts.Add(new ColorText(
                                        $"条码识别结果{index + 1}（{item.CodeType}）：\n{item.Content}",
                                        Color.Green));
                                }
                            }

                            res.Result.IsAllOk = isOk;
                            int time = SetRunResult(startTime, NodeStatus.Successful);
                            res.RunTime = time;
                            Result = res;
                            if (showLog)
                            {
                                LogHelper.AddLog(MsgLevel.Info,
                                    $"节点({ID}.{NodeName})运行成功！({time} ms，条码数据为：“{codes[0]}”)", true);
                            }

                            return new NodeReturn(NodeRunFlag.ContinueRun);
                        }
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
    }
}
