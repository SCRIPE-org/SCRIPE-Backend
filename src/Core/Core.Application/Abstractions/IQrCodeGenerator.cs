namespace Core.Application.Abstractions;

/// <summary>
/// Canonical platform QR code generator producing self-contained image URIs.
/// </summary>
public interface IQrCodeGenerator
{
    /// <summary>
    /// Renders <paramref name="content"/> as an RFC 2397 PNG data URI (<c>data:image/png;base64,...</c>).
    /// </summary>
    /// <param name="content">The text or URI payload encoded inside the QR matrix.</param>
    /// <param name="pixelsPerModule">Pixel size per QR module (default <c>5</c>).</param>
    string GeneratePngDataUri(string content, int pixelsPerModule = 5);
}
