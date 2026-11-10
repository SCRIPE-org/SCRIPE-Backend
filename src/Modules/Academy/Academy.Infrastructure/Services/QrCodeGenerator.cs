using QRCoder;
using Academy.Application.Abstractions;

namespace Academy.Infrastructure.Services;

public sealed class QrCodeGenerator : IQrCodeGenerator
{
    public string GeneratePngDataUri(string content, int pixelsPerModule = 5)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        var qrCodeBytes = qrCode.GetGraphic(pixelsPerModule);
        return $"data:image/png;base64,{Convert.ToBase64String(qrCodeBytes)}";
    }
}
