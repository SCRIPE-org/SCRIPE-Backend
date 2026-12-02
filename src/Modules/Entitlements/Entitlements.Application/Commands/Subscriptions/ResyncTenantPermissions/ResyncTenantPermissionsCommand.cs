using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;

/// <summary>Re-sync tenant permissions from their current edition (data backfill).</summary>
/// <summary>
/// Represents the ResyncTenantPermissionsCommand type.
/// </summary>
public sealed record ResyncTenantPermissionsCommand(string TenantId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate =>
        ["Permissions:", "Features:", "Roles:", "Tenant:", "AuthorizedNavigation:"];
}
