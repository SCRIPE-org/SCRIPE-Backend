using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// QR code service delegating PNG data-URI generation to Core's canonical <see cref="IQrCodeGenerator"/>.
/// </summary>
public sealed class QrCodeService(IQrCodeGenerator qrCodeGenerator) : IQrCodeService
{
    /// <inheritdoc />
    public string GenerateDataUri(string content, int pixelsPerModule = 5) =>
        qrCodeGenerator.GeneratePngDataUri(content, pixelsPerModule);
}
