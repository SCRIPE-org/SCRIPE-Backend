using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for enable2 f a command.
/// Contains fields such as AdminId, RequiredFeatureName, QrCodeDataUri, ManualEntryKey.
/// </summary>
public sealed record Enable2FACommand(Guid AdminId) : ICommand<Enable2FAResult>, IRequireFeature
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
