using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Contacts.Application.DTOs;

namespace Contacts.Application.Queries;

/// <summary>
/// Get contactPoints with pagination
/// </summary>
public sealed record GetContactPointsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? ContactId = null
) : IQuery<Result<PagedResult<ContactPointListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Get a contact point by ID. This result is field-level-security dependent and must not be cached.
/// </summary>
public sealed record GetContactPointByIdQuery(Guid Id)
    : IQuery<Result<ContactPointResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
