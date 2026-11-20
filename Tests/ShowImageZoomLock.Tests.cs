using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using TDJS_Vision.Forms.DispShowImage;

/// <summary>验证图像显示控件的缩放锁定、新帧保持、布局恢复和菜单状态。</summary>
internal static class ShowImageZoomLockTests
{
    /// <summary>验证失败时抛出带业务语义的异常。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    /// <summary>读取真实控件的当前缩放倍率。</summary>
    private static float ReadScale(ShowImageControl control)
    {
        return (float)typeof(ShowImageControl)
            .GetField("_scale", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(control);
    }

    /// <summary>按指定坐标触发真实滚轮缩放逻辑。</summary>
    private static void ZoomAt(ShowImageControl control, int x, int y)
    {
        typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(control, new object[] { new MouseEventArgs(MouseButtons.None, 0, x, y, 120) });
    }

    /// <summary>通过真实用户设置和图像窗口构造链验证重启恢复路径。</summary>
    private static void VerifyWindowRestorePath()
    {
        Assembly applicationAssembly = typeof(ShowImageControl).Assembly;
        Type settingsType = applicationAssembly.GetType("TDJS_Vision.Properties.Settings", true);
        object settings = settingsType.GetProperty("Default", BindingFlags.Static | BindingFlags.Public)
            .GetValue(null);
        PropertyInfo jsonProperty = settingsType.GetProperty("ImageZoomLocksJson", BindingFlags.Instance | BindingFlags.Public);
        string originalJson = (string)jsonProperty.GetValue(settings);
        object window = null;
        try
        {
            jsonProperty.SetValue(settings, "{\"ImageWindow77\":{\"Scale\":3.25,\"CenterX\":0.4,\"CenterY\":0.6}}");
            Type windowType = applicationAssembly.GetType("TDJS_Vision.Forms.ImageViewer.FrmSingleImage", true);
            window = Activator.CreateInstance(windowType, new object[] { "ImageWindow77" });
            var control = (ShowImageControl)windowType
                .GetField("showImageControl1", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(window);
            IntPtr controlHandle = control.Handle;
            control.SetImage(new Bitmap(400, 300));
            Check(control.IsZoomLocked && Math.Abs(ReadScale(control) - 3.25f) < 0.001f,
                "图像窗口启动时没有从用户设置恢复锁定缩放。");
        }
        finally
        {
            jsonProperty.SetValue(settings, originalJson);
            (window as IDisposable)?.Dispose();
        }
    }

    /// <summary>运行离线视口锁定回归，不启动相机、流程或主窗口。</summary>
    [STAThread]
    private static int Main()
    {
        try
        {
            using (var control = new ShowImageControl { ClientSize = new Size(800, 600) })
            using (var first = new Bitmap(400, 300))
            using (var second = new Bitmap(400, 300))
            {
                IntPtr controlHandle = control.Handle;
                control.SetImage((Bitmap)first.Clone());
                control.ShowFit();
                Check(Math.Abs(ReadScale(control) - 2f) < 0.001f, "初始自适应倍率不正确。");

                ZoomAt(control, 260, 180);
                float zoomedScale = ReadScale(control);
                control.LockZoom();
                control.GetLockedView(out float savedScale, out float centerX, out float centerY);
                Check(control.IsZoomLocked && Math.Abs(savedScale - zoomedScale) < 0.001f,
                    "锁定时没有保留当前缩放倍率。");

                control.SetImage((Bitmap)second.Clone());
                Check(Math.Abs(ReadScale(control) - zoomedScale) < 0.001f, "新帧覆盖了锁定缩放。");
                control.ClientSize = new Size(1000, 700);
                Check(Math.Abs(ReadScale(control) - zoomedScale) < 0.001f, "布局变化覆盖了锁定缩放。");

                ToolStripItem lockItem = control.ContextMenuStrip.Items.Cast<ToolStripItem>()
                    .Single(item => item.Text == "锁定缩放");
                ToolStripItem unlockItem = control.ContextMenuStrip.Items.Cast<ToolStripItem>()
                    .Single(item => item.Text == "取消锁定");
                Check(!lockItem.Available && unlockItem.Available, "已锁定时右键菜单状态不正确。");

                using (var restored = new ShowImageControl { ClientSize = new Size(800, 600) })
                {
                    IntPtr restoredHandle = restored.Handle;
                    restored.RestoreLockedView(savedScale, centerX, centerY);
                    restored.SetImage(new Bitmap(400, 300));
                    Check(restored.IsZoomLocked && Math.Abs(ReadScale(restored) - savedScale) < 0.001f,
                        "重启恢复路径没有应用保存的缩放倍率。");
                }

                control.UnlockZoom();
                Check(!control.IsZoomLocked && Math.Abs(ReadScale(control) - Math.Min(1000f / 400f, 700f / 300f)) < 0.001f,
                    "取消锁定后没有立即恢复自适应。");
                Check(lockItem.Available && !unlockItem.Available, "取消锁定后右键菜单状态不正确。");
            }

            VerifyWindowRestorePath();

            Console.WriteLine("通过：锁定缩放、新帧保持、重启恢复和取消锁定。");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
