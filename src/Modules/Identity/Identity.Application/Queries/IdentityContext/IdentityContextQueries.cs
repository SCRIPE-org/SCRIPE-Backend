using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>Get the calling admin's current actor/tenant context.</summary>
/// <summary>
/// Represents the GetActorContextQuery type.
/// </summary>
public sealed record GetActorContextQuery() : IQuery<Result<ActorContextResponse>>;

/// <summary>Get the effective scope for a specific permission code for the calling admin.</summary>
/// <summary>
/// Represents the GetEffectiveScopesQuery type.
/// </summary>
public sealed record GetEffectiveScopesQuery(IReadOnlyList<string> PermissionCodes)
    : IQuery<Result<IReadOnlyList<EffectiveScopeResponse>>>;

/// <summary>Get all active tenant memberships for the calling admin.</summary>
/// <summary>
/// Represents the GetTenantMembershipsQuery type.
/// </summary>
public sealed record GetTenantMembershipsQuery()
    : IQuery<Result<IReadOnlyList<TenantMembershipResponse>>>;

/// <summary>Get all active scope grants for the calling admin.</summary>
/// <summary>
/// Represents the GetScopeGrantsQuery type.
/// </summary>
public sealed record GetScopeGrantsQuery() : IQuery<Result<IReadOnlyList<ScopeGrantResponse>>>;

/// <summary>Get all active registered devices for the calling admin/user.</summary>
/// <summary>
/// Represents the GetRegisteredDevicesQuery type.
/// </summary>
public sealed record GetRegisteredDevicesQuery()
    : IQuery<Result<IReadOnlyList<DeviceRegistrationResponse>>>;
