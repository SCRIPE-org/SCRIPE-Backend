using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;

/// <summary>Re-sync tenant permissions from their current edition (data backfill).</summary>
/// <summary>
/// Represents the ResyncTenantPermissionsCommand type.
/// </summary>
public sealed record ResyncTenantPermissionsCommand(string TenantId) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Permissions:", "Features:"];
}
