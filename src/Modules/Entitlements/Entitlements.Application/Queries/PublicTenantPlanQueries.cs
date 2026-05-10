using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>
/// Get all published public plans for a tenant identified by their unique code.
/// Anonymous — no auth required. Used by tenant client apps (storefronts).
/// </summary>
public sealed record GetPublicTenantPlansQuery(string TenantCode)
    : IQuery<PublicTenantPlansPageResponse>;
