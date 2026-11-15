using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Manually complete account setup for an admin who was invited by email (by super admin).
/// Unlike <see cref="ResetAdminPasswordCommand"/>, MustChangePassword is caller-controlled rather than
/// always forced to true — the admin doing the manual setup decides whether the target
/// must change their password on next login.
/// </summary>
public sealed record ManualSetupAdminCommand(
    string AdminId,
    string NewPassword,
    string ConfirmPassword,
    bool MustChangePassword
) : ICommand, IRequireFeature, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an admin completes manual setup.</summary>
    public string[] CachePrefixesToInvalidate => ["Admin:", "AccountDossier:", "Auth:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Admins.ResetPassword.Enabled";

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "admin.manual_setup_completed";
}
