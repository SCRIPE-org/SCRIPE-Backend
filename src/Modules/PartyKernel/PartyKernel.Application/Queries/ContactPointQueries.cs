using Core.Application.Common;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get contactPoints with pagination
/// </summary>
public sealed record GetContactPointsQuery(
int Page = 1,
int PageSize = 20,
string? Search = null,
Guid? PartyId = null
) : IQuery<Result<PagedResult<ContactPointListResponse>>>;

/// <summary>
/// Get a contact point by ID. This result is field-level-security dependent and must not be cached.
/// </summary>
public sealed record GetContactPointByIdQuery(Guid Id) : IQuery<Result<ContactPointResponse>>;
