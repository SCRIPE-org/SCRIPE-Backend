using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Query to retrieve buying committee contact roles for a deal opportunity.
/// </summary>
public sealed record GetDealContactRolesQuery(
    string OpportunityId,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IQuery<Result<IReadOnlyList<CrmDealContactRoleDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
