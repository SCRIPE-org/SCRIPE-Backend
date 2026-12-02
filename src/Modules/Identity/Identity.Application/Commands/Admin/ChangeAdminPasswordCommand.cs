using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Authenticated self-service administrator password change command returning rotated session tokens.
/// </summary>
public sealed record ChangeAdminPasswordCommand(
    string AdminId,
    string? CurrentPassword,
    string NewPassword,
    string? TwoFactorCode = null,
    string? RefreshToken = null,
    string? DeviceInfo = null,
    string? IpAddress = null
)
    : ICommand<TokenResponse>,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets or sets the optimistic concurrency token for the administrator record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator password changes.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "AccountDossier:", "Auth:", "AuthorizedNavigation:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "security.password_changed";
}
