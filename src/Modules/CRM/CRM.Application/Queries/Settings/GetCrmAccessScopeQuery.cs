using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Query resolving the caller's server-authoritative CRM record access scope summary
/// for workspace scope badges and adaptive narrowing filters.
/// </summary>
public sealed record GetCrmAccessScopeQuery(string? EntityType = null)
    : IQuery<Result<CrmAccessScopeSummaryDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
