using Newtonsoft.Json;
using TDJS_Vision.Device.Modbus;
using TDJS_Vision.Node._5_EquipmentCommunication.ModbusRead;

namespace TDJS_Vision.Node._5_EquipmentCommunication.ModbusSoftTrigger
{
    /// <summary>Modbus软触发监听参数，保存设备、地址、读取类型和触发值。</summary>
    public class NodeParamModbusSoftTrigger : INodeParam
    {
        /// <summary>
        /// modbus对象
        /// </summary>
        [JsonIgnore]
        public IModbus modbus { get; set; }
        /// <summary>
        /// 当前选择用户名称
        /// </summary>
        public string ModBusName { get; set; }
        /// <summary>
        /// 初始地址
        /// </summary>
        public string InitAddress { get; set; }
        /// <summary>
        /// 触点地址
        /// </summary>
        public string Address { get; set; }
        /// <summary>
        /// 寄存器类型
        /// </summary>
        public RegistersType Type { get; set; }
        /// <summary>触发条件的目标值；旧方案缺少此字段时按 True 兼容。</summary>
        public string CompareValue { get; set; } = "True";
        /// <summary>
        /// 是否重置信号
        /// </summary>
        public bool Reset { get; set; }

    }
}
