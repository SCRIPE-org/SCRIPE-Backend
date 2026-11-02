using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Accounts.DTOs;

namespace CRM.Application.Accounts.Queries;

public sealed record GetAccountByIdQuery(
    string Id,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<CrmAccount360Dto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
