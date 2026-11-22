using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>Get the effective scope for a specific permission code for the calling admin.</summary>
public sealed record GetEffectiveScopesQuery(IReadOnlyList<string> PermissionCodes)
    : IQuery<Result<IReadOnlyList<EffectiveScopeResponse>>>;
