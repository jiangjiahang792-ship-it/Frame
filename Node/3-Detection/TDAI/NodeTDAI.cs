using Logger;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TDJS_Vision.Device.Modbus;
using TDJS_Vision.Device.PLC;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.TDAI.Parse;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TDAI
{
    /// <summary>
    /// TDAI AI检测节点。
    /// </summary>
    public class NodeTDAI : NodeBase, INodeRuntimePreloader
    {
        /// <summary>
        /// TDAI 必须在模型加载门禁放行后再执行首轮推理预热。
        /// </summary>
        public NodeRuntimePreloadStage RuntimePreloadStage => NodeRuntimePreloadStage.AfterTDAILoad;

        /// <summary>
        /// 获取当前节点是否具备可用于预热的已保存 AI 配置。
        /// </summary>
        public bool HasSavedRuntimeConfiguration
        {
            get
            {
                NodeParamTDAI param = ParamForm?.Params as NodeParamTDAI;
                return param?.AIInputInfo != null &&
                    !string.IsNullOrWhiteSpace(param.AIInputInfo.ModelInfo.ModelPath);
            }
        }

        /// <summary>
        /// 当前检测项配置切换或检测项上下限被运行过程更新时触发。
        /// </summary>
        public event EventHandler<TDAIDetectItemChangedEventArgs> DetectItemConfigChanged;

        public NodeTDAI(int nodeId, string nodeName, Process process, NodeType nodeType) : base(nodeId, nodeName, process, nodeType)
        {
            ParamForm = new ParamFormTDAI(nodeName);
            ParamForm.SetNodeBelong(this);
            Result = new NodeResultTDAI();

            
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

            if(ParamForm is ParamFormTDAI form)
            {
                if (form.Params is NodeParamTDAI param)
                {
                    if (Result is NodeResultTDAI res)
                    {
                        OutputImage subscribedInputImage = null;
                        OutputImage inputImage = null;
                        int? configuredStudyNum = null;
                        List<DetectItemInfo> initialStudyItems = null;
                        try
                        {
                            SetStatus(NodeStatus.Unexecuted, "*");
                            base.CheckTokenCancel(token);

                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测开始{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                            // 清空上次检测结果
                            res.AlgorithmResult.Clear();
                            res.ResetJudgeOk();

                            // 获取图像
                            subscribedInputImage = form.GetOutputImage();
                            inputImage = subscribedInputImage;

                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测,图像获取完毕{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测输入图像摘要：订阅({param.Text1}-{param.Text2})，{BuildOutputImageSummary(inputImage)}", true);
                            EnsureInputImageReady(inputImage, param);
                            inputImage = BuildRoiInputImage(inputImage, param);
                            if (param.RoiEnable)
                                LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测ROI裁剪完成：区域数量={param.RoiRegions.Count}，{BuildOutputImageSummary(inputImage)}", true);
                            EnsureInputImageReady(inputImage, param);
                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测模型检查开始：{BuildModelSummary(param)}", true);
                            await EnsureModelReadyAsync(param);
                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测模型检查通过：{BuildModelSummary(param)}", true);

                            #region 通信获取对应检测项的配置(不是使用固定检测项时)
                            // terminalType端子型号、wireType电线型号、waterproofType防水栓型号
                            string readValue = "未读取";
                            if (!param.IsFixed)
                            {
                                // 使用 ASCII 解码
                                var encoding = Encoding.ASCII;
                                string configName = "";
                                if (param.Device is IPlc plc2)
                                {
//                                    short[] data;
//                                    if (param.ModelName.ToString().Contains("线芯"))
//                                    {
//                                        (terminalType, wireType, waterproofType) = await GetTypeCode(plc2, "D1601");
//                                    }
//                                    else if (param.ModelName.ToString().Contains("端子"))
//                                    {
//                                        (terminalType, wireType, waterproofType) = await GetTypeCode(plc2, "D1631");
//                                    }
//                                    else
//                                    {
//                                        throw new Exception("模型名称不包含关键字：线芯或端子，无法通过PLC获取对应的检测项配置！");
//                                    }
//#if DEBUG
//                                    LogHelper.AddLog(MsgLevel.Debug, $"端子型号({terminalType})，电线型号({wireType})，防水栓型号({waterproofType})", true);
//#endif
//                                    configName = $"{terminalType}_{wireType}_{waterproofType}（{param.ModelName}）";
                                }
                                else if (param.Device is IModbus mod)
                                {
                                    TDAIReadOptions readOptions = param.CommunicationReadOptions ?? new TDAIReadOptions();
                                    readValue = readOptions.Read(mod, param.Adress);
                                    string strVal = readValue;

                                    var matchModel = param.TDAICommuntionParams.FirstOrDefault(m => readOptions.Matches(m.TriggerVal, strVal));
                                    if (matchModel == null || string.IsNullOrWhiteSpace(matchModel.DetectionName))
                                    {
                                        configName = $"{Process.ProcessName}模板{strVal}";
                                    }
                                    else
                                    {
                                        configName = matchModel.DetectionName.Trim();
                                    }
                                    EnsureDetectItemConfig(configName, param.DetectItemName2);
                                    param.CurDetectItemName = configName;
                                    if (Solution.Instance.DetectItemDic.TryGetValue(configName, out initialStudyItems) &&
                                        initialStudyItems != null &&
                                        initialStudyItems.Any(item => item != null && item.NeedsInitialAutoStudy))
                                    {
                                        // 通信新配方只使用当前图像学习一次；浮动百分比继续使用参数界面的设置。
                                        configuredStudyNum = param.StudyNum;
                                        param.StudyNum = 1;
                                        param.IsAutoStudy = true;
                                        LogHelper.AddLog(MsgLevel.Info,
                                            $"检测项({configName})首次运行，开始使用当前图像自动学习一次，学习百分比={param.StudyPercentage}%。",
                                            true);
                                    }
                                    OnDetectItemConfigChanged(configName);
                                }
                                else
                                {
                                    throw new Exception("暂时不支持的通信设备来获取检测项配置！");
                                }

                            }

                            #endregion

                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测,Modbus地址{param.Adress} 获取完毕:{readValue}, {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);

                            // 4种模型检出结果解析
                            int result_count = 0;
                            int keypoint_count = 0;

                            switch (param.Yolo8.ModelType)
                            {
                                case ModelType.DET:

                                    #region 执行推理

                                    List<DetResult> det_results = new List<DetResult>();

                                    var handleDet = param.Yolo8 as Yolo8Det;
                                    if (handleDet == null)
                                        throw new Exception("AI模型句柄类型与DET模型不匹配，请重新加载模型！");
                                    for (int i = 0; i < inputImage.Bitmaps.Count; i++)
                                    {
                                        List<DetResult> tmp = new List<DetResult>();
                                        var img = inputImage.Bitmaps[i];
                                        Rect offsetRect = GetOffsetRect(inputImage, i);
                                        tmp = handleDet.Detect(img, offsetRect.X, offsetRect.Y);

                                        tmp = FilterFourPrismFaceResults(param.ModelName, i, tmp);

                                        det_results.AddRange(tmp);

                                        LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测推理完毕,图像序号:{i + 1},结果数量:{tmp.Count} {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                                    }

                                    #endregion

                                    #region 解析结果

                                    switch (param.ModelName)
                                    {
                                        case ModelName.新端子12类模型:
                                            NewTerminal12Parse.Parse(det_results, det_results.Count, param, Process, ref res, inputImage);
                                            break;
                                        case ModelName.宏晟端子12类模型:
                                            HongShengTerminal12Parse.Parse(det_results, det_results.Count, param, Process, ref res);
                                            if (configuredStudyNum.HasValue && !det_results.Any(result => result.ClassId == 1))
                                            {
                                                // 宏晟通信新配方必须由包含前铆脚的正常品完成首次学习；失败时撤销临时配方并继续输出NG。
                                                string failedConfigName = param.CurDetectItemName;
                                                Solution.Instance.DetectItemDic.Remove(failedConfigName);
                                                res.AlgorithmResult.DetectResults["缺失前铆脚"] = new List<SingleDetectResult>
                                                {
                                                    new SingleDetectResult { Name = "缺失前铆脚", Value = "1", IsOk = false }
                                                };
                                                res.AlgorithmResult.Texts.Add(new ColorText("缺失前铆脚", Color.Red));
                                                res.AlgorithmResult.IsAllOk = false;
                                                param.IsAutoStudy = false;
                                                param.StudyNum = configuredStudyNum.Value;
                                                configuredStudyNum = null;
                                                initialStudyItems = null;
                                                LogHelper.AddLog(MsgLevel.Warn,
                                                    $"宏晟通信新配方({failedConfigName})首次学习失败：缺失前铆脚；已撤销该配方并输出NG。", true);
                                                OnDetectItemConfigChanged(failedConfigName);
                                            }
                                            break;
                                        case ModelName.RL_12类线芯模型:
                                            RL12Parse.Parse(det_results, result_count, param, Process,ref res);
                                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测结果运算完毕{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                                            break;
                                        case ModelName.单根检测端子剥皮模型:
                                            SingleTerminalStrippingParse.Parse(det_results, result_count, param, Process, ref res);
                                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}单根检测端子剥皮AI检测结果运算完毕{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                                            break;
                                        case ModelName.四棱镜检测端子模型:
                                            FourPrismTerminalParse.Parse(det_results, param, Process, ref res);
                                            break;
                                        case ModelName.四棱镜剥皮模型:
                                            FourPrismStripParse.Parse(det_results, param, Process, ref res);
                                            break;
                                        case ModelName.米岸端子模型:
                                            MiAnTerminalParse.Parse(det_results, result_count, param, Process, ref res);
                                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}米岸端子AI检测结果运算完毕{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                                            break;
                                        case ModelName.合压模型:
                                            ClosingTerminals_encrypted_Parse.Parse(det_results, result_count, param, Process,ref res);
                                            break;
                                        case ModelName.AST_工位1模型:
                                            ASTStation1Parse.Parse(det_results, result_count, param, Process, ref res);
                                            break;
                                        case ModelName.AST_工位2模型:
                                            ASTStation2Parse.Parse(det_results, result_count, param, Process, ref res);
                                            break;
                                        case ModelName.AST高曝光线芯模型:
                                            // 高曝光业务每帧只有一个线芯目标；过滤结果必须统一贯通测量、绘制和类别框订阅。
                                            det_results = ASTStation2Parse.KeepHighestScoreHighExposureTarget(det_results);
                                            ASTStation2Parse.Parse(det_results, det_results.Count, param, Process, ref res);
                                            break;
                                        case ModelName.AST_工位3模型:
                                            ASTStation3Parse.Parse(det_results, result_count, param, Process, ref res);
                                            break;
                                        case ModelName.骏伟塑料模型:
                                            JunweiPlasticParse.Parse(det_results, result_count, param, Process, ref res);
                                            break;
                                        case ModelName.亿方舟注塑前模型:
                                            YFZ_Filling_rubber_Front.Parse(det_results, result_count, param, Process, ref res);
                                            break;
                                        case ModelName.亿方舟注塑后模型:
                                            YFZ_Filling_rubber_Back.Parse(det_results, result_count, param, Process, ref res);
                                            break;
                                        case ModelName.亿方舟多端子九类模型:
                                            YFZ_More_Terminal_9Class.Parse(det_results, result_count, param, ref res);
                                            break;
                                        case ModelName.XM_Fakra模型:
                                            // 下游类别框必须复用业务过滤结果，避免重新发布已排除的屏蔽网和飞丝。
                                            det_results = XMSGParse.Parse(det_results, result_count, param, Process,ref res);
                                            break;
                                        case ModelName.多端子模型:
                                            MultiTerminalParse.Parse(det_results, result_count, param, Process,ref res);
                                            break;
                                        case ModelName.多线芯模型:
                                            // 兼容现场已有DET配置；OBB配置在旋转框分支使用同名解析器。
                                            MultiCoreParse.Parse(det_results, det_results.Count, param, Process, ref res);
                                            break;
                                        case ModelName.新宝farka多线芯模型:
                                            // 类别订阅和后续输出必须使用过滤后的框，不能重新输出第三个及之后的胶皮。
                                            det_results = XinbaoFarkaMultiCoreParse.Parse(det_results, det_results.Count, param, Process, ref res);
                                            break;
                                        case ModelName.超声波焊接侧面三类模型:
                                            Ultrasound_Side_3Class.Parse(det_results, det_results.Count, param, ref res);
                                            break;
                                        case ModelName.陶瓷碗缺陷模型:
                                            CeramicBowlParse.Parse(det_results, param, Process, ref res);
                                            break;
                                        case ModelName.焊锡缺陷顶部:
                                            SolderDefectsParse.ParseTop(det_results, param, ref res);
                                            break;
                                        case ModelName.焊锡缺陷侧面:
                                            SolderDefectsParse.ParseSide(det_results, param, ref res);
                                            break;
                                        default:
                                            throw new Exception("不存在的模型名称！");
                                    }
                                    if (param.ModelName != ModelName.四棱镜检测端子模型 &&
                                        param.ModelName != ModelName.四棱镜剥皮模型)
                                        PopulateClassRects(res.AlgorithmResult, param.AIInputInfo, det_results);
                                    #endregion

                                    break;

                                case ModelType.OBB:

                                    #region 执行推理

                                    List<ObbResult> obb_results = new List<ObbResult>();

                                    for (int i = 0; i < inputImage.Bitmaps.Count; i++)
                                    {
                                        List<ObbResult> tmp = new List<ObbResult>();
                                        var handle = param.Yolo8 as Yolo8Obb;
                                        if (handle == null)
                                            throw new Exception("AI模型句柄类型与OBB模型不匹配，请重新加载模型！");
                                        using (Mat img = inputImage.Bitmaps[i].Clone())
                                        {
                                            if (inputImage.Rectangles.Count != 0)
                                            {
                                                tmp = handle.Detect(img, inputImage.Rectangles[i].Location.X, inputImage.Rectangles[i].Location.Y);
                                            }
                                            else
                                            {
                                                tmp = handle.Detect(img);
                                            }
                                        }
                                        obb_results.AddRange(tmp);
                                    }

                                    #endregion

                                    #region 解析结果
                                    // 对输出数据存在宽高互换的情况进行处理
                                    ParseCommon.NormalizeObbResultsInPlace(obb_results);

                                    // 根据所选模型解析旋转框业务结果。
                                    switch (param.ModelName)
                                    {
                                        case ModelName.勒刚端子侧面15类OBB模型:
                                            TerminalSide_C15_Obb.Parse(obb_results, obb_results.Count, param, ref res);
                                            break;
                                        case ModelName.多线芯模型:
                                            MultiCoreParse.Parse(obb_results, obb_results.Count, param, Process, ref res);
                                            break;
                                        case ModelName.新宝farka多线芯模型:
                                            obb_results = XinbaoFarkaMultiCoreParse.Parse(obb_results, obb_results.Count, param, Process, ref res);
                                            break;
                                        case ModelName.半导体晶圆检测模型:
                                            SemiconductorWaferParse.Parse(obb_results, param, Process, ref res);
                                            break;
                                        case ModelName.焊锡缺陷侧面:
                                            SolderDefectsParse.ParseSide(obb_results, param, ref res);
                                            break;
                                        default:
                                            throw new Exception("不存在的模型名称！");
                                    }
                                    PopulateClassRects(res.AlgorithmResult, param.AIInputInfo, obb_results);

                                    #endregion

                                    break;

                                case ModelType.SEG:

                                    if (param.ModelName == ModelName.AST工位1分割模型 &&
                                        (param.AIInputInfo.ClassNames == null ||
                                         !param.AIInputInfo.ClassNames.SequenceEqual(ASTStation1SegParse.ClassNames)))
                                    {
                                        // 从解析器生成期望标签，防止新增类别后提示仍保留旧顺序；同时显示实际加载配置以定位旧文件或缓存。
                                        string actualLabels = param.AIInputInfo.ClassNames == null
                                            ? "未配置" : string.Join("、", param.AIInputInfo.ClassNames);
                                        throw new InvalidOperationException(
                                            $"AST工位1分割模型标签不匹配。期望顺序：{string.Join("、", ASTStation1SegParse.ClassNames)}；" +
                                            $"实际加载：{actualLabels}；AI配置路径：{param.ConfigPath}。请重新选择正确的AI配置并保存，确保运行程序与模型版本一致。");
                                    }

                                    # region 执行推理
                                    List<SegResult> seg_results = new List<SegResult>();

                                    {
                                        List<SegResult> tmp = new List<SegResult>();
                                        var handle = param.Yolo8 as Yolo8Seg;
                                        if (handle == null)
                                            throw new Exception("AI模型句柄类型与SEG模型不匹配，请重新加载模型！");
                                        // 线芯截面只使用矩形统计，跳过SEG掩膜四角提取以降低推理后处理耗时。
                                        bool needMaskBox = param.ModelName != ModelName.RL_线芯截面;
                                        for (int i = 0; i < inputImage.Bitmaps.Count; i++)
                                        {
                                            var img = inputImage.Bitmaps[i];
                                            Rect offsetRect = GetOffsetRect(inputImage, i);
                                            tmp = handle.Detect(img, offsetRect.X, offsetRect.Y, needMaskBox);
                                            seg_results.AddRange(tmp);

                                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测推理完毕,图像序号:{i + 1},结果数量:{tmp.Count} {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                                        }
                                    }
                                    #endregion

                                    #region 解析结果

                                    switch (param.ModelName)
                                    {
                                        case ModelName.RL_线芯截面:
                                            LineCoreFront_C1_Seg.Parse(seg_results, result_count, param, Process, ref res);
                                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测结果运算完毕{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);
                                            LogAlgorithmResultSummary(Process.ProcessName, param, res);
                                            break;
                                        case ModelName.AST工位1分割模型:
                                            ASTStation1SegParse.Parse(seg_results, result_count, param, Process, ref res);
                                            LogAlgorithmResultSummary(Process.ProcessName, param, res);
                                            break;
                                        default:
                                            throw new Exception($"SEG模型名称({param.ModelName})没有对应解析逻辑，请选择支持SEG的模型名称！");
                                    }
                                    PopulateClassRects(res.AlgorithmResult, param.AIInputInfo, seg_results);
                                    break;

                                    #endregion

                                case ModelType.POSE:

                                    // TODO: 根据项目需要解析Ai结果
                                    break;

                                default:
                                    break;
                            }

                            if (configuredStudyNum.HasValue)
                            {
                                CompleteInitialCommunicationStudy(param, res, initialStudyItems);
                                // 只有解析和学习完整成功后才清除标记；异常时保留，下一张图像继续重试。
                                foreach (DetectItemInfo item in initialStudyItems)
                                {
                                    if (item != null)
                                        item.NeedsInitialAutoStudy = false;
                                }
                                param.IsAutoStudy = false;
                                param.StudyNum = configuredStudyNum.Value;
                                configuredStudyNum = null;
                                LogHelper.AddLog(MsgLevel.Info,
                                    $"检测项({param.CurDetectItemName})首次自动学习完成，本次结果已使用学习后的上下限输出。",
                                    true);
                                OnDetectItemConfigChanged(param.CurDetectItemName);
                            }

                            var time = SetRunResult(startTime, NodeStatus.Successful);
                            res.RunTime = time;


                            //显示当前运用的模板,只限于启用
                            if (!param.IsFixed)
                            {
                                res.AlgorithmResult.Texts.Add(new ColorText($"当前模板: {param.CurDetectItemName}", Color.Green));
                            }

                            //Console.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                            LogHelper.AddLog(MsgLevel.Debug, $"流程{Process.ProcessName}AI检测完毕{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")}！", true);

                            // 返回结果
                            Result = res;
                            OnDetectItemConfigChanged(param.CurDetectItemName);
                            if (showLog)
                                LogHelper.AddLog(MsgLevel.Info, $"节点({ID}.{NodeName})运行成功！({time} ms)", true);

                            return new NodeReturn(NodeRunFlag.ContinueRun);
                        }
                        catch (OperationCanceledException)
                        {
                            LogHelper.AddLog(MsgLevel.Warn, $"节点({ID}.{NodeName})运行取消！", true);
                            int time = SetRunResult(startTime, NodeStatus.Unexecuted);
                            Result.RunTime = time;
                            throw new OperationCanceledException($"节点({ID}.{NodeName})运行取消！");
                        }
                        catch (Exception ex)
                        {
                            LogHelper.AddLog(MsgLevel.Fatal, $"节点({ID}.{NodeName})运行失败！原因:{ex.Message}；模型状态：{BuildModelSummary(param)}；输入图像：{BuildOutputImageSummary(inputImage)}", true);
                            LogHelper.AddLog(MsgLevel.Debug, $"节点({ID}.{NodeName})运行失败堆栈：{ex}", true);
                            int time = SetRunResult(startTime, NodeStatus.Failed);
                            Result.RunTime = time;
                            throw new Exception($"节点({ID}.{NodeName})运行失败！原因:{ex.Message}", ex);
                        }
                        finally
                        {
                            if (configuredStudyNum.HasValue)
                            {
                                param.IsAutoStudy = false;
                                param.StudyNum = configuredStudyNum.Value;
                            }
                            if (inputImage != null && !ReferenceEquals(inputImage, subscribedInputImage))
                                inputImage.Dispose();
                        }
                    }
                }
            }
            return new NodeReturn(NodeRunFlag.StopRun);
        }

        /// <summary>
        /// 等待已保存的 TDAI 模型加载完成，并使用虚拟图执行一次无业务副作用的底层推理。
        /// </summary>
        /// <returns>模型预热任务。</returns>
        public async Task PreloadSavedRuntimeAsync()
        {
            NodeParamTDAI param = ParamForm?.Params as NodeParamTDAI;
            if (param == null)
                throw new InvalidOperationException("TDAI节点参数为空，无法执行模型预热。");

            Task modelLoadTask = param.ModelLoadTask ?? Task.CompletedTask;
            await modelLoadTask.ConfigureAwait(false);
            EnsureModelReady(param);

            await Task.Run(() => WarmupModel(param)).ConfigureAwait(false);
        }

        /// <summary>
        /// 直接调用当前模型句柄的推理入口，仅触发运行时初始化与缓存。
        /// </summary>
        /// <param name="param">已完成模型加载的节点参数。</param>
        private static void WarmupModel(NodeParamTDAI param)
        {
            int inputSize = param.AIInputInfo.ModelSize;
            if (inputSize <= 0)
                throw new InvalidOperationException($"TDAI模型输入尺寸无效：{inputSize}。");

            Stopwatch stopwatch = Stopwatch.StartNew();
            using (var warmupImage = new Mat(inputSize, inputSize, MatType.CV_8UC3, Scalar.Black))
            {
                switch (param.Yolo8.ModelType)
                {
                    case ModelType.DET:
                        RequireModelHandle<Yolo8Det>(param).Detect(warmupImage);
                        break;
                    case ModelType.OBB:
                        RequireModelHandle<Yolo8Obb>(param).Detect(warmupImage);
                        break;
                    case ModelType.SEG:
                        RequireModelHandle<Yolo8Seg>(param).Detect(warmupImage, 0, 0, true);
                        break;
                    case ModelType.POSE:
                        RequireModelHandle<Yolo8Pose>(param).Detect(warmupImage);
                        break;
                    case ModelType.CLS:
                        RequireModelHandle<Yolo8Cls>(param).Classify(warmupImage, 1);
                        break;
                    default:
                        throw new NotSupportedException($"当前TDAI模型类型不支持预热：{param.Yolo8.ModelType}。");
                }
            }
            stopwatch.Stop();

            LogHelper.AddLog(
                MsgLevel.Info,
                $"TDAI模型预热完成：节点={param.NodeName}，类型={param.Yolo8.ModelType}，" +
                $"输入={inputSize}x{inputSize}，耗时={stopwatch.ElapsedMilliseconds}毫秒，模型={param.LoadedModelPath}。",
                true);
        }

        /// <summary>
        /// 获取并校验指定类型的模型句柄，防止配置类型与运行句柄不一致时继续预热。
        /// </summary>
        /// <typeparam name="TModel">期望的模型句柄类型。</typeparam>
        /// <param name="param">当前节点参数。</param>
        /// <returns>类型匹配的模型句柄。</returns>
        private static TModel RequireModelHandle<TModel>(NodeParamTDAI param)
            where TModel : class, IYolo8
        {
            TModel model = param.Yolo8 as TModel;
            if (model == null)
            {
                throw new InvalidOperationException(
                    $"TDAI模型句柄类型不匹配，期望={typeof(TModel).Name}，实际={param.Yolo8?.GetType().Name ?? "null"}。");
            }

            return model;
        }

        /// <summary>
        /// 校验AI输入图像是否包含至少一张可读图像，并修正旧输出中可能为空的矩形列表。
        /// </summary>
        /// <param name="inputImage">上游订阅得到的图像输出。</param>
        /// <param name="param">当前AI节点参数。</param>
        private static void EnsureInputImageReady(OutputImage inputImage, NodeParamTDAI param)
        {
            string subscriptionText = BuildSubscriptionText(param);
            if (inputImage == null)
                throw new Exception($"AI输入图像为空，订阅：{subscriptionText}，请检查上游节点是否运行成功！");

            if (inputImage.Bitmaps == null)
                throw new Exception($"AI输入图像列表为空，订阅：{subscriptionText}，请检查上游图像输出！");

            if (inputImage.Bitmaps.Count == 0)
                throw new Exception($"AI输入图像数量为0，订阅：{subscriptionText}，请检查上游图像输出！");

            if (!OutputImage.HasValidImage(inputImage.Bitmaps[0]))
                throw new Exception($"AI输入图像无有效像素，订阅：{subscriptionText}，图像摘要：{BuildOutputImageSummary(inputImage)}");

            if (inputImage.Rectangles == null)
            {
                inputImage.Rectangles = new List<OpenCvSharp.Rect>();
                LogHelper.AddLog(MsgLevel.Warn, $"AI输入图像矩形列表为空，订阅：{subscriptionText}，已按无ROI偏移处理。", true);
            }

            if (inputImage.Rectangles.Count > 0 && inputImage.Rectangles.Count < inputImage.Bitmaps.Count)
            {
                throw new Exception(
                    $"AI输入图像数量({inputImage.Bitmaps.Count})大于ROI数量({inputImage.Rectangles.Count})，订阅：{subscriptionText}，请检查上游裁剪或分割节点！");
            }
        }

        /// <summary>
        /// 根据节点内部 ROI 参数构建实际送入 AI 的图像集合；未启用 ROI 时直接返回原输入。
        /// </summary>
        /// <param name="inputImage">上游订阅得到的图像输出。</param>
        /// <param name="param">当前 AI 节点参数。</param>
        /// <returns>用于 AI 推理的图像输出。</returns>
        private static OutputImage BuildRoiInputImage(OutputImage inputImage, NodeParamTDAI param)
        {
            if (param == null || !param.RoiEnable)
                return inputImage;

            if (param.RoiRegions == null || param.RoiRegions.Count == 0)
                throw new Exception("AI检测已启用ROI，但没有配置任何检测区域。");

            Mat sourceImage = GetRoiSourceImage(inputImage);
            if (!OutputImage.HasValidImage(sourceImage))
                throw new Exception("AI检测ROI裁剪失败，输入图像为空。");

            List<Rect> localRoiRects = BuildRoiRects(param.RoiRegions, sourceImage.Width, sourceImage.Height);
            List<Mat> roiImages = null;
            Mat grayImage = null;
            OutputImage roiOutput = null;
            try
            {
                if (IsFourPrismModel(param.ModelName))
                    roiImages = CropAndRotateFourPrismImages(sourceImage, localRoiRects, param, GetBaseOffsetRect(inputImage));
                else
                    roiImages = CropImages(sourceImage, localRoiRects);
                if (roiImages.Count == 0)
                    throw new Exception("AI检测ROI裁剪失败，没有得到有效ROI图像。");

                grayImage = BuildFirstGrayCrop(inputImage, localRoiRects, roiImages);
                roiOutput = new OutputImage();
                roiOutput.TakeOwnership(roiImages);
                roiOutput.TakeOwnership(grayImage);
                roiOutput.TakeDependency(inputImage);
                roiOutput.SrcImg = sourceImage;
                roiOutput.Bitmaps = roiImages;
                roiOutput.Rectangles = IsFourPrismModel(param.ModelName)
                    ? BuildFourPrismInferenceOffsets(localRoiRects)
                    : BuildOutputRoiRects(localRoiRects, GetBaseOffsetRect(inputImage));
                roiOutput.GrayImg = grayImage;
                roiOutput.DisplayResult = inputImage.DisplayResult;
                return roiOutput;
            }
            catch
            {
                if (roiOutput != null)
                {
                    roiOutput.Dispose();
                }
                else
                {
                    if (roiImages != null)
                    {
                        foreach (Mat roiImage in roiImages)
                            roiImage?.Dispose();
                    }
                    if (grayImage != null && (roiImages == null || !roiImages.Any(image => ReferenceEquals(image, grayImage))))
                        grayImage.Dispose();
                }
                throw;
            }
        }

        /// <summary>判断模型是否使用四面ROI裁剪、旋转及原图逆变换流程。</summary>
        private static bool IsFourPrismModel(ModelName modelName)
        {
            return modelName == ModelName.四棱镜检测端子模型 || modelName == ModelName.四棱镜剥皮模型;
        }

        /// <summary>按四棱镜业务规则筛选单面的推理结果，集中处理以防端子规则误套到剥皮节点。</summary>
        /// <param name="modelName">当前模型业务类型。</param>
        /// <param name="faceIndex">棱镜面序号，0为正面。</param>
        /// <param name="results">当前面的模型结果。</param>
        /// <returns>允许进入业务解析的结果；四棱镜剥皮四个面均原样返回。</returns>
        internal static List<DetResult> FilterFourPrismFaceResults(
            ModelName modelName, int faceIndex, List<DetResult> results)
        {
            if (results == null)
                return new List<DetResult>();
            if (modelName != ModelName.四棱镜检测端子模型 || faceIndex <= 0)
                return results;

            // 仅端子模型的背面和侧面限制为飞丝、飞胶；剥皮模型四面必须执行全部六项。
            return results.Where(result => result.ClassId == 8 || result.ClassId == 9).ToList();
        }

        /// <summary>按四面参数裁剪并旋转图像，同时保存旋转图坐标回到原图的逆变换。</summary>
        private static List<Mat> CropAndRotateFourPrismImages(
            Mat sourceImage, IReadOnlyList<Rect> rects, NodeParamTDAI param, Rect baseOffset)
        {
            if (rects.Count != 4 || param.RoiRegions == null || param.RoiRegions.Count != 4)
                throw new Exception("四棱镜节点必须配置四个有效ROI。");

            var images = new List<Mat>(4);
            param.FourPrismInverseTransforms = new List<double[]>(4);
            try
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    Rect rect = rects[i];
                    using (Mat crop = new Mat(sourceImage, rect))
                    using (Mat forward = Cv2.GetRotationMatrix2D(
                        new OpenCvSharp.Point2f((crop.Width - 1) / 2F, (crop.Height - 1) / 2F),
                        -param.RoiRegions[i].RotationAngle, 1D))
                    using (Mat inverse = new Mat())
                    {
                        var rotated = new Mat();
                        Cv2.WarpAffine(crop, rotated, forward, crop.Size(), InterpolationFlags.Linear,
                            BorderTypes.Constant, Scalar.Black);
                        images.Add(rotated);
                        Cv2.InvertAffineTransform(forward, inverse);
                        param.FourPrismInverseTransforms.Add(new[]
                        {
                            inverse.At<double>(0, 0), inverse.At<double>(0, 1), inverse.At<double>(0, 2) + rect.X + baseOffset.X,
                            inverse.At<double>(1, 0), inverse.At<double>(1, 1), inverse.At<double>(1, 2) + rect.Y + baseOffset.Y
                        });
                    }
                }
                return images;
            }
            catch
            {
                foreach (Mat image in images)
                    image?.Dispose();
                param.FourPrismInverseTransforms.Clear();
                throw;
            }
        }

        /// <summary>为四面结果分配互不重叠的临时坐标段，解析后再统一仿射回原图。</summary>
        private static List<Rect> BuildFourPrismInferenceOffsets(IReadOnlyList<Rect> rects)
        {
            var offsets = new List<Rect>(rects.Count);
            for (int i = 0; i < rects.Count; i++)
                offsets.Add(new Rect(i * FourPrismTerminalParse.FaceCoordinateStride, 0, rects[i].Width, rects[i].Height));
            return offsets;
        }

        /// <summary>
        /// 获取 ROI 裁剪使用的源图，优先使用当前订阅输出的第一张图。
        /// </summary>
        /// <param name="inputImage">上游图像输出。</param>
        /// <returns>用于裁剪的源图。</returns>
        private static Mat GetRoiSourceImage(OutputImage inputImage)
        {
            if (inputImage == null)
                return null;
            if (inputImage.Bitmaps != null && inputImage.Bitmaps.Count > 0 && OutputImage.HasValidImage(inputImage.Bitmaps[0]))
                return inputImage.Bitmaps[0];
            return OutputImage.HasValidImage(inputImage.SrcImg) ? inputImage.SrcImg : null;
        }

        /// <summary>
        /// 将保存的 ROI 参数转换为当前图像范围内的 OpenCV 矩形。
        /// </summary>
        /// <param name="regions">保存的 ROI 参数集合。</param>
        /// <param name="imageWidth">当前图像宽度。</param>
        /// <param name="imageHeight">当前图像高度。</param>
        /// <returns>图像坐标系下的 ROI 矩形集合。</returns>
        private static List<Rect> BuildRoiRects(IEnumerable<TDAIRoiRegion> regions, int imageWidth, int imageHeight)
        {
            var rects = new List<Rect>();
            int index = 0;
            foreach (TDAIRoiRegion region in regions)
            {
                index++;
                if (region == null)
                    continue;
                if (region.Width <= 0F || region.Height <= 0F)
                    throw new Exception($"AI检测ROI区域({FormatRoiName(region, index)})宽高无效。");

                var rotatedRect = new OpenCvSharp.RotatedRect(
                    new OpenCvSharp.Point2f(region.CenterX, region.CenterY),
                    new OpenCvSharp.Size2f(region.Width, region.Height),
                    region.Angle);
                Rect rect = ClampRect(rotatedRect.BoundingRect(), imageWidth, imageHeight);
                if (rect.Width <= 0 || rect.Height <= 0)
                    throw new Exception($"AI检测ROI区域({FormatRoiName(region, index)})超出当前图像范围。");

                rects.Add(rect);
            }

            if (rects.Count == 0)
                throw new Exception("AI检测ROI区域全部无效。");

            return rects;
        }

        /// <summary>
        /// 裁剪多个 ROI 图像，并返回独立 Mat，避免下游推理修改源图。
        /// </summary>
        /// <param name="sourceImage">源图像。</param>
        /// <param name="rects">ROI 矩形集合。</param>
        /// <returns>裁剪图像集合。</returns>
        private static List<Mat> CropImages(Mat sourceImage, IEnumerable<Rect> rects)
        {
            var images = new List<Mat>();
            try
            {
                foreach (Rect rect in rects)
                {
                    using (Mat roi = new Mat(sourceImage, rect))
                    {
                        images.Add(roi.Clone());
                    }
                }

                return images;
            }
            catch
            {
                foreach (Mat image in images)
                    image?.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 构建送入 YOLO 的 ROI 坐标偏移，内部 ROI 叠加上游已有裁剪偏移。
        /// </summary>
        /// <param name="localRoiRects">当前源图局部坐标下的 ROI 矩形。</param>
        /// <param name="baseOffset">上游图像相对原图的偏移。</param>
        /// <returns>相对原图的 ROI 偏移矩形。</returns>
        private static List<Rect> BuildOutputRoiRects(IEnumerable<Rect> localRoiRects, Rect baseOffset)
        {
            var rects = new List<Rect>();
            if (localRoiRects == null)
                return rects;

            foreach (Rect rect in localRoiRects)
            {
                rects.Add(new Rect(
                    rect.X + baseOffset.X,
                    rect.Y + baseOffset.Y,
                    rect.Width,
                    rect.Height));
            }

            return rects;
        }

        /// <summary>
        /// 获取上游输入图像的基础偏移；没有上游 ROI 时返回零偏移。
        /// </summary>
        /// <param name="inputImage">上游图像输出。</param>
        /// <returns>第一张图像对应的上游偏移。</returns>
        private static Rect GetBaseOffsetRect(OutputImage inputImage)
        {
            if (inputImage != null && inputImage.Rectangles != null && inputImage.Rectangles.Count > 0)
                return inputImage.Rectangles[0];

            return new Rect();
        }

        /// <summary>
        /// 为第一张 ROI 图像构建灰度缓存，优先同步裁剪上游灰度图。
        /// </summary>
        /// <param name="inputImage">上游图像输出。</param>
        /// <param name="roiRects">ROI 矩形集合。</param>
        /// <param name="roiImages">已裁剪的 ROI 图像集合。</param>
        /// <returns>第一张 ROI 对应的灰度图。</returns>
        private static Mat BuildFirstGrayCrop(OutputImage inputImage, IReadOnlyList<Rect> roiRects, IReadOnlyList<Mat> roiImages)
        {
            Mat sourceImage = GetRoiSourceImage(inputImage);
            if (roiRects != null &&
                roiRects.Count > 0 &&
                OutputImage.HasValidImage(inputImage?.GrayImg) &&
                OutputImage.HasValidImage(sourceImage) &&
                inputImage.GrayImg.Width == sourceImage.Width &&
                inputImage.GrayImg.Height == sourceImage.Height)
            {
                using (Mat grayRoi = new Mat(inputImage.GrayImg, roiRects[0]))
                {
                    return grayRoi.Clone();
                }
            }

            if (roiImages != null && roiImages.Count > 0)
                return OutputImage.BuildGrayImage(roiImages[0]);

            return null;
        }

        /// <summary>
        /// 获取指定输入图像的坐标偏移矩形。
        /// </summary>
        /// <param name="inputImage">AI 输入图像集合。</param>
        /// <param name="index">图像序号。</param>
        /// <returns>对应 ROI 偏移；没有偏移时返回零矩形。</returns>
        private static Rect GetOffsetRect(OutputImage inputImage, int index)
        {
            if (inputImage != null &&
                inputImage.Rectangles != null &&
                index >= 0 &&
                index < inputImage.Rectangles.Count)
            {
                return inputImage.Rectangles[index];
            }

            return new Rect();
        }

        /// <summary>按模型类别名称保存 DET 原始框，保持推理输出顺序。</summary>
        private static void PopulateClassRects(AlgorithmResult output, AIInputInfo inputInfo, IEnumerable<DetResult> results)
        {
            PopulateClassRects(output, inputInfo, results, item => item.ClassId, item => new ColorRotatedRect(item.Box));
        }

        /// <summary>按模型类别名称保存 OBB 原始框，保持推理输出顺序。</summary>
        private static void PopulateClassRects(AlgorithmResult output, AIInputInfo inputInfo, IEnumerable<ObbResult> results)
        {
            PopulateClassRects(output, inputInfo, results, item => item.class_id, item => new ColorRotatedRect(item));
        }

        /// <summary>按模型类别名称保存 SEG 外接框，保持推理输出顺序。</summary>
        private static void PopulateClassRects(AlgorithmResult output, AIInputInfo inputInfo, IEnumerable<SegResult> results)
        {
            PopulateClassRects(output, inputInfo, results, item => item.ClassId, item => new ColorRotatedRect(item.Rect));
        }

        /// <summary>将有效模型输出写入类别框字典，避免测量节点重复扫描或推断类别。</summary>
        private static void PopulateClassRects<T>(
            AlgorithmResult output,
            AIInputInfo inputInfo,
            IEnumerable<T> results,
            Func<T, int> classIdSelector,
            Func<T, ColorRotatedRect> rectSelector)
        {
            if (output == null)
                return;

            output.ClassRects.Clear();
            if (inputInfo?.ClassNames == null || results == null)
                return;

            foreach (T item in results)
            {
                int classId = classIdSelector(item);
                if (classId < 0 || classId >= inputInfo.ClassNames.Count)
                    continue;

                string className = inputInfo.ClassNames[classId];
                if (string.IsNullOrWhiteSpace(className))
                    className = "类别" + classId;
                if (!output.ClassRects.TryGetValue(className, out List<ColorRotatedRect> classRects))
                {
                    classRects = new List<ColorRotatedRect>();
                    output.ClassRects[className] = classRects;
                }

                ColorRotatedRect rect = rectSelector(item);
                if (rect != null && rect.RotatedRect.size.width > 0F && rect.RotatedRect.size.height > 0F)
                    classRects.Add(rect);
            }
        }

        /// <summary>
        /// 将 ROI 矩形限制在图像范围内。
        /// </summary>
        /// <param name="rect">原始矩形。</param>
        /// <param name="imageWidth">图像宽度。</param>
        /// <param name="imageHeight">图像高度。</param>
        /// <returns>限制后的矩形。</returns>
        private static Rect ClampRect(Rect rect, int imageWidth, int imageHeight)
        {
            int left = Math.Max(0, rect.X);
            int top = Math.Max(0, rect.Y);
            int right = Math.Min(imageWidth, rect.X + rect.Width);
            int bottom = Math.Min(imageHeight, rect.Y + rect.Height);
            return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        /// <summary>
        /// 格式化 ROI 名称，名称为空时使用序号兜底。
        /// </summary>
        /// <param name="region">ROI 参数。</param>
        /// <param name="index">ROI 序号。</param>
        /// <returns>可读 ROI 名称。</returns>
        private static string FormatRoiName(TDAIRoiRegion region, int index)
        {
            return region == null || string.IsNullOrWhiteSpace(region.Name) ? "ROI" + index : region.Name;
        }

        /// <summary>
        /// 构建AI输入图像摘要，避免只看到空引用而无法判断是哪一路图像为空。
        /// </summary>
        /// <param name="inputImage">上游订阅得到的图像输出。</param>
        /// <returns>图像尺寸、列表数量和ROI数量摘要。</returns>
        private static string BuildOutputImageSummary(OutputImage inputImage)
        {
            if (inputImage == null)
                return "OutputImage=null";

            int bitmapCount = inputImage.Bitmaps == null ? -1 : inputImage.Bitmaps.Count;
            int rectangleCount = inputImage.Rectangles == null ? -1 : inputImage.Rectangles.Count;
            string firstBitmap = bitmapCount > 0 ? FormatMat(inputImage.Bitmaps[0]) : "无";
            string firstRectangle = rectangleCount > 0 ? FormatRect(inputImage.Rectangles[0]) : "无";

            return $"SrcImg={FormatMat(inputImage.SrcImg)}，GrayImg={FormatMat(inputImage.GrayImg)}，Bitmaps数量={FormatCount(bitmapCount)}，Bitmaps[0]={firstBitmap}，Rectangles数量={FormatCount(rectangleCount)}，Rectangles[0]={firstRectangle}";
        }

        /// <summary>
        /// 输出AI解析后的可订阅结果摘要，便于远程排查推理有结果但ROI没有可绘制元素的情况。
        /// </summary>
        /// <param name="processName">当前流程名称。</param>
        /// <param name="param">当前AI节点参数。</param>
        /// <param name="result">当前AI节点运行结果。</param>
        private static void LogAlgorithmResultSummary(string processName, NodeParamTDAI param, NodeResultTDAI result)
        {
            AlgorithmResult algorithmResult = result == null ? null : result.AlgorithmResult;
            int detectResultCount = algorithmResult == null || algorithmResult.DetectResults == null
                ? 0
                : algorithmResult.DetectResults.Values.Sum(items => items == null ? 0 : items.Count);
            int rectCount = algorithmResult == null || algorithmResult.Rects == null ? 0 : algorithmResult.Rects.Count;
            int ngRectCount = algorithmResult == null || algorithmResult.RectsNgMap == null
                ? 0
                : algorithmResult.RectsNgMap.Values.Sum(items => items == null ? 0 : items.Count);
            int textCount = algorithmResult == null || algorithmResult.Texts == null ? 0 : algorithmResult.Texts.Count;
            string modelName = param == null ? "参数为空" : param.ModelName.ToString();
            string detectItemName = param == null || string.IsNullOrWhiteSpace(param.CurDetectItemName)
                ? "空"
                : param.CurDetectItemName;

            LogHelper.AddLog(
                MsgLevel.Debug,
                $"流程{processName}AI检测解析结果：模型名称={modelName}，检测项={detectItemName}，检测结果={detectResultCount}，矩形={rectCount}，NG缓存矩形={ngRectCount}，文本={textCount}。",
                true);
        }

        /// <summary>
        /// 构建AI模型加载状态摘要，用于区分模型未加载、加载失败和模型类型不匹配。
        /// </summary>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>模型路径、句柄、加载任务和最后错误摘要。</returns>
        private static string BuildModelSummary(NodeParamTDAI param)
        {
            if (param == null)
                return "参数=null";

            string configModelType = param.AIInputInfo == null ? "配置未加载" : param.AIInputInfo.ModelInfo.ModelType.ToString();
            string configModelPath = param.AIInputInfo == null ? "配置未加载" : param.AIInputInfo.ModelInfo.ModelPath;
            string handleModelType = param.Yolo8 == null ? "句柄=null" : param.Yolo8.ModelType.ToString();
            string loadedPath = string.IsNullOrWhiteSpace(param.LoadedModelPath) ? "空" : param.LoadedModelPath;
            string loadError = string.IsNullOrWhiteSpace(param.LastModelLoadError) ? "无" : param.LastModelLoadError;

            return $"配置路径={param.ConfigPath ?? "空"}，模型路径={configModelPath ?? "空"}，配置类型={configModelType}，句柄类型={handleModelType}，加载任务={FormatTaskStatus(param.ModelLoadTask)}，已加载路径={loadedPath}，最后加载错误={loadError}";
        }

        /// <summary>
        /// 格式化图像尺寸和通道数。
        /// </summary>
        /// <param name="image">待格式化的图像。</param>
        /// <returns>图像可读状态摘要。</returns>
        private static string FormatMat(OpenCvSharp.Mat image)
        {
            if (image == null)
                return "null";

            try
            {
                if (image.Empty())
                    return "空Mat";

                return $"{image.Width}x{image.Height}x{image.Channels()}";
            }
            catch (Exception ex)
            {
                return $"不可读({ex.Message})";
            }
        }

        /// <summary>
        /// 格式化ROI矩形范围。
        /// </summary>
        /// <param name="rect">待格式化的ROI矩形。</param>
        /// <returns>矩形坐标和尺寸。</returns>
        private static string FormatRect(OpenCvSharp.Rect rect)
        {
            return $"X={rect.X},Y={rect.Y},W={rect.Width},H={rect.Height}";
        }

        /// <summary>
        /// 格式化列表数量，-1表示列表对象本身为空。
        /// </summary>
        /// <param name="count">列表数量。</param>
        /// <returns>数量文本。</returns>
        private static string FormatCount(int count)
        {
            return count < 0 ? "null" : count.ToString();
        }

        /// <summary>
        /// 格式化模型加载任务状态。
        /// </summary>
        /// <param name="task">模型加载任务。</param>
        /// <returns>任务状态文本。</returns>
        private static string FormatTaskStatus(Task task)
        {
            return task == null ? "null" : task.Status.ToString();
        }

        /// <summary>
        /// 获取当前AI节点订阅来源文本。
        /// </summary>
        /// <param name="param">当前AI节点参数。</param>
        /// <returns>订阅来源文本。</returns>
        private static string BuildSubscriptionText(NodeParamTDAI param)
        {
            if (param == null)
                return "参数=null";

            return $"{param.Text1 ?? "空"}-{param.Text2 ?? "空"}";
        }

        /// <summary>
        /// 等待AI模型异步加载结束，并校验当前句柄可用于推理。
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        private static async Task EnsureModelReadyAsync(NodeParamTDAI param)
        {
            if (param == null)
                throw new Exception("AI节点参数为空，不能运行推理！");

            Task loadTask = param.ModelLoadTask;
            if (loadTask != null && !loadTask.IsCompleted)
                await loadTask.ConfigureAwait(false);

            EnsureModelReady(param);
        }

        /// <summary>
        /// 通知外部界面刷新当前检测项配置。
        /// </summary>
        /// <param name="detectItemName">当前检测项名称。</param>
        private void OnDetectItemConfigChanged(string detectItemName)
        {
            if (string.IsNullOrWhiteSpace(detectItemName))
                return;

            DetectItemConfigChanged?.Invoke(this, new TDAIDetectItemChangedEventArgs(this, detectItemName));
        }

        /// <summary>
        /// 确保当前检测项配置存在，不存在时从默认模板复制一份。
        /// </summary>
        /// <param name="detectItemName">当前通信解析出来的检测项名称。</param>
        /// <param name="defaultTemplateName">用于复制的默认模板检测项名称。</param>
        public static void EnsureDetectItemConfig(string detectItemName, string defaultTemplateName)
        {
            if (Solution.Instance.DetectItemDic == null)
                Solution.Instance.DetectItemDic = new Dictionary<string, List<DetectItemInfo>>();

            if (string.IsNullOrWhiteSpace(detectItemName))
                throw new Exception("当前检测项名称为空，无法创建检测项配置！");

            detectItemName = detectItemName.Trim();

            if (Solution.Instance.DetectItemDic.ContainsKey(detectItemName))
                return;

            if (string.IsNullOrWhiteSpace(defaultTemplateName))
                throw new Exception($"检测项({detectItemName})不存在，且默认模板未设置！");

            defaultTemplateName = defaultTemplateName.Trim();

            if (!Solution.Instance.DetectItemDic.TryGetValue(defaultTemplateName, out List<DetectItemInfo> defaultTemplate) || defaultTemplate == null)
                throw new Exception($"检测项({detectItemName})不存在，且默认模板({defaultTemplateName})不存在！");

            List<DetectItemInfo> newItems = CloneDetectItems(defaultTemplate);
            if (newItems.Count == 0)
                throw new Exception($"检测项({detectItemName})无法创建，默认模板({defaultTemplateName})没有检测项！");

            // 配方可能在通信配置界面提前创建，因此把待学习状态随配方本身保存到方案中。
            newItems[0].NeedsInitialAutoStudy = true;
            Solution.Instance.DetectItemDic[detectItemName] = newItems;
            LogHelper.AddLog(MsgLevel.Info, $"检测项({detectItemName})不存在，已从默认模板({defaultTemplateName})复制。", true);
        }

        /// <summary>
        /// 完成通信新配方的首次学习，并按照学习后的上下限刷新本次可订阅判定结果。
        /// 已实现一键学习的解析器会直接使用其学习结果；未实现学习收尾的解析器使用检测明细兜底生成数值公差。
        /// </summary>
        /// <param name="param">当前目标分类节点参数。</param>
        /// <param name="result">当前图像的解析结果。</param>
        /// <param name="items">当前通信配方检测项。</param>
        private static void CompleteInitialCommunicationStudy(
            NodeParamTDAI param,
            NodeResultTDAI result,
            List<DetectItemInfo> items)
        {
            if (param == null || result?.AlgorithmResult == null || items == null)
                throw new InvalidOperationException("通信新配方首次学习失败：检测参数或结果为空。");

            Dictionary<string, List<SingleDetectResult>> detectResults = result.AlgorithmResult.DetectResults;
            if (param.IsAutoStudy)
            {
                var samples = new Dictionary<string, List<float>>();
                if (detectResults != null)
                {
                    foreach (KeyValuePair<string, List<SingleDetectResult>> pair in detectResults)
                    {
                        List<float> values = pair.Value?
                            .Where(value => value != null)
                            .Select(value => TryParseStudyValue(value.Value, out float number) ? (float?)number : null)
                            .Where(value => value.HasValue)
                            .Select(value => value.Value)
                            .ToList();
                        if (values != null && values.Count > 0)
                            samples[pair.Key] = values;
                    }
                }

                if (samples.Count == 0)
                    throw new InvalidOperationException("通信新配方首次学习失败：当前图像没有可用于学习的数值检测结果。");

                ParseCommon.SetDetectItemMinMax(items, samples, param.StudyPercentage);
                param.IsAutoStudy = false;
            }

            // 学习模式下解析器通常先按OK显示；这里使用刚生成的上下限重新计算正式输出。
            if (detectResults == null)
                return;

            foreach (KeyValuePair<string, List<SingleDetectResult>> pair in detectResults)
            {
                DetectItemInfo item = items.FirstOrDefault(candidate =>
                    candidate != null && string.Equals(candidate.Name, pair.Key, StringComparison.Ordinal));
                if (item == null || pair.Value == null)
                    continue;

                foreach (SingleDetectResult singleResult in pair.Value)
                {
                    if (singleResult != null && TryParseStudyValue(singleResult.Value, out float value))
                        singleResult.IsOk = ParseCommon.IsValueWithinLimits(item, value);
                }
            }

            result.AlgorithmResult.IsAllOk = detectResults.Values
                .Where(values => values != null)
                .SelectMany(values => values)
                .Where(value => value != null)
                .All(value => value.IsOk);
        }

        /// <summary>按当前客户端区域和不变区域依次解析学习数值。</summary>
        private static bool TryParseStudyValue(string text, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
                   float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// 根据通信配置批量补齐检测项配置，空检测项名称按“模板+触发值”生成。
        /// </summary>
        /// <param name="communicationParams">通信触发值和检测项名称映射集合。</param>
        /// <param name="defaultTemplateName">用于复制的默认模板检测项名称。</param>
        public static void EnsureCommunicationDetectItemConfigs(IEnumerable<TDAICommuntionParam> communicationParams, string defaultTemplateName)
        {
            if (communicationParams == null)
                return;

            foreach (var communicationParam in communicationParams)
            {
                if (communicationParam == null)
                    continue;

                string detectItemName = communicationParam.DetectionName;
                if (string.IsNullOrWhiteSpace(detectItemName))
                {
                    if (string.IsNullOrWhiteSpace(communicationParam.TriggerVal))
                        continue;

                    detectItemName = $"模板{communicationParam.TriggerVal.Trim()}";
                    communicationParam.DetectionName = detectItemName;
                }
                else
                {
                    detectItemName = detectItemName.Trim();
                    communicationParam.DetectionName = detectItemName;
                }

                EnsureDetectItemConfig(detectItemName, defaultTemplateName);
            }
        }

        /// <summary>
        /// 复制检测项模板，避免新检测项和默认模板共用同一批检测项对象。
        /// </summary>
        /// <param name="sourceItems">默认模板中的检测项集合。</param>
        /// <returns>新的检测项配置集合。</returns>
        private static List<DetectItemInfo> CloneDetectItems(List<DetectItemInfo> sourceItems)
        {
            return sourceItems.Select(item => new DetectItemInfo
            {
                Name = item.Name,
                MinValue = item.MinValue,
                MaxValue = item.MaxValue,
                Enable = item.Enable,
                IsCountItem = item.IsCountItem,
                IsManualTuningHidden = item.IsManualTuningHidden,
                Compensation = item.Compensation,
                NeedsInitialAutoStudy = item.NeedsInitialAutoStudy,
                PlugColor = item.PlugColor?.Clone(),
                CurValue = item.CurValue
            }).ToList();
        }

        /// <summary>
        /// 校验AI模型句柄与当前配置是否一致。
        /// </summary>
        /// <param name="param"></param>
        private static void EnsureModelReady(NodeParamTDAI param)
        {
            if (param.AIInputInfo == null)
                throw new Exception("AI配置未加载或解析失败，请重新选择配置文件并保存参数！");

            string modelPath = param.AIInputInfo.ModelInfo.ModelPath;
            if (string.IsNullOrWhiteSpace(modelPath))
                throw new Exception("AI模型路径为空，请检查AI配置文件！");

            if (param.Yolo8 == null)
            {
                string reason = string.IsNullOrWhiteSpace(param.LastModelLoadError) ? "" : $" 最后一次加载失败原因：{param.LastModelLoadError}";
                throw new Exception($"AI模型未加载成功，不能运行推理！模型路径：{modelPath}{reason}");
            }

            if (!string.IsNullOrWhiteSpace(param.LoadedModelPath) &&
                !string.Equals(param.LoadedModelPath, modelPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"AI模型路径已变更但新模型未加载成功，不能运行推理！配置模型路径：{modelPath}，已加载模型路径：{param.LoadedModelPath}");
            }

            if (param.Yolo8.ModelType != param.AIInputInfo.ModelInfo.ModelType)
            {
                throw new Exception(
                    $"AI模型句柄类型({param.Yolo8.ModelType})与配置类型({param.AIInputInfo.ModelInfo.ModelType})不一致，请重新加载模型！");
            }
        }

    }

    /// <summary>
    /// AI检测项配置切换事件参数。
    /// </summary>
    public class TDAIDetectItemChangedEventArgs : EventArgs
    {
        /// <summary>
        /// 触发检测项切换的AI节点。
        /// </summary>
        public NodeTDAI Node { get; }

        /// <summary>
        /// 当前通信或固定模式选中的检测项名称。
        /// </summary>
        public string DetectItemName { get; }

        /// <summary>
        /// 初始化AI检测项配置切换事件参数。
        /// </summary>
        /// <param name="node">触发检测项切换的AI节点。</param>
        /// <param name="detectItemName">当前检测项名称。</param>
        public TDAIDetectItemChangedEventArgs(NodeTDAI node, string detectItemName)
        {
            Node = node;
            DetectItemName = detectItemName;
        }
    }
}
