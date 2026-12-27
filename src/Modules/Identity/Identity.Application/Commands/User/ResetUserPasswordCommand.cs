using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.User;

/// <summary>
/// Initiates a single-use, short-lived email password reset link for an active operator
/// without assigning or exposing a password. Protected by strict Sudo step-up elevation
/// (<see cref="ISovereignSudoProtectedCommand"/>).
/// </summary>
public sealed record ResetUserPasswordCommand(string UserId, string? Reason = null)
    : ICommand,
        IRequireFeature,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets or sets the optimistic concurrency token for the operator record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an operator password reset is initiated.</summary>
    public string[] CachePrefixesToInvalidate => ["User:", "AccountDossier:", "Auth:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Users.ResetPassword.Enabled";

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "security.password_reset_requested";
}
