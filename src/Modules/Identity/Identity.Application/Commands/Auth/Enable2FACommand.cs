using Core.Application.Messaging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to enable 2FA for the currently logged-in admin.
/// Returns QR code and backup codes.
/// </summary>
public sealed record Enable2FACommand(
    Guid AdminId
) : ICommand<Enable2FAResult>;

/// <summary>
/// Result of enabling 2FA.
/// </summary>
public sealed record Enable2FAResult(
    string QrCodeDataUri,
    string ManualEntryKey,
    List<string> BackupCodes
);
