namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result of enabling 2FA.
/// </summary>
public sealed record Enable2FAResult(
    string QrCodeDataUri,
    string ManualEntryKey,
    List<string> BackupCodes
);
