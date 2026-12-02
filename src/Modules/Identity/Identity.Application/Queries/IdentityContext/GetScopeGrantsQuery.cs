using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>Get all active scope grants for the calling admin.</summary>
public sealed record GetScopeGrantsQuery() : IQuery<Result<IReadOnlyList<ScopeGrantResponse>>>;
