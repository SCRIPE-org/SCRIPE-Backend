using Core.Application.Abstractions;
using QRCoder;

namespace Core.Infrastructure.Services;

/// <summary>
/// Canonical platform QR code generator rendering self-contained PNG data URIs via <c>QRCoder</c>.
/// </summary>
public sealed class QrCodeGenerator : IQrCodeGenerator
{
    /// <inheritdoc />
    public string GeneratePngDataUri(string content, int pixelsPerModule = 5)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelsPerModule);

        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        return $"data:image/png;base64,{Convert.ToBase64String(qrCode.GetGraphic(pixelsPerModule))}";
    }
}
