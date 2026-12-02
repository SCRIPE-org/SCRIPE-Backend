using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>Get all active tenant memberships for the calling admin.</summary>
public sealed record GetTenantMembershipsQuery()
    : IQuery<Result<IReadOnlyList<TenantMembershipResponse>>>;
