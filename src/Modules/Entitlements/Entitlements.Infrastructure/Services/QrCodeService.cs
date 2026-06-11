
using Entitlements.Application.Abstractions;
using QRCoder;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// QR code generator using QRCoder library.
/// Produces PNG-based data URIs for embedding in emails and UI.
/// </summary>
public sealed class QrCodeService : IQrCodeService
{
    /// <inheritdoc />
    public string GenerateDataUri(string content, int pixelsPerModule = 5)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(
            content,
            QRCodeGenerator.ECCLevel.Q
        );
        using var qrCode = new PngByteQRCode(qrCodeData);
        var qrCodeBytes = qrCode.GetGraphic(pixelsPerModule);
        return $"data:image/png;base64,{Convert.ToBase64String(qrCodeBytes)}";
    }
}
