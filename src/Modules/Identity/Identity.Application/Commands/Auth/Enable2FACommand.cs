using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to enable 2FA for the currently logged-in admin.
/// Returns QR code and backup codes.
/// </summary>
public sealed record Enable2FACommand(Guid AdminId) : IRequest<Result<Enable2FAResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.2FA.Enabled";
}

/// <summary>
/// Result of enabling 2FA.
/// </summary>
public sealed record Enable2FAResult(
    string QrCodeDataUri,
    string ManualEntryKey,
    List<string> BackupCodes
);
