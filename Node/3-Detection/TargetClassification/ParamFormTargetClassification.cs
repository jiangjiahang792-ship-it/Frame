using System;
using System.IO;
using System.Windows.Forms;
using TDJS_Vision.Forms.YTMessageBox;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._6_LogicTool.SharedVariable;

namespace TDJS_Vision.Node._3_Detection.TargetClassification
{
    /// <summary>
    /// 独立目标分类节点参数窗体。
    /// </summary>
    public partial class ParamFormTargetClassification : FormBase, INodeParamForm
    {
        /// <summary>当前窗体所属分类节点。</summary>
        private NodeTargetClassification _node;

        /// <summary>初始化目标分类参数窗体。</summary>
        public ParamFormTargetClassification()
        {
            InitializeComponent();
        }

        /// <summary>获取或设置已保存的节点参数。</summary>
        public INodeParam Params { get; set; }

        /// <summary>设置所属节点并初始化图像订阅控件。</summary>
        public void SetNodeBelong(NodeBase node)
        {
            _node = node as NodeTargetClassification;
            nodeSubscription1.SetInputContract(SubscriptionInputContract.ForCategories(new[]
            {
                SubscriptionDataCategory.Image,
                SubscriptionDataCategory.StructuredObject
            }));
            nodeSubscription1.Init(node);
        }

        /// <summary>将保存参数还原到设计器控件。</summary>
        public void SetParam2Form()
        {
            NodeParamTargetClassification param = Params as NodeParamTargetClassification;
            if (param == null)
                return;

            nodeSubscription1.SetText(param.Text1, param.Text2);
            textBoxModelPath.Text = param.ModelPath;
            comboBoxDevice.SelectedItem = param.DeviceType == DeviceType.GPU ? "GPU" : "CPU";
            numericUpDownThreshold.Value = ClampDecimal((decimal)param.ScoreThreshold, 0M, 1M);
        }

        /// <summary>读取当前订阅的图像输出。</summary>
        public OutputImage GetOutputImage()
        {
            if (nodeSubscription1.GetNodeType() == NodeType.SharedVariable)
            {
                SharedVarValue sharedValue = nodeSubscription1.GetValue<SharedVarValue>();
                return sharedValue == null ? null : sharedValue.Data as OutputImage;
            }

            return nodeSubscription1.GetValue<OutputImage>();
        }

        /// <summary>选择分类模型文件。</summary>
        private void buttonSelectModel_Click(object sender, EventArgs e)
        {
            if (openFileDialogModel.ShowDialog(this) == DialogResult.OK)
                textBoxModelPath.Text = openFileDialogModel.FileName;
        }

        /// <summary>保存分类参数，并使节点在下一次运行时按新配置重载模型。</summary>
        private void buttonSave_Click(object sender, EventArgs e)
        {
            try
            {
                if (_node == null)
                    throw new InvalidOperationException("当前参数窗体未绑定目标分类节点。");
                if (string.IsNullOrWhiteSpace(nodeSubscription1.GetText1()) ||
                    string.IsNullOrWhiteSpace(nodeSubscription1.GetText2()))
                    throw new InvalidOperationException("请选择输入图像。");

                string modelPath = Path.GetFullPath(textBoxModelPath.Text.Trim());
                if (!File.Exists(modelPath))
                    throw new FileNotFoundException("分类模型文件不存在。", modelPath);

                NodeParamTargetClassification param = new NodeParamTargetClassification
                {
                    Text1 = nodeSubscription1.GetText1(),
                    Text2 = nodeSubscription1.GetText2(),
                    ModelPath = modelPath,
                    DeviceType = string.Equals(comboBoxDevice.Text, "GPU", StringComparison.Ordinal)
                        ? DeviceType.GPU : DeviceType.CPU,
                    ScoreThreshold = (float)numericUpDownThreshold.Value
                };

                _node.ApplyParameters(param);
                Params = param;
                Hide();
            }
            catch (Exception ex)
            {
                MessageBoxTD.Show("目标分类参数保存失败，原因：" + ex.Message);
            }
        }

        /// <summary>把数值限制在控件允许范围内。</summary>
        private static decimal ClampDecimal(decimal value, decimal minimum, decimal maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }
    }
}
