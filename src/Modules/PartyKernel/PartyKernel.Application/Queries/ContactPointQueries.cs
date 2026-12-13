using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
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
) : IQuery<Result<PagedResult<ContactPointListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}

/// <summary>
/// Get a contact point by ID. This result is field-level-security dependent and must not be cached.
/// </summary>
public sealed record GetContactPointByIdQuery(Guid Id)
    : IQuery<Result<ContactPointResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}
