using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using TDJS_Vision.Audit;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._6_LogicTool.SleepTool;
using TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw;

/// <summary>在临时目录独占CSV，验证文件占用不会终止审计，覆盖三类真实参数模型。</summary>
internal static class ParameterAuditRecoveryTests
{
    /// <summary>断言失败时报告对应场景。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>等待后台落盘，超时返回失败；不访问生产日志或方案。</summary>
    private static bool WaitFor(Func<bool> condition, int milliseconds = 6000)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < milliseconds)
        {
            try { if (condition()) return true; }
            catch (IOException) { }
            Thread.Sleep(25);
        }
        return false;
    }

    /// <summary>构造参数上下文，使用真实记录器比较真实节点参数模型。</summary>
    private static void Submit(CsvParameterAuditRecorder recorder, string nodeName, object before, object after)
    {
        recorder.RecordObjectChanges(new ParameterAuditContext
        {
            RecordType = "节点参数修改", SolutionName = "离线测试方案", ProcessName = "离线测试流程", NodeName = nodeName
        }, ParameterAuditSnapshot.Capture(before), ParameterAuditSnapshot.Capture(after));
    }

    /// <summary>验证占用期间的三类节点记录释放后恰好补写一次，之后的新记录仍能写入。</summary>
    private static void VerifyRecovery(string folder)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "参数修改记录_" + DateTime.Now.ToString("yyyy-MM-dd") + ".csv");
        File.WriteAllBytes(path, new byte[0]);
        using (CsvParameterAuditRecorder recorder = new CsvParameterAuditRecorder(folder))
        {
            using (FileStream held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Submit(recorder, "图像显示", new NodeParamImageShow { WindowName = "ImageWindow3" },
                    new NodeParamImageShow { WindowName = "ImageWindow5" });
                Submit(recorder, "ROI结果绘制", new NodeParamResultOverlayDraw { RotationAngle = 0 },
                    new NodeParamResultOverlayDraw { RotationAngle = 90 });
                Submit(recorder, "延迟执行", new NodeParamSleepTool { Time = 54 }, new NodeParamSleepTool { Time = 55 });
                // 让后台确实经历多次文件占用，避免仅在释放后首次消费造成假通过。
                Thread.Sleep(1000);
                Check(held.Length == 0, "独占CSV期间文件内容被意外写入。");
            }

            Check(WaitFor(() => File.ReadAllLines(path).Length == 4), "解除CSV独占后，图像显示、ROI绘制、延迟三条记录未补写。");
            Submit(recorder, "延迟执行", new NodeParamSleepTool { Time = 55 }, new NodeParamSleepTool { Time = 54 });
            Check(WaitFor(() => File.ReadAllLines(path).Length == 5), "写入恢复后新增参数变化仍未落盘。");
            Submit(recorder, "延迟执行", new NodeParamSleepTool { Time = 54 }, new NodeParamSleepTool { Time = 54 });
        }
        string[] lines = File.ReadAllLines(path);
        Check(lines.Length == 5, "重试重复写入记录或无变化保存产生记录。");
        Check(lines.Count(line => line.Contains("ImageWindow5")) == 1, "图像显示参数值没有准确记录。");
        Check(lines.Count(line => line.Contains("RotationAngle") && line.Contains("\"90\"")) == 1, "ROI绘制旋转值没有准确记录。");
        Check(lines.Count(line => line.Contains("\"54\",\"55\"")) == 1, "延迟字段旧值新值没有准确记录。");
        Check(File.ReadAllBytes(path).Take(3).SequenceEqual(new byte[] { 239, 187, 191 }), "CSV缺少UTF-8 BOM。");
        Console.WriteLine("通过：文件占用、三类节点补写、恢复后持续写入、无变化不记录、无重复、BOM。");
    }

    /// <summary>验证正常关闭排空和持续独占时的有限关闭，避免后台访问已释放队列。</summary>
    private static void VerifyShutdown(string folder)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "参数修改记录_" + DateTime.Now.ToString("yyyy-MM-dd") + ".csv");
        using (CsvParameterAuditRecorder recorder = new CsvParameterAuditRecorder(folder))
            for (int i = 0; i < 450; i++)
                recorder.RecordDictionaryChanges(new ParameterAuditContext { NodeName = "批量关闭" },
                    new Dictionary<string, string> { ["测试项"] = "0" },
                    new Dictionary<string, string> { ["测试项"] = (i + 1).ToString() });
        Check(File.ReadAllLines(path).Length == 451, "正常关闭未排空跨批次记录。");
        using (FileStream held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            CsvParameterAuditRecorder recorder = new CsvParameterAuditRecorder(folder);
            Submit(recorder, "关闭超时", new NodeParamSleepTool { Time = 1 }, new NodeParamSleepTool { Time = 2 });
            Thread.Sleep(300);
            Stopwatch watch = Stopwatch.StartNew();
            recorder.Dispose();
            recorder.Dispose();
            Check(watch.ElapsedMilliseconds < 3500, "文件持续占用时关闭超时或不能重复释放。");
        }
        Console.WriteLine("通过：450条关闭排空、持续占用有限关闭、幂等释放。");
    }

    /// <summary>离线验证入口，所有测试文件写到系统临时目录。</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "TDJS-ParameterAudit-" + Guid.NewGuid().ToString("N"));
        try
        {
            VerifyRecovery(Path.Combine(root, "恢复"));
            VerifyShutdown(Path.Combine(root, "关闭"));
            Console.WriteLine("审计恢复回归全部通过。临时文件：" + root);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
