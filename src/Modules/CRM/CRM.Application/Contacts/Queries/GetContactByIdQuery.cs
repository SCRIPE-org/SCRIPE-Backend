using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Contacts.DTOs;

namespace CRM.Application.Contacts.Queries;

/// <summary>
/// Query to retrieve a single commercial contact context by encrypted ID.
/// </summary>
public sealed record GetContactByIdQuery(
    string Id,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<CrmContactContextDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
