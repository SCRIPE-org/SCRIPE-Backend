using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Update a tenant's available permissions.
/// Validates that requested permissions are subset of parent's permissions (or all for system admin).
/// </summary>
/// <param name="TenantId">Encrypted tenant ID.</param>
/// <param name="PermissionIds">List of encrypted permission IDs to assign.</param>
public sealed record UpdateTenantPermissionsCommand(string TenantId, List<string> PermissionIds)
    : ICommand,
        IRequireFeature,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the tenant record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when tenant permissions are updated.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Tenant:", "Permissions:", "Roles:", "AuthorizedNavigation:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Tenancy.PermissionCustomize.Enabled";

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "tenant.permissions_updated";
}
