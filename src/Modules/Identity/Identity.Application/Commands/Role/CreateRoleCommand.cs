using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Create role command — optionally assigns initial permissions atomically inside the creation transaction
/// and enforces strict Sudo step-up elevation (<see cref="ISovereignSudoProtectedCommand"/>) only when
/// non-empty initial permissions are supplied.
/// </summary>
public sealed record CreateRoleCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    int Priority = 0,
    string? DefaultLandingTarget = null,
    bool IsLandingEnforced = false,
    IReadOnlyList<string>? PermissionIds = null,
    IReadOnlyList<PermissionAssignment>? Permissions = null
)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IWebhookEmitter,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <summary>
    /// Indicates whether initial permissions were requested at role creation time.
    /// </summary>
    public bool HasInitialPermissions =>
        (Permissions is { Count: > 0 }) || (PermissionIds is { Count: > 0 });

    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => HasInitialPermissions;

    /// <summary>
    /// Gets or sets the idempotency key for deduplicating retried requests.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets the cache key prefixes invalidated when this command completes.
    /// </summary>
    public string[] CachePrefixesToInvalidate =>
        HasInitialPermissions
            ? ["Roles:", "Permissions:", "AuthorizedNavigation:"]
            : ["Roles:"];

    /// <summary>
    /// Gets the feature flag required to execute this command.
    /// </summary>
    public string RequiredFeatureName => "Identity.Roles.Enabled";

    /// <summary>
    /// Gets the webhook event type emitted after this command succeeds.
    /// </summary>
    public string WebhookEventType => "role.created";
}
