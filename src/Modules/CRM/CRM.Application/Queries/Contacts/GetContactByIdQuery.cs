using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Contacts;

namespace CRM.Application.Queries.Contacts;

/// <summary>
/// Query to retrieve a single commercial contact context by encrypted ID.
/// </summary>
public sealed record GetContactByIdQuery(string Id, IReadOnlyCollection<Guid>? CallerTeamIds = null)
    : IQuery<Result<CrmContactContextDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
