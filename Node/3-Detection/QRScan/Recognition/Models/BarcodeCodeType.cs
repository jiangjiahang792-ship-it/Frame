#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace QRCodeRecognitionDemo.Models;

/// <summary>
/// 定义界面可选择的一维码和二维码识别类型。
/// </summary>
public enum BarcodeCodeType
{
    /// <summary>
    /// 自动尝试 ZXingCpp 支持的一维码和二维码，并在必要时回退 GS1 DotCode 专用后端。
    /// </summary>
    Automatic = 0,

    /// <summary>
    /// QR Code 二维码。
    /// </summary>
    QrCode = 1,

    /// <summary>
    /// 普通印刷 Data Matrix 二维码。
    /// </summary>
    DataMatrix = 2,

    /// <summary>
    /// 金属、塑料等表面的工业直刻 Data Matrix DPM 二维码。
    /// </summary>
    DataMatrixDpm = 3,

    /// <summary>
    /// Aztec 二维码。
    /// </summary>
    Aztec = 4,

    /// <summary>
    /// PDF417 二维码。
    /// </summary>
    Pdf417 = 5,

    /// <summary>
    /// MaxiCode 二维码。
    /// </summary>
    MaxiCode = 6,

    /// <summary>
    /// 适用于高速喷印包装场景的 GS1 DotCode 点阵码。
    /// </summary>
    Gs1DotCode = 7,

    /// <summary>
    /// 自动尝试 ZXingCpp 支持的全部一维码。
    /// </summary>
    LinearAutomatic = 8,

    /// <summary>
    /// Code 128 一维码，包含 GS1-128 的底层码制。
    /// </summary>
    Code128 = 9,

    /// <summary>
    /// Code 39 一维码。
    /// </summary>
    Code39 = 10,

    /// <summary>
    /// Code 93 一维码。
    /// </summary>
    Code93 = 11,

    /// <summary>
    /// EAN 和 UPC 零售商品一维码。
    /// </summary>
    EanUpc = 12,

    /// <summary>
    /// ITF 交叉二五码，包含常见的 ITF-14。
    /// </summary>
    Itf = 13,

    /// <summary>
    /// Codabar 库德巴码。
    /// </summary>
    Codabar = 14,

    /// <summary>
    /// GS1 DataBar 系列一维码。
    /// </summary>
    Gs1DataBar = 15,
}

/// <summary>
/// 提供一维码和二维码类型的中文显示名称。
/// </summary>
public static class BarcodeCodeTypeExtensions
{
    /// <summary>
    /// 获取条码类型在界面中显示的中文名称。
    /// </summary>
    /// <param name="codeType">条码类型。</param>
    /// <returns>中文显示名称。</returns>
    public static string GetDisplayName(this BarcodeCodeType codeType)
    {
        return codeType switch
        {
            BarcodeCodeType.Automatic => "自动识别",
            BarcodeCodeType.QrCode => "QR Code",
            BarcodeCodeType.DataMatrix => "Data Matrix（印刷）",
            BarcodeCodeType.DataMatrixDpm => "Data Matrix（工业DPM）",
            BarcodeCodeType.Aztec => "Aztec",
            BarcodeCodeType.Pdf417 => "PDF417",
            BarcodeCodeType.MaxiCode => "MaxiCode",
            BarcodeCodeType.Gs1DotCode => "GS1 DotCode",
            BarcodeCodeType.LinearAutomatic => "一维码（自动）",
            BarcodeCodeType.Code128 => "Code 128 / GS1-128",
            BarcodeCodeType.Code39 => "Code 39",
            BarcodeCodeType.Code93 => "Code 93",
            BarcodeCodeType.EanUpc => "EAN / UPC",
            BarcodeCodeType.Itf => "ITF / ITF-14",
            BarcodeCodeType.Codabar => "Codabar（库德巴码）",
            BarcodeCodeType.Gs1DataBar => "GS1 DataBar",
            _ => "自动识别",
        };
    }
}


