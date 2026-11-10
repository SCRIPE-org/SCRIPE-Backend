namespace Academy.Application.Abstractions;

/// <summary>
/// Service to generate QR codes for athlete cards.
/// </summary>
public interface IQrCodeGenerator
{
    string GeneratePngDataUri(string content, int pixelsPerModule = 5);
}
