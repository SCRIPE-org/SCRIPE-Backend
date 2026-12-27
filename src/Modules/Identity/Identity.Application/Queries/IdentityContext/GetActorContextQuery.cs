using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>Get the calling user's current actor/tenant context.</summary>
public sealed record GetActorContextQuery() : IQuery<Result<ActorContextResponse>>;
