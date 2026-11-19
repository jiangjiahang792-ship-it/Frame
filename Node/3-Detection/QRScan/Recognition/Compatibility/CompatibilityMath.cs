namespace QRCodeRecognitionDemo
{
    /// <summary>
    /// 提供 .NET Framework 4.8 缺少的数值辅助方法，保证识别算法与原 .NET 8 实现行为一致。
    /// </summary>
    internal static class CompatibilityMath
    {
        /// <summary>
        /// 将整数限制在指定闭区间内。
        /// </summary>
        internal static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }

        /// <summary>
        /// 将双精度数限制在指定闭区间内。
        /// </summary>
        internal static double Clamp(double value, double minimum, double maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }

        /// <summary>
        /// 计算无符号整数中置位比特的数量。
        /// </summary>
        internal static int PopCount(uint value)
        {
            value -= (value >> 1) & 0x55555555u;
            value = (value & 0x33333333u) + ((value >> 2) & 0x33333333u);
            return (int)((((value + (value >> 4)) & 0x0F0F0F0Fu) * 0x01010101u) >> 24);
        }
    }
}
