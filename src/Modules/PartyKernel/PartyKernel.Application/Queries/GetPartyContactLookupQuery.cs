using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Queries;

/// <summary>Search typed Party identities for an authorized contact selector.</summary>
public sealed record GetPartyContactLookupQuery(
    PartyType Type,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<PartyContactLookupResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}
