using QRCoder;

namespace GrainStockPro.Api.Reports;

/// <summary>
/// Cross-platform PNG QR code generator backed by QRCoder (no System.Drawing / GDI+ dependency).
/// </summary>
public static class QrCodeHelper
{
    public static byte[] GeneratePng(string payload, int pixelsPerModule = 6)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }
}
