using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using TDJS_Vision.Node._3_Detection.TargetClassification;

/// <summary>
/// 在真实 WinForms STA 环境中检查目标分类参数窗体的边界与文字显示。
/// </summary>
internal static class TargetClassificationLayoutTests
{
    /// <summary>执行布局检查并输出实画截图。</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("布局测试失败：" + exception.GetBaseException().Message);
            return 1;
        }
    }

    /// <summary>执行实际布局检查。</summary>
    private static int Run(string[] args)
    {
        if (args.Length != 1)
            throw new ArgumentException("必须提供截图输出路径。");

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (ParamFormTargetClassification form = new ParamFormTargetClassification())
        {
            form.Show();
            Application.DoEvents();

            Control layout = GetControl(form, "tableLayoutPanel1");
            Control titleBar = FindControl(form, "tableLayoutPanelTiltle");
            Control subscription = GetControl(form, "nodeSubscription1");
            Control selectModel = GetControl(form, "buttonSelectModel");
            Control save = GetControl(form, "buttonSave");

            Console.WriteLine("窗体={0}，参数区={1}，订阅={2}，选择按钮={3}，保存按钮={4}",
                form.ClientRectangle, layout.Bounds, subscription.Bounds, selectModel.Bounds, save.Bounds);

            if (layout.Top < titleBar.Bottom)
                throw new InvalidOperationException("参数区与自定义标题栏发生重叠。");
            Rectangle layoutScreenBounds = layout.RectangleToScreen(layout.ClientRectangle);
            Rectangle subscriptionScreenBounds = subscription.RectangleToScreen(subscription.ClientRectangle);
            Rectangle saveScreenBounds = save.RectangleToScreen(save.ClientRectangle);
            if (!layoutScreenBounds.Contains(subscriptionScreenBounds))
                throw new InvalidOperationException("输入图像订阅控件超出参数区。");
            if (selectModel.Width < 100 || TextRenderer.MeasureText(selectModel.Text, selectModel.Font).Width > selectModel.ClientSize.Width)
                throw new InvalidOperationException("选择模型按钮文字被截断。");
            if (!layoutScreenBounds.Contains(saveScreenBounds))
                throw new InvalidOperationException("保存按钮超出参数区。");

            using (Bitmap bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
            {
                form.DrawToBitmap(bitmap, form.ClientRectangle);
                Directory.CreateDirectory(Path.GetDirectoryName(args[0]));
                bitmap.Save(args[0]);
            }

            form.Close();
        }

        Console.WriteLine("目标分类参数窗体布局检查通过。");
        return 0;
    }

    /// <summary>通过设计器字段获取待检查控件。</summary>
    private static Control GetControl(Form form, string fieldName)
    {
        FieldInfo field = form.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Control control = field == null ? null : field.GetValue(form) as Control;
        if (control == null)
            throw new InvalidOperationException("未找到控件：" + fieldName);
        return control;
    }

    /// <summary>按控件名称递归查找基础窗体中的设计器控件。</summary>
    private static Control FindControl(Control parent, string controlName)
    {
        if (string.Equals(parent.Name, controlName, StringComparison.Ordinal))
            return parent;
        foreach (Control child in parent.Controls)
        {
            Control found = FindControl(child, controlName);
            if (found != null)
                return found;
        }
        return null;
    }
}
