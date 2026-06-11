

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Generates QR codes as base64-encoded PNG data URIs.
/// </summary>
public interface IQrCodeService
{
    /// <summary>
    /// Generate a QR code from the given URL/text and return it as a data URI (data:image/png;base64,...).
    /// </summary>
    string GenerateDataUri(string content, int pixelsPerModule = 5);
}
