using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for enable2 f a command.
/// Contains fields such as AdminId, RequiredFeatureName, QrCodeDataUri, ManualEntryKey.
/// </summary>
public sealed record Enable2FACommand(Guid AdminId)
    : ICommand<Enable2FAResult>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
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
