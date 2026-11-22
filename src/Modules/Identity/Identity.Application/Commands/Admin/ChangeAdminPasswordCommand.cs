using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Change admin password command.
/// </summary>
public sealed record ChangeAdminPasswordCommand(
    string AdminId,
    string CurrentPassword,
    string NewPassword,
    string? TwoFactorCode = null
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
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
