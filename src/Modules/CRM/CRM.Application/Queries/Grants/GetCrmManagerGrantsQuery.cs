using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Grants;

namespace CRM.Application.Queries.Grants;

/// <summary>
/// Lists active (or all) CRM Manager Grants for the ambient tenant.
/// </summary>
public sealed record GetCrmManagerGrantsQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<CrmManagerGrantDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.ManagerGrants.Enabled";
}
