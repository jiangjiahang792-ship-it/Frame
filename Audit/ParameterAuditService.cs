using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Logger;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TDJS_Vision.Forms.Login;

namespace TDJS_Vision.Audit
{
    /// <summary>
    /// 参数审计上下文，描述一次参数保存所在的方案、流程、窗口和节点。
    /// </summary>
    public sealed class ParameterAuditContext
    {
        /// <summary>记录类型，例如“节点参数修改”或“手动调参”。</summary>
        public string RecordType { get; set; }
        /// <summary>方案名称或方案文件名。</summary>
        public string SolutionName { get; set; }
        /// <summary>流程名称；主页面调参没有流程时为空。</summary>
        public string ProcessName { get; set; }
        /// <summary>参数所在窗口名称。</summary>
        public string WindowName { get; set; }
        /// <summary>节点显示名称。</summary>
        public string NodeName { get; set; }
        /// <summary>补充说明，例如颜色配置文件路径。</summary>
        public string Description { get; set; }
    }

    /// <summary>
    /// 单条参数审计记录。该模型只描述配置变化，不描述流程运行过程。
    /// </summary>
    public sealed class ParameterAuditRecord
    {
        /// <summary>记录生成时间。</summary>
        public DateTime Time { get; set; }
        /// <summary>操作发生时的权限级别。</summary>
        public string Permission { get; set; }
        /// <summary>记录类型。</summary>
        public string RecordType { get; set; }
        /// <summary>方案名称。</summary>
        public string SolutionName { get; set; }
        /// <summary>流程或窗口名称。</summary>
        public string ProcessOrWindow { get; set; }
        /// <summary>节点名称。</summary>
        public string NodeName { get; set; }
        /// <summary>参数中文名称。</summary>
        public string ParameterName { get; set; }
        /// <summary>修改前的可读值。</summary>
        public string OldValue { get; set; }
        /// <summary>修改后的可读值。</summary>
        public string NewValue { get; set; }
        /// <summary>保存结果。</summary>
        public string Result { get; set; }
        /// <summary>附加说明。</summary>
        public string Description { get; set; }
    }

    /// <summary>
    /// 参数审计记录器接口，便于测试时替换为内存实现。
    /// </summary>
    public interface IParameterAuditRecorder
    {
        /// <summary>记录字典中的变化项。</summary>
        void RecordDictionaryChanges(ParameterAuditContext context, IDictionary<string, string> before, IDictionary<string, string> after);

        /// <summary>比较两个 JSON 快照并记录变化项。</summary>
        void RecordObjectChanges(ParameterAuditContext context, string beforeJson, string afterJson);

        /// <summary>记录一个本地文件配置前后快照的变化。</summary>
        void RecordFileChanges(ParameterAuditContext context, string filePath, string beforeJson, string afterJson);
    }

    /// <summary>
    /// 参数审计服务的进程级入口。未启动时所有调用均为空操作，避免影响旧逻辑。
    /// </summary>
    public static class ParameterAuditService
    {
        /// <summary>当前记录器。</summary>
        public static IParameterAuditRecorder Current { get; private set; }

        /// <summary>
        /// 启动后台参数审计写入器。
        /// </summary>
        /// <param name="directory">审计文件目录。</param>
        public static void Start(string directory)
        {
            Stop();
            Current = new CsvParameterAuditRecorder(directory);
        }

        /// <summary>停止记录器并尽量排空待写入记录。</summary>
        public static void Stop()
        {
            IDisposable disposable = Current as IDisposable;
            Current = null;
            disposable?.Dispose();
        }

        /// <summary>创建客户端默认的可写审计目录。</summary>
        public static string GetDefaultDirectory()
        {
            // 用户要求审计文件与客户端程序一起放在运行目录，便于现场直接查看和带走。
            string directory = Path.Combine(Application.StartupPath, "参数修改审计");
            Directory.CreateDirectory(directory);
            return directory;
        }
    }

    /// <summary>
    /// JSON 快照和差异工具。快照只在参数窗体打开或保存时使用，不进入流程运行线程。
    /// </summary>
    public static class ParameterAuditSnapshot
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.None,
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
            NullValueHandling = NullValueHandling.Include,
            Formatting = Formatting.None
        };

        /// <summary>把参数对象转换为稳定 JSON 快照。</summary>
        public static string Capture(object value)
        {
            if (value == null)
                return "null";

            try
            {
                return JsonConvert.SerializeObject(value, Settings);
            }
            catch (Exception ex)
            {
                LogHelper.AddLog(MsgLevel.Warn, "参数审计快照生成失败，已跳过本次对象审计：" + ex.Message, true);
                return string.Empty;
            }
        }

        /// <summary>把 JSON 快照展开为参数路径和值。</summary>
        public static IDictionary<string, string> Flatten(string json)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(json))
                return result;

            try
            {
                FlattenToken(JToken.Parse(json), "$", result);
            }
            catch (Exception ex)
            {
                LogHelper.AddLog(MsgLevel.Warn, "参数审计快照解析失败，已跳过本次对象审计：" + ex.Message, true);
            }

            return result;
        }

        private static void FlattenToken(JToken token, string path, IDictionary<string, string> result)
        {
            if (token is JObject obj)
            {
                foreach (JProperty property in obj.Properties())
                    FlattenToken(property.Value, path == "$" ? property.Name : path + "." + property.Name, result);
                return;
            }

            if (token is JArray array)
            {
                if (array.Count == 0)
                    result[path] = string.Empty;
                for (int i = 0; i < array.Count; i++)
                    FlattenToken(array[i], path + "[" + i + "]", result);
                return;
            }

            result[path] = FormatToken(token);
        }

        /// <summary>把 JSON 值格式化为审计可读文本。</summary>
        public static string FormatToken(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
                return string.Empty;
            if (token.Type == JTokenType.Boolean)
                return token.Value<bool>() ? "开启" : "关闭";
            if (token.Type == JTokenType.String)
                return token.Value<string>();
            return token.ToString(Formatting.None);
        }

        /// <summary>把常见英文属性路径转换为中文名称，未收录项保留原路径。</summary>
        public static string GetDisplayName(string path)
        {
            string key = path ?? string.Empty;
            string collectionPrefix = string.Empty;
            int profilesIndex = key.IndexOf("Profiles[", StringComparison.OrdinalIgnoreCase);
            if (profilesIndex >= 0)
            {
                int start = profilesIndex + "Profiles[".Length;
                int end = key.IndexOf(']', start);
                if (end > start)
                    collectionPrefix = "颜色配置[" + key.Substring(start, end - start) + "]/";
            }
            int dot = key.LastIndexOf('.');
            if (dot >= 0) key = key.Substring(dot + 1);
            int bracket = key.IndexOf('[');
            if (bracket >= 0) key = key.Substring(0, bracket);

            string displayName;
            switch (key)
            {
                case "ScoreThreshold": displayName = "识别分数"; break;
                case "ScoreNMS": displayName = "NMS分数"; break;
                case "MinValue": displayName = "下限"; break;
                case "MaxValue": displayName = "上限"; break;
                case "Enable": displayName = "启用状态"; break;
                case "TemplateFileName": displayName = "颜色配置文件"; break;
                case "ToleranceL": displayName = "LAB亮度容差"; break;
                case "ToleranceA": displayName = "LAB A通道容差"; break;
                case "ToleranceB": displayName = "LAB B通道容差"; break;
                case "TargetLab": displayName = "目标LAB颜色"; break;
                case "MinArea": displayName = "最小面积"; break;
                case "IsOpenWidthCheck": displayName = "面积检测项"; break;
                case "MinWidth": displayName = "面积下限"; break;
                case "MaxWidth": displayName = "面积上限"; break;
                case "IsOpenWidthBCheck": displayName = "面积比例检测项"; break;
                case "MinWidthB": displayName = "面积比例下限"; break;
                case "MaxWidthB": displayName = "面积比例上限"; break;
                case "ExposureTime": displayName = "曝光时间"; break;
                case "Gain": displayName = "增益"; break;
                case "RoiEnable": displayName = "ROI开关"; break;
                default: displayName = path ?? string.Empty; break;
            }

            return collectionPrefix + displayName;
        }
    }

    /// <summary>
    /// 按天写入 UTF-8 BOM CSV 的后台审计记录器。
    /// </summary>
    public sealed class CsvParameterAuditRecorder : IParameterAuditRecorder, IDisposable
    {
        private const int QueueCapacity = 5000;
        private const int MaxFieldLength = 500;
        private const string Header = "时间,权限,记录类型,方案,流程/窗口,节点,参数名称,原值,新值,结果,说明";
        private readonly string directory;
        private readonly BlockingCollection<ParameterAuditRecord> queue = new BlockingCollection<ParameterAuditRecord>(QueueCapacity);
        private readonly Task writerTask;
        /// <summary>关闭开始时的UTC时钟刻度，限定持续文件占用下的后台排空时间。</summary>
        private long shutdownStartedTicks;
        private int disposed;

        /// <summary>创建后台写入器。</summary>
        public CsvParameterAuditRecorder(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("审计目录不能为空。", nameof(directory));
            this.directory = directory;
            Directory.CreateDirectory(directory);
            writerTask = Task.Factory.StartNew(WriteLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        /// <inheritdoc />
        public void RecordDictionaryChanges(ParameterAuditContext context, IDictionary<string, string> before, IDictionary<string, string> after)
        {
            Dictionary<string, string> oldValues = before == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(before, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> newValues = after == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(after, StringComparer.OrdinalIgnoreCase);

            foreach (string key in oldValues.Keys.Union(newValues.Keys, StringComparer.OrdinalIgnoreCase))
            {
                string oldValue = oldValues.ContainsKey(key) ? oldValues[key] : string.Empty;
                string newValue = newValues.ContainsKey(key) ? newValues[key] : string.Empty;
                if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
                    continue;
                Enqueue(CreateRecord(context, ParameterAuditSnapshot.GetDisplayName(key), oldValue, newValue, "成功", null));
            }
        }

        /// <inheritdoc />
        public void RecordObjectChanges(ParameterAuditContext context, string beforeJson, string afterJson)
        {
            RecordDictionaryChanges(context, ParameterAuditSnapshot.Flatten(beforeJson), ParameterAuditSnapshot.Flatten(afterJson));
        }

        /// <inheritdoc />
        public void RecordFileChanges(ParameterAuditContext context, string filePath, string beforeJson, string afterJson)
        {
            ParameterAuditContext fileContext = new ParameterAuditContext
            {
                RecordType = context == null ? "颜色配置修改" : context.RecordType,
                SolutionName = context == null ? string.Empty : context.SolutionName,
                ProcessName = context == null ? string.Empty : context.ProcessName,
                WindowName = context == null ? "LAB颜色配置" : context.WindowName,
                NodeName = context == null ? string.Empty : context.NodeName,
                Description = "本地文件：" + (filePath ?? string.Empty)
            };
            RecordObjectChanges(fileContext, beforeJson, afterJson);
        }

        private static ParameterAuditRecord CreateRecord(ParameterAuditContext context, string name, string oldValue, string newValue, string result, string description)
        {
            string processOrWindow = context == null ? string.Empty : (context.ProcessName ?? string.Empty);
            if (string.IsNullOrWhiteSpace(processOrWindow) && context != null)
                processOrWindow = context.WindowName;

            return new ParameterAuditRecord
            {
                Time = DateTime.Now,
                Permission = GetRoleName(UserPermissionContext.CurrentRole),
                RecordType = context == null ? "参数修改" : context.RecordType,
                SolutionName = context == null ? string.Empty : context.SolutionName,
                ProcessOrWindow = processOrWindow,
                NodeName = context == null ? string.Empty : context.NodeName,
                ParameterName = name,
                OldValue = oldValue,
                NewValue = newValue,
                Result = result,
                Description = JoinDescription(context == null ? null : context.Description, description)
            };
        }

        private static string JoinDescription(string first, string second)
        {
            if (string.IsNullOrWhiteSpace(first)) return second ?? string.Empty;
            if (string.IsNullOrWhiteSpace(second)) return first;
            return first + "；" + second;
        }

        private static string GetRoleName(UserRole role)
        {
            switch (role)
            {
                case UserRole.Manufacturer: return "厂家";
                case UserRole.Hight: return "管理员";
                case UserRole.Medium: return "中级";
                case UserRole.Low: return "操作员";
                default: return "未登录";
            }
        }

        private void Enqueue(ParameterAuditRecord record)
        {
            if (record == null || Volatile.Read(ref disposed) != 0 || queue.IsAddingCompleted)
                return;
            try
            {
                if (!queue.TryAdd(record))
                    ReportDiagnostic("参数修改记录队列已满，本次记录未入队，请检查CSV文件占用情况。");
            }
            catch (InvalidOperationException) { }
        }

        /// <summary>保留未写成功的批次并重试，文件被表格软件占用不能终止后续审计。</summary>
        private void WriteLoop()
        {
            List<ParameterAuditRecord> pending = new List<ParameterAuditRecord>();
            bool writeFailureReported = false;
            try
            {
                while (pending.Count > 0 || !queue.IsCompleted)
                {
                    long closingTicks = Interlocked.Read(ref shutdownStartedTicks);
                    if (closingTicks != 0 && DateTime.UtcNow.Ticks - closingTicks >= TimeSpan.FromSeconds(2).Ticks)
                    {
                        ReportDiagnostic("参数审计关闭排空超时，尚有" + (pending.Count + queue.Count) + "条记录未落盘。");
                        break;
                    }

                    if (pending.Count == 0)
                    {
                        if (!queue.TryTake(out ParameterAuditRecord first, 250))
                            continue;
                        pending.Add(first);
                        while (pending.Count < 200 && queue.TryTake(out ParameterAuditRecord next))
                            pending.Add(next);
                    }

                    try
                    {
                        WriteBatch(pending);
                        if (writeFailureReported)
                        {
                            ReportDiagnostic("参数审计文件写入已恢复，继续补写等待中的记录。");
                            writeFailureReported = false;
                        }
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        if (!writeFailureReported)
                        {
                            ReportDiagnostic("参数审计暂时无法写入，记录已保留并将在后台重试；请关闭占用CSV的表格软件。原因：" + ex.Message);
                            writeFailureReported = true;
                        }
                        // 只等待后台写入线程，参数保存线程保持内存入队。
                        Thread.Sleep(250);
                    }
                }
            }
            catch (Exception ex)
            {
                ReportDiagnostic("参数审计后台写入线程异常：" + ex.Message);
            }
            finally
            {
                // 集合只能由使用它的线程释放，避免关闭超时后后台线程访问已释放队列。
                queue.Dispose();
            }
        }

        /// <summary>逐日提交批次，只有成功写完并关闭文件后才移除该日的待写记录。</summary>
        private void WriteBatch(List<ParameterAuditRecord> records)
        {
            foreach (IGrouping<DateTime, ParameterAuditRecord> group in records.GroupBy(r => r.Time.Date).ToList())
            {
                string path = Path.Combine(directory, "参数修改记录_" + group.Key.ToString("yyyy-MM-dd") + ".csv");
                bool writeHeader = !File.Exists(path) || new FileInfo(path).Length == 0;
                using (FileStream stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(true)))
                {
                    if (writeHeader)
                        writer.WriteLine(Header);
                    foreach (ParameterAuditRecord record in group)
                    {
                        writer.WriteLine(string.Join(",", new[]
                        {
                            Csv(record.Time.ToString("yyyy-MM-dd HH:mm:ss.fff")),
                            Csv(record.Permission), Csv(record.RecordType), Csv(record.SolutionName),
                            Csv(record.ProcessOrWindow), Csv(record.NodeName), Csv(record.ParameterName),
                            Csv(record.OldValue), Csv(record.NewValue), Csv(record.Result), Csv(record.Description)
                        }));
                    }
                }
                records.RemoveAll(record => record.Time.Date == group.Key);
            }
        }

        /// <summary>诊断输出失败不影响审计线程的重试及关闭。</summary>
        private static void ReportDiagnostic(string message)
        {
            try { LogHelper.AddLog(MsgLevel.Warn, message, true); }
            catch { /* 运行日志组件正在关闭时仍需完成审计资源清理。 */ }
        }

        private static string Csv(string value)
        {
            string text = value ?? string.Empty;
            if (text.Length > MaxFieldLength)
                text = text.Substring(0, MaxFieldLength) + "（共" + value.Length + "字符）";
            return "\"" + text.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }

        /// <summary>停止后台写入并等待最多三秒排空队列。</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;
            Interlocked.Exchange(ref shutdownStartedTicks, DateTime.UtcNow.Ticks);
            queue.CompleteAdding();
            try { writerTask.Wait(3000); }
            catch (Exception ex) { ReportDiagnostic("参数审计关闭排空失败：" + ex.Message); }
        }
    }
}
